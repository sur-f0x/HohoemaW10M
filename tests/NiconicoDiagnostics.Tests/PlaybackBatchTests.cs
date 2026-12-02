using System;
using Newtonsoft.Json;
using NiconicoDiagnostics.Core;
using Xunit;
public class PlaybackBatchTests
{
    static readonly DateTimeOffset Now = new DateTimeOffset(2026, 11, 7, 0, 0, 0, TimeSpan.Zero);
    [Fact]
    public void NextWaitsTenSecondsAndRunsOnlyOnce()
    {
        var actions = new PlaybackActionSchedule();
        actions.StartNext(Now);
        Assert.Equal(0.5, actions.NextProgress(Now.AddSeconds(5)));
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddSeconds(9)));
        Assert.Equal(ScheduledPlaybackAction.Next, actions.Tick(Now.AddSeconds(10)));
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddSeconds(11)));
    }
    [Fact]
    public void CancelPreventsAutomaticNext()
    {
        var actions = new PlaybackActionSchedule();
        actions.StartNext(Now);
        actions.CancelNext();
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddMinutes(1)));
    }
    [Fact]
    public void SleepTakesPriorityAndCancelsPendingNext()
    {
        var actions = new PlaybackActionSchedule();
        actions.SetSleep(15, Now);
        actions.StartNext(Now.AddMinutes(15).AddSeconds(-10));
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddMinutes(14)));
        Assert.Equal(ScheduledPlaybackAction.Pause, actions.Tick(Now.AddMinutes(15)));
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddMinutes(16)));
    }
    [Fact]
    public void SleepCanBeCancelledAndReplaced()
    {
        var actions = new PlaybackActionSchedule();
        actions.SetSleep(15, Now);
        actions.SetSleep(30, Now);
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddMinutes(15)));
        actions.SetSleep(0, Now);
        Assert.Equal(ScheduledPlaybackAction.None, actions.Tick(Now.AddMinutes(30)));
    }
    [Fact]
    public void NewPreferencesSurviveRoundTrip()
    {
        var original = new PlaybackPreferences {
            RepeatVideo = true, AutoPlayNext = true, PlaybackRate = 1.5,
            Volume = 0.3, Muted = true, CommentFontScale = 1.2,
            CommentOpacity = 0.5, CommentDuration = 4, CommentColor = "#FF0000",
            NGCommentEnabled = true, NGCommentPatterns = "test", GrassMower = true,
            ForwardSeekSeconds = 45, BackSeekSeconds = 15
        };
        Assert.Equal(JsonConvert.SerializeObject(original),
            JsonConvert.SerializeObject(PlaybackPreferences.Parse(JsonConvert.SerializeObject(original))));
    }
    [Fact]
    public void OldPreferencesReceiveNewDefaults()
    {
        var settings = PlaybackPreferences.Parse("{'Quality':1,'CommentLimit':20}");
        Assert.Equal(VideoQualityPreference.UpTo480p, settings.Quality);
        Assert.Equal(1, settings.PlaybackRate);
        Assert.Equal(30, settings.ForwardSeekSeconds);
        Assert.Equal(10, settings.BackSeekSeconds);
        Assert.False(settings.AutoPlayNext);
        Assert.False(settings.RepeatVideo);
    }
    [Fact]
    public void InvalidNumericSettingsFallBack()
    {
        var settings = new PlaybackPreferences {
            PlaybackRate = double.NaN, Volume = double.PositiveInfinity,
            CommentFontScale = -1, CommentOpacity = 5,
            CommentDuration = 0, ForwardSeekSeconds = 999, BackSeekSeconds = 0,
            CommentColor = "invalid", NGCommentPatterns = null
        };
        settings.Normalize();
        Assert.Equal(1, settings.PlaybackRate);
        Assert.Equal(1, settings.Volume);
        Assert.Equal(1, settings.CommentFontScale);
        Assert.Equal(1, settings.CommentOpacity);
        Assert.Equal(8, settings.CommentDuration);
        Assert.Equal(30, settings.ForwardSeekSeconds);
        Assert.Equal(10, settings.BackSeekSeconds);
        Assert.Equal("#FFFFFF", settings.CommentColor);
        Assert.Equal("", settings.NGCommentPatterns);
    }
    [Fact]
    public void CommentFilterUsesRegexAndCanBeDisabled()
    {
        var filter = new CommentFilter();
        filter.Configure(true, "^spam\r\n広告", false);
        Assert.False(filter.Allows("SPAM text"));
        Assert.False(filter.Allows("広告です"));
        Assert.True(filter.Allows("normal comment"));
        filter.Configure(false, ".*", false);
        Assert.True(filter.Allows("anything"));
    }
    [Fact]
    public void InvalidPatternDoesNotDisableValidLines()
    {
        var filter = new CommentFilter();
        filter.Configure(true, "[\nspam", false);
        Assert.NotNull(filter.Error);
        Assert.False(filter.Allows("spam"));
        Assert.True(filter.Allows("safe"));
    }
    [Fact]
    public void GrassMowerOnlyChangesRepeatedLaughter()
    {
        var filter = new CommentFilter();
        filter.Configure(false, "", true);
        Assert.Equal("草ｗ!w abc", filter.DisplayText("草ｗｗｗ!www abc"));
        filter.Configure(false, "", false);
        Assert.Equal("www", filter.DisplayText("www"));
    }
}
