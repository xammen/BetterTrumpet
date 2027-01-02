using EarTrumpet.DataModel.AppInformation;
using EarTrumpet.DataModel.Audio;
using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.MMDeviceAPI;
using EarTrumpet.Logic;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace EarTrumpet.DataModel.WindowsAudio.Internal
{
    class AudioDeviceSession : BindableBase, IAudioSessionEvents, IAudioDeviceSession, IAudioDeviceSessionInternal, IAutomaticVolumeWrite
    {
        public IAudioDevice Parent
        {
            get
            {
                if (_parent.TryGetTarget(out var parent))
                {
                    return parent;
                }
                return null;
            }
        }

        public float Volume
        {
            get
            {
                return App.Settings.UseLogarithmicVolume ? _volume.ToDisplayVolume() : _volume;
            }
            set
            {
                SetVolume(value, Guid.Empty);
            }
        }

        public bool IsMuted
        {
            get => _isMuted;
            set
            {
                SetMute(value, Guid.Empty);
            }
        }

        public string DisplayName { get; private set; }
        public string ExeName => _appInfo.ExeName;
        public string IconPath { get; private set; }
        public Guid GroupingParam { get; private set; }
        public float PeakValue1 { get; private set; }
        public float PeakValue2 { get; private set; }
        public bool IsDesktopApp => _appInfo.IsDesktopApp;
        public string AppId => _appInfo.PackageInstallPath;

        public SessionState State
        {
            get
            {
                if (_isDisconnected)
                {
                    return SessionState.Expired;
                }
                else if (_isMoved)
                {
                    return SessionState.Moved;
                }

                switch (_state)
                {
                    case AudioSessionState.Active:
                        return SessionState.Active;
                    case AudioSessionState.Inactive:
                        return SessionState.Inactive;
                    case AudioSessionState.Expired:
                        return SessionState.Expired;
                    default:
                        throw new NotImplementedException();
                }
            }
        }

        public int ProcessId { get; }

        public string Id => _id;

        public bool IsSystemSoundsSession { get; }

        public ObservableCollection<IAudioDeviceSession> Children { get; private set; }
        public IEnumerable<IAudioDeviceSessionChannel> Channels => _channels.Channels;

        private readonly string _id;
        private readonly IAudioSessionControl _session;
        private readonly ISimpleAudioVolume _simpleVolume;
        private readonly IAudioMeterInformation _meter;
        private readonly Dispatcher _dispatcher;
        private readonly IAppInfo _appInfo;
        private readonly Action<IAppInfo> _onAppStopped;
        private readonly AudioDeviceSessionChannelCollection _channels;
        private readonly Action<AudioSessionDisconnectReason> _onDisconnected;
        private readonly AppVolumeMemory _volumeMemory;
        private readonly string _volumeMemoryKey;
        private float _volume;
        private AudioSessionState _state;
        private bool _isMuted;
        private volatile bool _isDisconnected;
        private int _disconnectIssued;
        private bool _isMoved;
        private bool _moveOnInactive;
        private int _isRegistered;
        private volatile bool _isReleased;
        private bool _automaticVolumeChangePending;
        private WeakReference<IAudioDevice> _parent;

        private bool IsActiveCallback => Volatile.Read(ref _isRegistered) == 1 && !_isDisconnected && !_isReleased;

        public AudioDeviceSession(IAudioDevice parent, IAudioSessionControl session, Dispatcher foregroundDispatcher, Action<AudioSessionDisconnectReason> onDisconnected = null, AppVolumeMemory volumeMemory = null)
        {
            _volumeMemory = volumeMemory;
            _dispatcher = foregroundDispatcher;
            _session = session;
            _onDisconnected = onDisconnected;

            try
            {
                _meter = (IAudioMeterInformation)_session;
                _simpleVolume = (ISimpleAudioVolume)session;
                _channels = new AudioDeviceSessionChannelCollection((IChannelAudioVolume)session, _dispatcher);
                _state = _session.GetState();
                GroupingParam = _session.GetGroupingParam();
                _simpleVolume.GetMasterVolume(out _volume);
                _isMuted = _simpleVolume.GetMute() != 0;
                IsSystemSoundsSession = ((IAudioSessionControl2)_session).IsSystemSoundsSession() == HRESULT.S_OK;
                ProcessId = ReadProcessId();
                _parent = new WeakReference<IAudioDevice>(parent);

                _appInfo = AppInformationFactory.CreateForProcess(ProcessId, trackProcess: true);
                // Never remember microphone or system-sound levels as application playback preferences.
                if (_volumeMemory != null && !IsSystemSoundsSession && parent.Parent?.Kind == AudioDeviceKind.Playback.ToString())
                {
                    _volumeMemoryKey = AppVolumeMemory.CreateKey(_appInfo.IsDesktopApp,
                        _appInfo.PackageInstallPath, _appInfo.SmallLogoPath, _appInfo.ExeName);
                }

                _onAppStopped = _ => DisconnectSession();
                _appInfo.Stopped += _onAppStopped;

                // Initialize all fields callbacks may observe before registering for COM notifications.
                ((IAudioSessionControl2)_session).GetSessionInstanceIdentifier(out _id);

                Trace.WriteLine($"AudioDeviceSession Create {ExeName} {_id}");

                ChooseIconPath(session.GetIconPath());
                ChooseDisplayName(ReadSessionDisplayName());

                if (parent.Parent != null && parent.Parent.Kind == AudioDeviceKind.Recording.ToString())
                {
                    _isDisconnected = IsSystemSoundsSession;
                }

                if (!_isDisconnected)
                {
                    Volatile.Write(ref _isRegistered, 1);
                    try
                    {
                        _session.RegisterAudioSessionNotification(this);
                    }
                    catch
                    {
                        Volatile.Write(ref _isRegistered, 0);
                        throw;
                    }
                }

                if (!_isDisconnected && parent.Parent != null && parent.Parent.Kind != AudioDeviceKind.Recording.ToString())
                {
                    SyncPersistedEndpoint(parent);
                }
            }
            catch
            {
                _isReleased = true;
                _isDisconnected = true;

                if (_appInfo != null && _onAppStopped != null)
                {
                    _appInfo.Stopped -= _onAppStopped;
                }

                if (Volatile.Read(ref _isRegistered) == 1)
                {
                    // Never call UnregisterAudioSessionNotification synchronously inside a COM callback.
                    _ = Task.Run(Release);
                }
                else
                {
                    GC.SuppressFinalize(this);
                }

                throw;
            }
        }

        /// <summary>
        /// Applies the app's remembered volume when this is the first stream of a process that
        /// started while we run (see AppVolumeMemory.TryRecallForLaunch). Called for every new
        /// session object so each one claims its process, re-enumerated ones included.
        /// Runs per leaf stream, before grouping/visibility filtering, so hidden apps are covered.
        /// </summary>
        internal void ApplyRememberedVolume(bool isNewStream)
        {
            try
            {
                if (_volumeMemoryKey == null || State == SessionState.Expired ||
                    !_volumeMemory.TryRecallForLaunch(_volumeMemoryKey, ProcessId, isNewStream, out var rememberedVolume))
                {
                    return;
                }

                // App rules come first. The flyout applies Lock, Launch and folder defaults only when an
                // app first appears, not when a new process joins an app already shown, so restoring
                // here would leave that process at the remembered volume instead of the rule's.
                if (App.Settings != null &&
                    (App.Settings.GetAppRule(ExeName)?.HasVolumeRule == true || App.Settings.TryGetFolderVolume(AppId, out _)))
                {
                    Trace.WriteLine($"AudioDeviceSession RestoreRememberedVolume skipped, app rule {ExeName} pid={ProcessId}");
                    return;
                }

                Trace.WriteLine($"AudioDeviceSession RestoreRememberedVolume {ExeName} pid={ProcessId} volume={rememberedVolume}");
                // Automatic context: no undo step, no re-save, mute state untouched.
                SetVolumeScalar(rememberedVolume, AutomaticVolumeWriteContext.Id, updateMute: false);
            }
            catch (Exception ex)
            {
                // A failed restore must not drop the session from the mixer.
                Trace.WriteLine($"AudioDeviceSession RestoreRememberedVolume failed {ExeName} {ex.Message}");
            }
        }

        internal void Release()
        {
            _isReleased = true;

            // ProcessWatcherService holds the app info for as long as the process lives (our own
            // process: forever), so leaving this handler attached kept every released session alive.
            if (_appInfo != null && _onAppStopped != null)
            {
                _appInfo.Stopped -= _onAppStopped;
            }

            if (Interlocked.Exchange(ref _isRegistered, 0) == 1)
            {
                try
                {
                    _session.UnregisterAudioSessionNotification(this);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"AudioDeviceSession Release Failed: {ex}");
                }
            }

            GC.SuppressFinalize(this);
        }

        ~AudioDeviceSession()
        {
            if (Interlocked.Exchange(ref _isRegistered, 0) == 1)
            {
                try
                {
                    _session.UnregisterAudioSessionNotification(this);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"AudioDeviceSession dtor Failed: {ex}");
                }
            }
        }

        public void Hide()
        {
            Trace.WriteLine($"AudioDeviceSession MoveFromDevice {ExeName} {Id}");

            if (_state == AudioSessionState.Active)
            {
                _moveOnInactive = true;
            }
            else
            {
                _isMoved = true;
                RaisePropertyChanged(nameof(State));
            }
        }

        public void UnHide()
        {
            Trace.WriteLine($"AudioDeviceSession UnHide {ExeName} {Id}");

            _isMoved = false;
            _moveOnInactive = false;

            RaisePropertyChanged(nameof(State));
        }

        public void MoveToDevice(string id, bool hide)
        {
            if (_parent.TryGetTarget(out var parent))
            {
                ((IAudioDeviceManagerWindowsAudio)parent.Parent).SetDefaultEndPoint(id, ProcessId);
            }
        }

        void IAutomaticVolumeWrite.SetVolumeAutomatically(float value)
        {
            SetVolume(value, AutomaticVolumeWriteContext.Id);
        }

        void IAutomaticVolumeWrite.SetMuteAutomatically(bool value)
        {
            SetMute(value, AutomaticVolumeWriteContext.Id);
        }

        bool IAutomaticVolumeWrite.ConsumeAutomaticVolumeChange()
        {
            var wasAutomatic = _automaticVolumeChangePending;
            _automaticVolumeChangePending = false;
            return wasAutomatic;
        }

        private void SetVolume(float value, Guid eventContext)
        {
            value = value.Bound(0, 1f);

            if (App.Settings.UseLogarithmicVolume)
            {
                value = value.ToLogVolume();
            }

            SetVolumeScalar(value, eventContext);
        }

        private void SetVolumeScalar(float value, Guid eventContext, bool updateMute = true)
        {
            if (_volume == value)
            {
                // A deliberate write of the current value is still user intent.
                RememberIfUserWrite(value, eventContext);
                return;
            }

            try
            {
                _simpleVolume.SetMasterVolume(value, ref eventContext);
                _volume = value;
                RememberIfUserWrite(value, eventContext);
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                // Expected in some cases.
            }

            if (updateMute)
            {
                SetMute(
                    App.Settings.UseLogarithmicVolume ? _volume <= (1 / 100f).ToLogVolume() : _volume.ToVolumeInt() == 0,
                    eventContext);
            }
        }

        private void RememberIfUserWrite(float value, Guid eventContext)
        {
            if (_volumeMemoryKey != null && eventContext == Guid.Empty)
            {
                _volumeMemory.Remember(_volumeMemoryKey, value);
            }
        }

        private void SetMute(bool value, Guid eventContext)
        {
            if (value == _isMuted)
            {
                return;
            }

            try
            {
                _simpleVolume.SetMute(value ? 1 : 0, ref eventContext);
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                // Expected in some cases.
            }
        }

        public void UpdatePeakValueBackground()
        {
            var newValues = Helpers.ReadPeakValues(_meter);
            PeakValue1 = newValues[0];
            PeakValue2 = newValues[1];
        }

        private void ChooseDisplayName(string displayNameFromSession)
        {
            if (!string.IsNullOrWhiteSpace(displayNameFromSession))
            {
                DisplayName = displayNameFromSession;
            }
            else if (!string.IsNullOrWhiteSpace(_appInfo.DisplayName))
            {
                DisplayName = _appInfo.DisplayName;
            }
            else
            {
                DisplayName = _appInfo.ExeName;
            }
        }

        private void ChooseIconPath(string iconPathFromSession)
        {
            if (!string.IsNullOrWhiteSpace(iconPathFromSession) && !IsSystemSoundsSession)
            {
                IconPath = iconPathFromSession;
            }
            else if (!string.IsNullOrWhiteSpace(_appInfo.SmallLogoPath))
            {
                IconPath = _appInfo.SmallLogoPath;
            }
            else
            {
                IconPath = null;
            }
        }

        private int ReadProcessId()
        {
            var hr = ((IAudioSessionControl2)_session).GetProcessId(out uint pid);

            if (hr == (int)HRESULT.AUDCLNT_S_NO_SINGLE_PROCESS ||
                hr == (int)HRESULT.S_OK)
            {
                // NOTE: This is a workaround for what seems to be a Windows 10 OS bug.
                // Sometimes the session (which is IsSystemSoundsSession) has a nonzero PID.
                // The PID refers to taskhostw.exe.  In these cases the session is correctly
                // wired up and does reflect the system sounds.  If we restart the app the system
                // will give us a session which has IsSystemSounds=true/pid=0, so this seems to be a bug
                // in letting system sounds played through taskhostw.exe bleed through.
                return IsSystemSoundsSession ? 0 : (int)pid;
            }

            throw Marshal.GetExceptionForHR(hr);
        }

        private void SyncPersistedEndpoint(IAudioDevice parent)
        {
            // NOTE: This is to work around what we believe to be a Windows 10 OS bug!
            // The audio session redirection feature became available in 1803 and this bug appears
            // to impact some or all UWP applications.
            //
            // Repro:
            // - Using a UWP app like Minesweeper
            // - Open the app on default device A and play a sound (observe sound plays on A)
            // - Move the app to device B
            // - Play a sound (observe the sound plays on B)
            // - Close app
            // - Open app again and play a sound
            // EXPECTED: App plays on device B since it is configured and available
            // ACTUAL: App plays on device A which is incorrect.
            //
            // We work around this by attempting to move the session to the specified persisted endpoint.
            // If we fail for any reason (including that device no longer being available at all), we expect
            // to continue without issue using the current parent device.
            var persistedDeviceId = ((IAudioDeviceManagerWindowsAudio)Parent.Parent).GetDefaultEndPoint(ProcessId);
            if (!string.IsNullOrWhiteSpace(persistedDeviceId))
            {
                if (parent.Id != persistedDeviceId)
                {
                    Trace.WriteLine($"FORCE-MOVE: {_state} {parent.Id} -> {persistedDeviceId}");

                    MoveToDevice(persistedDeviceId, false);

                    // There is an inherence race condition in the system when calling the API to move the session to
                    // another endpoint.  The system will very quickly make the session Active and then Inactive.  This
                    // event causes us to lose the _isMoved/_moveOnInactive state, which means the session becomes visible again.
                    // In order to work around this, we add a short delay so the system will have issued the events and either the
                    // session is still playing (in which case the user will see it) or it is back to Inactive and we can hide it.
                    var delay = Task.Delay(TimeSpan.FromMilliseconds(200));
                    delay.ContinueWith((_) =>
                    {
                        if (!IsActiveCallback)
                        {
                            return;
                        }

                        _dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (!IsActiveCallback)
                            {
                                return;
                            }

                            if (_state == AudioSessionState.Active)
                            {
                                _moveOnInactive = true;
                            }
                            else
                            {
                                _isMoved = true;
                            }

                            RaisePropertyChanged(nameof(State));
                        }));
                    });
                }
            }
        }

        private string ReadSessionDisplayName()
        {
            try
            {
                var displayName = _session.GetDisplayName();
                if (displayName.StartsWith("@"))
                {
                    StringBuilder sb = new StringBuilder(512);
                    if (Shlwapi.SHLoadIndirectString(displayName, sb, sb.Capacity, IntPtr.Zero) == 0)
                    {
                        displayName = sb.ToString();
                    }
                }

                return displayName;
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                // Expected in some cases.
            }
            return null;
        }

        private void DisconnectSession(AudioSessionDisconnectReason? disconnectReason = null)
        {
            if (_isReleased || Interlocked.Exchange(ref _disconnectIssued, 1) != 0)
            {
                return;
            }

            if (disconnectReason.HasValue)
            {
                Trace.WriteLine($"AudioDeviceSession DisconnectSession {ExeName} {_id} reason={disconnectReason.Value}");
            }
            else
            {
                Trace.WriteLine($"AudioDeviceSession DisconnectSession {ExeName} {_id}");
            }

            _isDisconnected = true;
            _dispatcher.BeginInvoke((Action)(() =>
            {
                if (_isReleased)
                {
                    return;
                }

                RaisePropertyChanged(nameof(State));
            }));

            if (disconnectReason.HasValue)
            {
                _onDisconnected?.Invoke(disconnectReason.Value);
            }
        }

        void IAudioSessionEvents.OnSimpleVolumeChanged(float NewVolume, int NewMute, ref Guid EventContext)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            _volume = NewVolume;
            _isMuted = NewMute != 0;
            var automatic = EventContext == AutomaticVolumeWriteContext.Id;

            _dispatcher.BeginInvoke((Action)(() =>
            {
                if (!IsActiveCallback)
                {
                    return;
                }

                _automaticVolumeChangePending = automatic;
                RaisePropertyChanged(nameof(Volume));
                RaisePropertyChanged(nameof(IsMuted));
                _automaticVolumeChangePending = false;
            }));
        }

        void IAudioSessionEvents.OnGroupingParamChanged(ref Guid NewGroupingParam, ref Guid EventContext)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            GroupingParam = NewGroupingParam;
            Trace.WriteLine($"AudioDeviceSession OnGroupingParamChanged {ExeName} {_id}");
            _dispatcher.BeginInvoke((Action)(() =>
            {
                if (!IsActiveCallback)
                {
                    return;
                }

                RaisePropertyChanged(nameof(GroupingParam));
            }));
        }

        void IAudioSessionEvents.OnStateChanged(AudioSessionState NewState)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            Trace.WriteLine($"AudioDeviceSession OnStateChanged {NewState} {ExeName} pid={ProcessId}");

            _state = NewState;

            if (_isMoved && NewState == AudioSessionState.Active)
            {
                _isMoved = false;
            }
            else if (_moveOnInactive && NewState == AudioSessionState.Inactive)
            {
                _isMoved = true;
                _moveOnInactive = false;
            }

            _dispatcher.BeginInvoke((Action)(() =>
            {
                if (!IsActiveCallback)
                {
                    return;
                }

                RaisePropertyChanged(nameof(State));
            }));
        }

        void IAudioSessionEvents.OnDisplayNameChanged(string NewDisplayName, ref Guid EventContext)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            ChooseDisplayName(NewDisplayName);

            _dispatcher.BeginInvoke((Action)(() =>
            {
                if (!IsActiveCallback)
                {
                    return;
                }

                RaisePropertyChanged(nameof(DisplayName));
            }));
        }

        void IAudioSessionEvents.OnSessionDisconnected(AudioSessionDisconnectReason DisconnectReason)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            DisconnectSession(DisconnectReason);
        }

        void IAudioSessionEvents.OnChannelVolumeChanged(uint ChannelCount, IntPtr afNewChannelVolume, uint ChangedChannel, ref Guid EventContext)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            var channelVolumesValues = new float[ChannelCount];
            Marshal.Copy(afNewChannelVolume, channelVolumesValues, 0, (int)ChannelCount);

            for (var i = 0; i < ChannelCount; i++)
            {
                _channels.Channels[i].SetLevel(channelVolumesValues[i]);
            }
        }

        void IAudioSessionEvents.OnIconPathChanged(string NewIconPath, ref Guid EventContext)
        {
            if (!IsActiveCallback)
            {
                return;
            }

            ChooseIconPath(NewIconPath);
            _dispatcher.BeginInvoke((Action)(() =>
            {
                if (!IsActiveCallback)
                {
                    return;
                }

                RaisePropertyChanged(nameof(IconPath));
            }));
        }
    }
}
