using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Control;

namespace EarTrumpet.DataModel
{
    /// <summary>
    /// A Windows media session and the last state it reported.
    ///
    /// Windows has a use-after-free here (Windows.Media.MediaControl.dll, see
    /// github.com/microsoft/windows-rs/issues/3734): on every change it releases the session's
    /// playback info (and timeline), builds the new one, then raises the event, all without a lock.
    /// Calling GetPlaybackInfo or GetTimelineProperties from any other thread at that moment
    /// corrupts the heap and takes the process down (#92, #69). The events themselves come one at
    /// a time, so reading inside the handler cannot collide. That is the only place we read:
    /// everything else uses the copies kept here.
    /// </summary>
    internal sealed class TrackedMediaSession
    {
        public sealed class PlaybackState
        {
            public bool IsPlaying { get; init; }
            public double Rate { get; init; }
            public bool? IsShuffleActive { get; init; }
            public MediaPlaybackAutoRepeatMode? RepeatMode { get; init; }
            public bool CanShuffle { get; init; }
            public bool CanRepeat { get; init; }
        }

        public sealed class TimelineState
        {
            public TimeSpan Start { get; init; }
            public TimeSpan End { get; init; }
            public TimeSpan Position { get; init; }
            public DateTimeOffset LastUpdated { get; init; }
        }

        // Raised on Windows' own thread, which delivers every media event of the process in turn:
        // handlers must return quickly.
        public event Action<TrackedMediaSession> PlaybackChanged;
        public event Action<TrackedMediaSession> TimelineChanged;
        public event Action<TrackedMediaSession> TrackChanged;

        // Must stay referenced for as long as we listen: once the wrapper is collected, the events
        // stop and unsubscribing does nothing.
        public GlobalSystemMediaTransportControlsSession Session { get; }
        public string AppId { get; }

        /// <summary>Null until the session first reported, at most <see cref="QuietDelay"/> after it appeared.</summary>
        public PlaybackState Playback => _playback ?? _inheritedPlayback;
        public TimelineState Timeline => _timeline ?? _inheritedTimeline;
        public bool IsPlaying => Playback?.IsPlaying == true;

        private static readonly TimeSpan QuietDelay = TimeSpan.FromMilliseconds(500);

        private readonly PlaybackState _inheritedPlayback;
        private readonly TimelineState _inheritedTimeline;
        private PlaybackState _playback;
        private TimelineState _timeline;
        private volatile bool _isStopped;

        /// <param name="previous">Sessions to take over from. Windows replaces every session object
        /// whenever one app starts or stops; without its predecessor's state, a playing app would
        /// look stopped until it next reports.</param>
        public TrackedMediaSession(GlobalSystemMediaTransportControlsSession session, TrackedMediaSession[] previous)
        {
            Session = session;
            AppId = session.SourceAppUserModelId;

            var predecessor = Array.Find(previous, other => other.AppId == AppId);
            _inheritedPlayback = predecessor?.Playback;
            _inheritedTimeline = predecessor?.Timeline;
        }

        public void Start()
        {
            Session.PlaybackInfoChanged += OnPlaybackInfoChanged;
            Session.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
            Session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            ReadOnceQuiet();
        }

        public void Stop()
        {
            _isStopped = true;
            try
            {
                Session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
                Session.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
                Session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            }
            catch (Exception ex)
            {
                // The app behind the session may already be gone.
                Trace.WriteLine($"TrackedMediaSession: Stop failed for {AppId} - {ex.Message}");
            }
        }

        /// <summary>
        /// A session that is already paused or playing when we meet it may not report for a long
        /// time, so its state has to be read once outside the events. New sessions tend to change
        /// several times in a row: wait for that to pass, and skip what was reported meanwhile.
        /// </summary>
        private async void ReadOnceQuiet()
        {
            await Task.Delay(QuietDelay).ConfigureAwait(false);
            if (_isStopped) return;

            if (_playback == null && Interlocked.CompareExchange(ref _playback, ReadPlayback(), null) == null)
            {
                PlaybackChanged?.Invoke(this);
            }

            if (_timeline == null && Interlocked.CompareExchange(ref _timeline, ReadTimeline(), null) == null)
            {
                TimelineChanged?.Invoke(this);
            }
        }

        private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        {
            Interlocked.Exchange(ref _playback, ReadPlayback());
            PlaybackChanged?.Invoke(this);
        }

        private void OnTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
        {
            Interlocked.Exchange(ref _timeline, ReadTimeline());
            TimelineChanged?.Invoke(this);
        }

        private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        {
            TrackChanged?.Invoke(this);
        }

        private PlaybackState ReadPlayback()
        {
            try
            {
                var info = Session.GetPlaybackInfo();
                if (info == null) return null;

                var controls = info.Controls;
                return new PlaybackState
                {
                    IsPlaying = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    Rate = info.PlaybackRate ?? 1.0,
                    IsShuffleActive = info.IsShuffleActive,
                    RepeatMode = info.AutoRepeatMode,
                    CanShuffle = controls?.IsShuffleEnabled == true,
                    CanRepeat = controls?.IsRepeatEnabled == true,
                };
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"TrackedMediaSession: ReadPlayback failed for {AppId} - {ex.Message}");
                return null;
            }
        }

        private TimelineState ReadTimeline()
        {
            try
            {
                var timeline = Session.GetTimelineProperties();
                return timeline == null ? null : new TimelineState
                {
                    Start = timeline.StartTime,
                    End = timeline.EndTime,
                    Position = timeline.Position,
                    LastUpdated = timeline.LastUpdatedTime,
                };
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"TrackedMediaSession: ReadTimeline failed for {AppId} - {ex.Message}");
                return null;
            }
        }
    }
}
