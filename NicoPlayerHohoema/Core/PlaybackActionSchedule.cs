using System;
namespace NiconicoDiagnostics.Core
{
    public enum ScheduledPlaybackAction { None, Pause, Next }
    public sealed class PlaybackActionSchedule
    {
        DateTimeOffset? nextAt, sleepAt;
        public void StartNext(DateTimeOffset now) { nextAt = now.AddSeconds(10); }
        public void CancelNext() { nextAt = null; }
        public void SetSleep(int minutes, DateTimeOffset now)
        {
            sleepAt = minutes > 0 ? now.AddMinutes(minutes) : (DateTimeOffset?)null;
        }
        public double NextProgress(DateTimeOffset now)
        {
            return nextAt.HasValue ? Math.Max(0, Math.Min(1, (nextAt.Value - now).TotalSeconds / 10)) : 0;
        }
        public ScheduledPlaybackAction Tick(DateTimeOffset now)
        {
            if (sleepAt.HasValue && now >= sleepAt.Value)
            {
                sleepAt = null;
                CancelNext();
                return ScheduledPlaybackAction.Pause;
            }
            if (nextAt.HasValue && now >= nextAt.Value)
            {
                CancelNext();
                return ScheduledPlaybackAction.Next;
            }
            return ScheduledPlaybackAction.None;
        }
    }
}
