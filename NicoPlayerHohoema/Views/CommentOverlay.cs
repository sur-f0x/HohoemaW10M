using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Numerics;
using NiconicoDiagnostics.Core;
using Windows.Media.Playback;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Composition;
using CompositionTarget = Windows.UI.Xaml.Media.CompositionTarget;
namespace NicoPlayerHohoema.Modern
{
    // Backport: Hohoema 3139128172224ca889ac7d03e4aaed754dd127ce (GPL-3.0).
    // Mobile adapters: compositor motion, bounded Stack pool, existing VideoComment model.
    sealed class CommentOverlay
    {
        readonly Canvas host, canvas;
        double displayScale = 1;
        readonly MediaPlayer player;
        bool requested, subscribed, hostLoaded, background;
        double previousRate;
        bool previousPlaying;
        long previousClock;
        LinearEasingFunction linearEasing;
        readonly List<VideoComment> active = new List<VideoComment>(120);
        readonly HashSet<VideoComment> activeSet = new HashSet<VideoComment>();
        readonly List<VideoComment> expired = new List<VideoComment>(120);
        readonly HohoemaCommentLayout layout = new HohoemaCommentLayout();
        readonly Stack<NicoPlayerHohoema.Views.CommentUI> pool = new Stack<NicoPlayerHohoema.Views.CommentUI>();
        sealed class Rendered
        {
            public NicoPlayerHohoema.Views.CommentUI UI;
            public HohoemaCommentLayout.Item Geometry;
            public Visual Visual;
            public ScalarKeyFrameAnimation Motion;
        }
        readonly Dictionary<VideoComment, Rendered> visible = new Dictionary<VideoComment, Rendered>();
        IReadOnlyList<VideoComment> comments = new List<VideoComment>(), filtered = new List<VideoComment>();
        int filterVersion = -1, previousLimit;
        double previousTime = -1, previousScale, previousDuration, previousWidth;
        public CommentFilter Filter { get; } = new CommentFilter();
        public bool Enabled { get; set; } = true;
        public int CommentLimit { get; set; } = 40;
        public double FontScale { get; set; } = 1;
        public double DurationSeconds { get; set; } = 8;
        public CommentOverlay(Canvas canvas, MediaPlayer player)
        {
            host = canvas; this.player = player;
            this.canvas = new Canvas { IsHitTestVisible = false };
            host.Children.Add(this.canvas);
            host.Loaded += (s, e) => { hostLoaded = true; Subscribe(); };
            host.Unloaded += (s, e) => { hostLoaded = false; Unsubscribe(); Reset(); previousTime = -1; };
        }
        void Subscribe()
        {
            if (requested && hostLoaded && !subscribed && !background)
            {

                CompositionTarget.Rendering += Render; subscribed = true;
            }
        }
        void Unsubscribe() { if (subscribed) { CompositionTarget.Rendering -= Render; subscribed = false; } }
        public void SetBackground(bool value)
        {
            background = value;
            if (value) { Unsubscribe(); Reset(); previousTime = -1; }
            else Subscribe();
        }
        void Render(object sender, object args)
        {

            try { Update(); }
            catch (Exception ex) { Debug.WriteLine("Comment renderer failed: " + ex.GetType().Name); Stop(); }

        }
        public void SetComments(IReadOnlyList<VideoComment> value)
        { Stop(); comments = value.OrderBy(c => c.PositionMilliseconds).ToList(); filterVersion = -1; requested = true; Subscribe(); }
        public void AddComment(VideoComment value)
        { comments = comments.Concat(new[] { value }).OrderBy(c => c.PositionMilliseconds).ToList(); filterVersion = -1; }
        void Release(Rendered item)
        {
            if (item.UI == null) return;
            item.Visual.StopAnimation("Translation.X");
            item.Motion?.Dispose();
            item.Visual.Properties.InsertVector3("Translation", Vector3.Zero);
            item.Visual.Scale = Vector3.One;
            canvas.Children.Remove(item.UI); layout.Release(item.Geometry); item.UI.CommentText = "";
            if (pool.Count < 120) pool.Push(item.UI);
        }
        void Reset() { foreach (var item in visible.Values) Release(item); visible.Clear(); layout.Clear(); }
        public void Stop() { requested = false; Unsubscribe(); Reset(); previousTime = -1; }
        void SyncMotion(Rendered item, double width, double time, double rate, bool playing)
        {
            if (item.UI == null) return;
            var geometry = item.Geometry;
            float x = (float)(geometry.DisplayMode == HohoemaCommentLayout.Mode.Scrolling ? geometry.DisplayPosition(width, time, displayScale) : (width - geometry.Width) * displayScale / 2);
            item.Visual.StopAnimation("Translation.X");
            item.Visual.Scale = new Vector3((float)displayScale, (float)displayScale, 1);
            item.Visual.Properties.InsertVector3("Translation", new Vector3(x, (float)(geometry.Top * displayScale), 0));
            if (geometry.DisplayMode != HohoemaCommentLayout.Mode.Scrolling || !playing) return;
            double remaining = (geometry.End - time) / rate;
            if (remaining <= 0) return;
            if (item.Motion == null) item.Motion = item.Visual.Compositor.CreateScalarKeyFrameAnimation();
            item.Motion.InsertKeyFrame(0, x);
            if (linearEasing == null) linearEasing = item.Visual.Compositor.CreateLinearEasingFunction();
            item.Motion.InsertKeyFrame(1, -(float)(geometry.Width * displayScale), linearEasing);
            item.Motion.Duration = TimeSpan.FromMilliseconds(Math.Max(1, remaining));
            item.Visual.StartAnimation("Translation.X", item.Motion);
        }
        static Color ColorOf(uint value) => Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        void Update()
        {
            if (host.ActualWidth <= 0 || host.ActualHeight <= 0) return;
            // Common video-relative coordinates keep upstream's minimum font size and
            // fixed margins from changing density on small portrait viewports.
            const double height = 360;
            double aspect = player.PlaybackSession.NaturalVideoHeight > 0 ?
                (double)player.PlaybackSession.NaturalVideoWidth / player.PlaybackSession.NaturalVideoHeight : 16.0 / 9;
            double width = height * aspect;
            double fitScale = Math.Min(host.ActualWidth / width, host.ActualHeight / height);
            bool resized = displayScale != fitScale;
            displayScale = fitScale;
            if (canvas.Width != width * fitScale) canvas.Width = width * fitScale;
            if (canvas.Height != height * fitScale) canvas.Height = height * fitScale;
            double left = (host.ActualWidth - width * fitScale) / 2, top = (host.ActualHeight - height * fitScale) / 2;
            if (Canvas.GetLeft(canvas) != left) Canvas.SetLeft(canvas, left);
            if (Canvas.GetTop(canvas) != top) Canvas.SetTop(canvas, top);
            double time = player.PlaybackSession.Position.TotalMilliseconds;
            double rate = Math.Max(0.1, player.PlaybackSession.PlaybackRate);
            bool playing = player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;
            long clock = Stopwatch.GetTimestamp();
            double expected = previousTime + (previousPlaying ? (clock - previousClock) * 1000.0 / Stopwatch.Frequency * previousRate : 0);
            bool sync = resized || previousTime < 0 || playing != previousPlaying || rate != previousRate || Math.Abs(time - expected) > 80;
            double fontScale = Math.Max(.1, Math.Min(2, FontScale));
            double duration = Math.Max(1, Math.Min(10, DurationSeconds)) * 1000 * rate;
            int limit = Math.Max(1, Math.Min(120, CommentLimit));
            bool refresh = filterVersion != Filter.Version;
            if (refresh) { filtered = comments.Where(c => Filter.Allows(c.Body)).ToList(); filterVersion = Filter.Version; }
            if (refresh || fontScale != previousScale || duration != previousDuration || width != previousWidth || limit != previousLimit ||
                time < previousTime || time - previousTime > 1000 || !Enabled) Reset();
            previousTime = time; previousScale = fontScale; previousDuration = duration; previousWidth = width; previousLimit = limit;
            previousPlaying = playing; previousRate = rate; previousClock = clock;
            if (!Enabled) return;
            CommentTimeline.Fill(filtered, time, duration, limit, active);
            activeSet.Clear(); foreach (var comment in active) activeSet.Add(comment);
            expired.Clear(); foreach (var comment in visible.Keys) if (!activeSet.Contains(comment)) expired.Add(comment);
            foreach (var comment in expired) { Release(visible[comment]); visible.Remove(comment); }
            foreach (var comment in active)
            {
                Rendered item;
                if (!visible.TryGetValue(comment, out item))
                {
                    item = new Rendered(); visible.Add(comment, item);
                    var commands = comment.Commands ?? new string[0];
                    var mode = commands.Contains("ue") ? HohoemaCommentLayout.Mode.Top : commands.Contains("shita") ? HohoemaCommentLayout.Mode.Bottom : HohoemaCommentLayout.Mode.Scrolling;
                    var ui = pool.Count == 0 ? new NicoPlayerHohoema.Views.CommentUI() : pool.Pop();
                    uint color = CommentAppearance.ResolveColor(commands);
                    ui.CommentText = Filter.DisplayText(comment.Body);
                    ui.CommentFontSize = ClassicCommentSizing.FontSize(height, fontScale, commands.Contains("big"), commands.Contains("small"));
                    ui.TextColor = ColorOf(color); ui.BackTextColor = ColorOf(HohoemaCommentLayout.Shadow(color));
                    ui.IsVisible = true; ui.TextBGOffsetX = ui.TextBGOffsetY = 1;
                    var size = ui.MeasureComment();
                    var geometry = new HohoemaCommentLayout.Item { Width = size.Width, Height = size.Height,
                        Start = comment.PositionMilliseconds, End = comment.PositionMilliseconds + duration, DisplayMode = mode };
                    if (!layout.Place(geometry, width, height)) { if (pool.Count < 120) pool.Push(ui); continue; }
                    item.UI = ui; item.Geometry = geometry;
                    ElementCompositionPreview.SetIsTranslationEnabled(ui, true);
                    item.Visual = ElementCompositionPreview.GetElementVisual(ui);
                    canvas.Children.Add(ui);
                    SyncMotion(item, width, time, rate, playing);
                }
                else if (sync) SyncMotion(item, width, time, rate, playing);
            }
        }
    }
}

