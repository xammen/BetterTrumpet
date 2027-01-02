using EarTrumpet.DataModel.Audio;
using EarTrumpet.Diagnosis;
using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.MMDeviceAPI;
using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace EarTrumpet.DataModel.WindowsAudio.Internal
{
    class AudioDeviceManager : IMMNotificationClient, IAudioDeviceManager, IAudioDeviceManagerWindowsAudio
    {
        public event EventHandler<IAudioDevice> DefaultChanged;
        public event EventHandler Loaded;

        public ObservableCollection<IAudioDevice> Devices { get; }
        public string Kind => _kind.ToString();

        public IAudioDevice Default
        {
            get => _default;
            set
            {
                // Windows is always asked, even for the device we believe is already the default:
                // should our view ever be stale, picking a device still has to work (#87).
                SetDefaultDevice(value, ERole.eConsole);
                SetDefaultDevice(value, ERole.eMultimedia);

                if (value != _default)
                {
                    // The system confirmation callback may never fire (virtual/RDP devices),
                    // so commit the requested default immediately. QueryDefaultDevice stays
                    // authoritative: if Windows later reports a different endpoint, the
                    // regular DefaultChanged path corrects this value.
                    _default = value;
                    DefaultChanged?.Invoke(this, Default);
                }
            }
        }


        private EDataFlow Flow => _kind == AudioDeviceKind.Playback ? EDataFlow.eRender : EDataFlow.eCapture;

        private static AutoPolicyConfigClientWin7 s_PolicyConfigClient = null;

        private IMMDeviceEnumerator _enumerator;
        private IAudioDevice _default;
        private bool _isLoaded;
        private string _lastTracedRoles;
        private readonly Dispatcher _dispatcher;
        private readonly AudioDeviceKind _kind;
        private readonly AudioPolicyConfig _policyConfigService;
        private readonly ConcurrentDictionary<string, IAudioDevice> _deviceMap = new ConcurrentDictionary<string, IAudioDevice>();
        private readonly FilteredCollectionChain<IAudioDevice> _deviceFilter;
        private readonly ObservableCollection<IAudioDevice> _devices = new ObservableCollection<IAudioDevice>();

        public AudioDeviceManager(AudioDeviceKind kind)
        {
            _kind = kind;
            _dispatcher = Dispatcher.CurrentDispatcher;
            _policyConfigService = new AudioPolicyConfig(Flow);
            _deviceFilter = new FilteredCollectionChain<IAudioDevice>(_devices, _dispatcher);
            Devices = _deviceFilter.Items;

            TraceLine($"Create");

            Task.Factory.StartNew(() =>
            {
                try
                {
                    _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                    _enumerator.RegisterEndpointNotificationCallback(this);

                    var devices = _enumerator.EnumAudioEndpoints(Flow, DeviceState.ACTIVE);
                    uint deviceCount = devices.GetCount();
                    for (uint i = 0; i < deviceCount; i++)
                    {
                        ((IMMNotificationClient)this).OnDeviceAdded(devices.Item(i).GetId());
                    }

                    _dispatcher.Invoke((Action)(() =>
                    {
                        QueryDefaultDevice();
                        _isLoaded = true;
                        Loaded?.Invoke(this, null);
                    }));
                }
                catch (Exception ex)
                {
                    // Even through we're going to be broken, show the tray icon so the user can collect debug data.
                    ErrorReporter.LogWarning(ex);

                    _dispatcher.Invoke((Action)(() =>
                    {
                        Loaded?.Invoke(this, null);
                    }));
                }
            });

            TraceLine($"Create Exit");
        }

        ~AudioDeviceManager()
        {
            try
            {
                _enumerator.UnregisterEndpointNotificationCallback(this);
            }
            catch (Exception ex)
            {
                TraceLine($"{ex}");
            }
        }

        private void QueryDefaultDevice()
        {
            var previous = _default;
            ClearOwnRoute();
            // The Windows Sound panel and tray volume flag the Console role as "the" default.
            // Third-party tools/drivers can move Console without Multimedia (or vice versa), so
            // reading Multimedia alone left BetterTrumpet pinned on a stale device (#71/#72).
            // Windows can announce a default before the endpoint reaches us as added; we then
            // hold null and Add() queries again, rather than falling back to the Multimedia
            // endpoint, which left the flyout on the wrong device for good.
            var consoleId = GetDefaultDeviceId(ERole.eConsole);
            var multimediaId = GetDefaultDeviceId(ERole.eMultimedia);
            TryFind(consoleId ?? multimediaId, out _default);
            var roles = $"QueryDefaultDevice roles console={consoleId} multimedia={multimediaId} communications={GetDefaultDeviceId(ERole.eCommunications)} resolved={_default?.Id ?? "(not added yet)"}";
            if (roles != _lastTracedRoles)
            {
                // Windows announces each role separately, so most queries find nothing new.
                _lastTracedRoles = roles;
                TraceLine(roles);
            }

            // Compare instances: a device removed and re-added keeps its id but is a new object.
            if (!ReferenceEquals(previous, _default))
            {
                DefaultChanged?.Invoke(this, _default);
            }
        }

        // When our own process is routed to a device (Windows volume mixer, our flyout, SoundSwitch's
        // "switch the foreground app"), Windows reports that device to us as the system default,
        // whatever the real one is. The route outlives restarts, so BetterTrumpet could stay
        // stuck on one device for good (#71, #87). A mixer has no use for such a route: drop it.
        // If that moves our default, Windows notifies us and we query again.
        private void ClearOwnRoute()
        {
            var route = GetDefaultEndPoint(Environment.ProcessId);
            if (route != null)
            {
                TraceLine($"ClearOwnRoute {route}");
                _policyConfigService.SetDefaultEndPoint(null, Environment.ProcessId);
            }
        }

        private string GetDefaultDeviceId(ERole role)
        {
            try
            {
                return _enumerator.GetDefaultAudioEndpoint(Flow, role).GetId();
            }
            catch (Exception ex) when (ex.Is(HRESULT.ERROR_NOT_FOUND))
            {
                return null;
            }
        }

        public bool SetDefaultDevice(IAudioDevice device, ERole role = ERole.eMultimedia)
        {
            TraceLine($"SetDefaultDevice {device.Id}");

            if (s_PolicyConfigClient == null)
            {
                s_PolicyConfigClient = new AutoPolicyConfigClientWin7();
            }

            // Racing with the system, the device may not be valid anymore.
            try
            {
                s_PolicyConfigClient.SetDefaultEndpoint(device.Id, role);
                return true;
            }
            catch (Exception ex)
            {
                TraceLine($"{ex}");
                return false;
            }
        }

        public IAudioDevice GetDefaultDevice(ERole eRole = ERole.eMultimedia)
        {
            try
            {
                var rawDevice = _enumerator.GetDefaultAudioEndpoint(Flow, eRole);
                TryFind(rawDevice.GetId(), out var device);
                return device;
            }
            catch (Exception ex) when (ex.Is(HRESULT.ERROR_NOT_FOUND))
            {
                // Expected.
                return null;
            }
        }

        public void MoveHiddenAppsToDevice(string appId, string id)
        {
            foreach (var device in _devices)
            {
                ((IAudioDeviceInternal)device).MoveHiddenAppsToDevice(appId, id);
            }
        }

        public void UnhideSessionsForProcessId(string deviceId, int processId)
        {
            if (TryFind(deviceId, out var device))
            {
                ((IAudioDeviceInternal)device).UnhideSessionsForProcessId(processId);
            }
        }

        public void UpdatePeakValues()
        {
            foreach (var device in _devices.ToArray())
            {
                ((IAudioDeviceInternal)device).UpdatePeakValue();
            }
        }

        void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId)
        {
            if (TryFind(pwstrDeviceId, out _))
            {
                return;
            }

            try
            {
                var device = _enumerator.GetDevice(pwstrDeviceId);
                if (((IMMEndpoint)device).GetDataFlow() != Flow)
                {
                    return;
                }

                TraceLine($"OnDeviceAdded {pwstrDeviceId}");

                if (device.GetState() == DeviceState.ACTIVE)
                {
                    var newDevice = new AudioDevice(this, device, _dispatcher);
                    bool added = false;

                    _dispatcher.Invoke((Action)(() =>
                    {
                        // We must check again on the UI thread to avoid adding a duplicate device.
                        if (!TryFind(pwstrDeviceId, out _))
                        {
                            Add(newDevice);
                            added = true;
                        }
                    }));

                    if (!added)
                    {
                        // Release asynchronously so COM unregister calls do not run while OnDeviceAdded blocks on the UI thread.
                        _dispatcher.BeginInvoke((Action)newDevice.Release);
                    }
                }
            }
            catch (Exception ex)
            {
                // We catch Exception here because IMMDevice::Activate can return E_POINTER/NullReferenceException, as well as other expcetions listed here:
                // https://docs.microsoft.com/en-us/dotnet/framework/interop/how-to-map-hresults-and-exceptions
                TraceLine($"{ex}");
            }
        }

        void IMMNotificationClient.OnDeviceRemoved(string pwstrDeviceId)
        {
            if (!TryFind(pwstrDeviceId, out _))
            {
                return;
            }

            TraceLine($"OnDeviceRemoved {pwstrDeviceId}");

            _dispatcher.Invoke((Action)(() =>
            {
                if (TryFind(pwstrDeviceId, out IAudioDevice dev))
                {
                    Remove(dev);
                }
            }));
        }

        void IMMNotificationClient.OnDefaultDeviceChanged(EDataFlow flow, ERole role, string pwstrDefaultDeviceId)
        {
            if (flow == Flow)
            {
                TraceLine($"OnDefaultDeviceChanged {pwstrDefaultDeviceId}");

                _dispatcher.Invoke((Action)(() =>
                {
                    QueryDefaultDevice();
                }));
            }
        }

        void IMMNotificationClient.OnDeviceStateChanged(string pwstrDeviceId, DeviceState dwNewState)
        {
            if (!TryFind(pwstrDeviceId, out _) && !IsMatchingFlow(pwstrDeviceId))
            {
                return;
            }

            TraceLine($"OnDeviceStateChanged {pwstrDeviceId} {dwNewState}");
            switch (dwNewState)
            {
                case DeviceState.ACTIVE:
                    ((IMMNotificationClient)this).OnDeviceAdded(pwstrDeviceId);
                    break;
                case DeviceState.DISABLED:
                case DeviceState.NOTPRESENT:
                case DeviceState.UNPLUGGED:
                    ((IMMNotificationClient)this).OnDeviceRemoved(pwstrDeviceId);
                    break;
                default:
                    TraceLine($"Unknown DEVICE_STATE: {dwNewState}");
                    break;
            }
        }

        private bool IsMatchingFlow(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId) || _enumerator == null)
            {
                return false;
            }

            try
            {
                var device = _enumerator.GetDevice(deviceId);
                return ((IMMEndpoint)device).GetDataFlow() == Flow;
            }
            catch (Exception ex) when (ex.Is(HRESULT.ERROR_NOT_FOUND))
            {
                return false;
            }
            catch (Exception ex)
            {
                TraceLine($"{ex}");
                return false;
            }
        }

        void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PROPERTYKEY key)
        {
            if (TryFind(pwstrDeviceId, out IAudioDevice dev))
            {
                if (PropertyKeys.PKEY_AudioEndPoint_Interface.Equals(key))
                {
                    TraceLine($"OnPropertyValueChanged {pwstrDeviceId} {key.fmtid},{key.pid}");
                    // We're racing with the system, the device may not be resolvable anymore.
                    try
                    {
                        ((AudioDevice)dev).DevicePropertiesChanged(_enumerator.GetDevice(dev.Id));
                    }
                    catch (Exception ex)
                    {
                        TraceLine($"{ex}");
                    }
                }
            }
        }

        public void SetDefaultEndPoint(string id, int pid)
        {
            if (pid == Environment.ProcessId)
            {
                // Would blind us to the system default, see ClearOwnRoute.
                return;
            }

            // Note: We found it unexpected that SetDefaultEndPoint
            // would accept an id for an 'invalid' device and then 
            // no audio will be heard from any device for the given pid.
            if (id == null || TryFind(id, out _))
            {
                _policyConfigService.SetDefaultEndPoint(id, pid);
            }
        }

        public string GetDefaultEndPoint(int processId)
        {
            if (Environment.OSVersion.IsAtLeast(OSVersions.RS4))
            {
                return _policyConfigService.GetDefaultEndPoint(processId);
            }
            return null;
        }

        public void AddFilter(Func<ObservableCollection<IAudioDevice>, ObservableCollection<IAudioDevice>> filter)
        {
            _deviceFilter.AddFilter(filter);
        }

        private void Add(IAudioDevice device)
        {
            if (_deviceMap.TryAdd(device.Id, device))
            {
                _devices.Add(device);
                if (_isLoaded)
                {
                    QueryDefaultDevice();
                }
            }
        }

        private void Remove(IAudioDevice device)
        {
            if (_deviceMap.TryRemove(device.Id, out var foundDevice))
            {
                // Listeners detach from the device on this notification, then its callbacks go.
                _devices.Remove(device);
                (foundDevice as AudioDevice)?.Release();
                if (_isLoaded && ReferenceEquals(_default, foundDevice))
                {
                    QueryDefaultDevice();
                }
            }
        }

        private bool TryFind(string deviceId, out IAudioDevice found)
        {
            if (deviceId == null)
            {
                found = null;
                return false;
            }

            return _deviceMap.TryGetValue(deviceId, out found);
        }

        private void TraceLine(string message)
        {
            System.Diagnostics.Trace.WriteLine($"AudioDeviceManager-({_kind}) {message}");
        }
    }
}
