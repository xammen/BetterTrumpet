using EarTrumpet.DataModel.Audio;
using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.MMDeviceAPI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace EarTrumpet.DataModel.WindowsAudio.Internal
{
    class AudioDeviceSessionCollection : IAudioSessionNotification
    {
        private enum ResyncResult
        {
            Success,
            Invalidated,
            Stop
        }

        private static readonly int[] s_resyncBackoffMs = { 250, 750, 1500, 3000 };
        private const int MaxFollowUpPasses = 1;

        public ObservableCollection<IAudioDeviceSession> Sessions => _sessions;

        private readonly Dispatcher _dispatcher;
        private readonly ObservableCollection<IAudioDeviceSession> _sessions = new ObservableCollection<IAudioDeviceSession>();
        private readonly List<IAudioDeviceSession> _movedSessions = new List<IAudioDeviceSession>();
        private readonly object _syncLock = new object();
        private readonly CancellationTokenSource _releaseCts = new CancellationTokenSource();
        private readonly string _deviceId;
        private IMMDevice _device;
        private IAudioSessionManager2 _sessionManager;
        private WeakReference<IAudioDevice> _parent;
        private volatile bool _isReleased;
        private int _resyncGeneration;
        private bool _resyncActive;
        private bool _pendingReactivate;
        private bool _resyncFollowUpRequested;

        public AudioDeviceSessionCollection(IAudioDevice parent, IMMDevice device, Dispatcher foregroundDispatcher)
        {
            _parent = new WeakReference<IAudioDevice>(parent);
            _device = device;
            _deviceId = parent?.Id;
            _dispatcher = foregroundDispatcher;

            bool needsResync = false;
            try
            {
                var sessionManager = device.Activate<IAudioSessionManager2>();
                sessionManager.RegisterSessionNotification(this);
                lock (_syncLock)
                {
                    _sessionManager = sessionManager;
                }

                var enumerator = sessionManager.GetSessionEnumerator();
                int count = enumerator.GetCount();
                for (int i = 0; i < count; i++)
                {
                    if (CreateAndAddSession(enumerator.GetSession(i), requestResyncOnInvalidated: false))
                    {
                        needsResync = true;
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection Create dev={_deviceId} {ex}");
                if (IsDeviceInvalidated(ex))
                {
                    needsResync = true;
                }
            }

            if (needsResync)
            {
                ScheduleResync(reactivateManager: true);
            }
        }

        public void UpdateDevice(IMMDevice device)
        {
            if (device == null)
            {
                return;
            }

            lock (_syncLock)
            {
                if (_isReleased)
                {
                    return;
                }

                _device = device;
            }
        }

        // Called by AudioDevice.Release on the UI thread. The former finalizer could never run while
        // the session notification was registered, and threw on a null manager when it did.
        public void Release()
        {
            IAudioSessionManager2 managerToUnregister;
            lock (_syncLock)
            {
                if (_isReleased)
                {
                    return;
                }

                _isReleased = true;
                _resyncGeneration++;
                _resyncActive = false;
                _pendingReactivate = false;
                _resyncFollowUpRequested = false;
                managerToUnregister = _sessionManager;
                _sessionManager = null;
            }

            _releaseCts.Cancel();

            if (managerToUnregister != null)
            {
                try
                {
                    managerToUnregister.UnregisterSessionNotification(this);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"AudioDeviceSessionCollection Release Failed {ex}");
                }
            }

            foreach (var session in _sessions.ToArray())
            {
                ReleaseSession(session);
            }

            foreach (var session in _movedSessions.ToArray())
            {
                session.PropertyChanged -= MovedSession_PropertyChanged;
                ReleaseSession(session);
            }

            _movedSessions.Clear();
        }

        private void ReleaseSession(IAudioDeviceSession session)
        {
            if (session is AudioDeviceSessionGroup group)
            {
                foreach (var child in group.Sessions.ToArray())
                {
                    ReleaseSession(child);
                }
            }
            else if (session is AudioDeviceSession leaf)
            {
                leaf.PropertyChanged -= Session_PropertyChanged;
                leaf.Release();
            }
        }

        // isNewStream: Windows announced the session (OnSessionCreated). Enumerated sessions, at
        // startup or by a resync after a reconnect, are existing streams and never restore a volume.
        private bool CreateAndAddSession(IAudioSessionControl session, bool requestResyncOnInvalidated, bool isNewStream = false)
        {
            AudioDeviceSession newSession = null;
            try
            {
                if (!_parent.TryGetTarget(out IAudioDevice parent))
                {
                    throw new Exception("Device session parent is invalid but device is still notifying.");
                }

                newSession = new AudioDeviceSession(parent, session, _dispatcher, OnSessionDisconnected, App.VolumeMemory);
                if (_isReleased)
                {
                    _ = Task.Run(newSession.Release);
                    return false;
                }

                newSession.ApplyRememberedVolume(isNewStream);

                _dispatcher.BeginInvoke((Action)(() =>
                {
                    if (_isReleased || newSession.State == SessionState.Expired)
                    {
                        newSession.Release();
                    }
                    else if (ContainsSessionId(newSession.Id))
                    {
                        Trace.WriteLine($"AudioDeviceSessionCollection SkipDuplicateSession {newSession.ExeName} {newSession.Id}");
                        newSession.Release();
                    }
                    else if (newSession.State == SessionState.Moved)
                    {
                        _movedSessions.Add(newSession);
                        newSession.PropertyChanged += MovedSession_PropertyChanged;
                    }
                    else if (!AddSession(newSession))
                    {
                        newSession.Release();
                    }
                }));
                return false;
            }
            catch (Exception ex)
            {
                if (newSession != null)
                {
                    _ = Task.Run(newSession.Release);
                }

                Trace.WriteLine($"AudioDeviceSessionCollection CreateAndAddSession dev={_deviceId} {ex}");
                if (IsDeviceInvalidated(ex))
                {
                    if (requestResyncOnInvalidated)
                    {
                        ScheduleResync(reactivateManager: true);
                    }
                    return true;
                }

                return false;
            }
        }

        private static bool IsDeviceInvalidated(Exception ex) =>
            ex is COMException && ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED);

        void IAudioSessionNotification.OnSessionCreated(IAudioSessionControl NewSession)
        {
            Trace.WriteLine($"AudioDeviceSessionCollection OnSessionCreated");
            if (_isReleased)
            {
                return;
            }

            CreateAndAddSession(NewSession, requestResyncOnInvalidated: true, isNewStream: true);
        }

        private void OnSessionDisconnected(AudioSessionDisconnectReason reason)
        {
            if (_isReleased || !IsRecoverableDisconnectReason(reason))
            {
                return;
            }

            ScheduleResync(reactivateManager: false);
        }

        private static bool IsRecoverableDisconnectReason(AudioSessionDisconnectReason reason)
        {
            switch (reason)
            {
                case AudioSessionDisconnectReason.DeviceRemoval:
                case AudioSessionDisconnectReason.ServerShutdown:
                case AudioSessionDisconnectReason.FormatChanged:
                case AudioSessionDisconnectReason.ExclusiveModeOverride:
                    return true;
                default:
                    return false;
            }
        }

        private void ScheduleResync(bool reactivateManager)
        {
            int generation;
            CancellationToken token;

            lock (_syncLock)
            {
                if (_isReleased)
                {
                    return;
                }

                _pendingReactivate |= reactivateManager;

                if (_resyncActive)
                {
                    // Never dropped: the next attempt covers it, or the loop starts a new pass on exit.
                    _resyncFollowUpRequested = true;
                    return;
                }

                _resyncActive = true;
                _resyncFollowUpRequested = false;
                generation = ++_resyncGeneration;
                token = _releaseCts.Token;
            }

            Trace.WriteLine($"AudioDeviceSessionCollection ScheduleResync dev={_deviceId} gen={generation} reactivate={reactivateManager}");
            _ = Task.Run(() => RunResyncLoopAsync(generation, token));
        }

        private async Task RunResyncLoopAsync(int generation, CancellationToken token)
        {
            try
            {
                int followUpPasses = 0;
                int attempt = 0;

                while (attempt < s_resyncBackoffMs.Length)
                {
                    await Task.Delay(s_resyncBackoffMs[attempt], token).ConfigureAwait(false);

                    bool reactivate;
                    IMMDevice device;
                    IAudioSessionManager2 currentManager;

                    lock (_syncLock)
                    {
                        if (_isReleased || generation != _resyncGeneration)
                        {
                            return;
                        }

                        _resyncFollowUpRequested = false;
                        reactivate = _pendingReactivate || _sessionManager == null;
                        _pendingReactivate = false;
                        device = _device;
                        currentManager = _sessionManager;
                    }

                    var result = ResyncOnce(generation, device, currentManager, reactivate);
                    if (result == ResyncResult.Stop)
                    {
                        return;
                    }

                    if (result == ResyncResult.Success)
                    {
                        bool runFollowUp;
                        lock (_syncLock)
                        {
                            if (_isReleased || generation != _resyncGeneration)
                            {
                                return;
                            }

                            runFollowUp = _resyncFollowUpRequested && followUpPasses < MaxFollowUpPasses;
                        }

                        if (runFollowUp)
                        {
                            followUpPasses++;
                            attempt = 0;
                            continue;
                        }

                        Trace.WriteLine($"AudioDeviceSessionCollection ResyncSucceeded dev={_deviceId} gen={generation} attempt={attempt + 1}");
                        return;
                    }

                    lock (_syncLock)
                    {
                        if (_isReleased || generation != _resyncGeneration)
                        {
                            return;
                        }

                        _pendingReactivate = true;
                    }

                    attempt++;
                }

                Trace.WriteLine($"AudioDeviceSessionCollection ResyncExhausted dev={_deviceId} gen={generation} attempts={s_resyncBackoffMs.Length}");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Cancelled by Release().
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ResyncFailed dev={_deviceId} gen={generation} {ex}");
            }
            finally
            {
                bool reschedule = false;
                bool rescheduleReactivate = false;
                lock (_syncLock)
                {
                    if (generation == _resyncGeneration)
                    {
                        // A disconnect or invalidation that arrived after the last attempt started
                        // may have dropped sessions this pass never saw: run a fresh pass for it.
                        reschedule = _resyncFollowUpRequested && !_isReleased;
                        rescheduleReactivate = _pendingReactivate;
                        _resyncActive = false;
                        _pendingReactivate = false;
                        _resyncFollowUpRequested = false;
                    }
                }

                if (reschedule)
                {
                    ScheduleResync(rescheduleReactivate);
                }
            }
        }

        private ResyncResult ResyncOnce(int generation, IMMDevice device, IAudioSessionManager2 currentManager, bool reactivate)
        {
            if (!_parent.TryGetTarget(out _) || device == null)
            {
                return ResyncResult.Stop;
            }

            try
            {
                if (device.GetState() != DeviceState.ACTIVE)
                {
                    Trace.WriteLine($"AudioDeviceSessionCollection ResyncSkippedInactive dev={_deviceId} gen={generation}");
                    return ResyncResult.Stop;
                }
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ResyncDeviceStateInvalidated dev={_deviceId} gen={generation} {ex.Message}");
                return ResyncResult.Invalidated;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ResyncDeviceStateFailed dev={_deviceId} gen={generation} {ex}");
                return ResyncResult.Stop;
            }

            IAudioSessionManager2 managerToUse = currentManager;
            if (reactivate || managerToUse == null)
            {
                if (!TryReactivateSessionManager(generation, device, currentManager, out managerToUse, out bool invalidated))
                {
                    return invalidated ? ResyncResult.Invalidated : ResyncResult.Stop;
                }
            }

            try
            {
                var enumerator = managerToUse.GetSessionEnumerator();
                int count = enumerator.GetCount();
                bool anyInvalidated = false;

                for (int i = 0; i < count; i++)
                {
                    if (_isReleased || generation != Volatile.Read(ref _resyncGeneration))
                    {
                        return ResyncResult.Stop;
                    }

                    if (CreateAndAddSession(enumerator.GetSession(i), requestResyncOnInvalidated: false))
                    {
                        anyInvalidated = true;
                        break;
                    }
                }

                return anyInvalidated ? ResyncResult.Invalidated : ResyncResult.Success;
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ResyncEnumerateInvalidated dev={_deviceId} gen={generation} {ex.Message}");
                return ResyncResult.Invalidated;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ResyncEnumerateFailed dev={_deviceId} gen={generation} {ex}");
                return ResyncResult.Stop;
            }
        }

        private bool TryReactivateSessionManager(
            int generation,
            IMMDevice device,
            IAudioSessionManager2 expectedOldManager,
            out IAudioSessionManager2 activeManager,
            out bool invalidated)
        {
            activeManager = null;
            invalidated = false;

            IAudioSessionManager2 newManager;
            try
            {
                newManager = device.Activate<IAudioSessionManager2>();
                newManager.RegisterSessionNotification(this);
            }
            catch (Exception ex) when (ex.Is(HRESULT.AUDCLNT_E_DEVICE_INVALIDATED))
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ReactivateInvalidated dev={_deviceId} gen={generation} {ex.Message}");
                invalidated = true;
                return false;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection ReactivateFailed dev={_deviceId} gen={generation} {ex}");
                return false;
            }

            IAudioSessionManager2 managerToUnregister;
            bool accepted;
            lock (_syncLock)
            {
                if (_isReleased || generation != _resyncGeneration)
                {
                    managerToUnregister = newManager;
                    accepted = false;
                }
                else if (!ReferenceEquals(_sessionManager, expectedOldManager))
                {
                    managerToUnregister = newManager;
                    activeManager = _sessionManager;
                    accepted = activeManager != null;
                }
                else
                {
                    managerToUnregister = expectedOldManager;
                    _sessionManager = newManager;
                    activeManager = newManager;
                    accepted = true;
                }
            }

            if (managerToUnregister != null)
            {
                try
                {
                    managerToUnregister.UnregisterSessionNotification(this);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"AudioDeviceSessionCollection UnregisterOldManagerFailed dev={_deviceId} {ex}");
                }
            }

            return accepted;
        }

        private bool ContainsSessionId(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId))
            {
                return false;
            }

            foreach (var appGroup in _sessions.OfType<AudioDeviceSessionGroup>())
            {
                foreach (var leaf in EnumerateLeafSessions(appGroup))
                {
                    if (leaf is AudioDeviceSession &&
                        string.Equals(leaf.Id, sessionId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            foreach (var moved in _movedSessions)
            {
                if (string.Equals(moved.Id, sessionId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private bool AddSession(IAudioDeviceSession session)
        {
            if (ContainsSessionId(session.Id))
            {
                Trace.WriteLine($"AudioDeviceSessionCollection SkipDuplicateSession {session.ExeName} {session.Id}");
                return false;
            }

            if (!_parent.TryGetTarget(out var parent))
            {
                return false;
            }

            Trace.WriteLine($"AudioDeviceSessionCollection AddSession {session.ExeName} {session.Id}");

            session.PropertyChanged += Session_PropertyChanged;

            // Windows can leave the previous endpoint's session alive when the
            // system default changes. The newly-created session on the current
            // default endpoint is authoritative for apps without an explicit
            // per-app route, so reconcile the old endpoint before grouping it.
            ReconcileDefaultMoveSources(session);

            if (session.IsSystemSoundsSession)
            {
                AddSystemSoundsSession(parent, session);
                return true;
            }

            foreach (AudioDeviceSessionGroup appGroup in _sessions)
            {
                if (appGroup.AppId == session.AppId)
                {
                    foreach (AudioDeviceSessionGroup appSessionGroup in appGroup.Sessions)
                    {
                        if (appSessionGroup.GroupingParam == ((IAudioDeviceSessionInternal)session).GroupingParam)
                        {
                            // If there is a session in the same process, inherit safely.
                            // (Avoids a minesweeper ad playing at max volume when app should be muted)
                            session.IsMuted = session.IsMuted || appSessionGroup.IsMuted;
                            appSessionGroup.AddSession(session);
                            return true;
                        }
                    }

                    session.IsMuted = session.IsMuted || appGroup.IsMuted;
                    appGroup.AddSession(new AudioDeviceSessionGroup(parent, session));
                    return true;
                }
            }

            _sessions.Add(new AudioDeviceSessionGroup(parent, new AudioDeviceSessionGroup(parent, session)));
            return true;
        }

        private void AddSystemSoundsSession(IAudioDevice parent, IAudioDeviceSession session)
        {
            var groupingParam = ((IAudioDeviceSessionInternal)session).GroupingParam;

            foreach (AudioDeviceSessionGroup appGroup in _sessions)
            {
                if (!appGroup.IsSystemSoundsSession || appGroup.GroupingParam != groupingParam)
                {
                    continue;
                }

                foreach (AudioDeviceSessionGroup appSessionGroup in appGroup.Sessions)
                {
                    if (appSessionGroup.GroupingParam == groupingParam)
                    {
                        session.IsMuted = session.IsMuted || appSessionGroup.IsMuted;
                        appSessionGroup.AddSession(session);
                        return;
                    }
                }

                session.IsMuted = session.IsMuted || appGroup.IsMuted;
                appGroup.AddSession(new AudioDeviceSessionGroup(parent, session));
                return;
            }

            _sessions.Add(new AudioDeviceSessionGroup(parent, new AudioDeviceSessionGroup(parent, session)));
        }

        internal void UnHideSessionsForProcessId(int processId)
        {
            foreach (var session in _movedSessions.ToArray())  // Use snapshot since enumeration will be modified.
            {
                if (session.ProcessId == processId)
                {
                    _movedSessions.Remove(session);
                    session.PropertyChanged -= MovedSession_PropertyChanged;

                    ((IAudioDeviceSessionInternal)session).UnHide();

                    if (!AddSession(session) && session is AudioDeviceSession leaf)
                    {
                        leaf.Release();
                    }
                }
            }
        }

        internal void HideSessionsForDefaultMove(IAudioDeviceSession targetSession)
        {
            if (targetSession == null || targetSession.IsSystemSoundsSession)
            {
                return;
            }

            foreach (var appGroup in _sessions.OfType<AudioDeviceSessionGroup>().ToArray())
            {
                foreach (var sourceSession in EnumerateLeafSessions(appGroup).ToArray())
                {
                    if (IsImplicitDefaultMoveSource(sourceSession, targetSession))
                    {
                        Trace.WriteLine($"AudioDeviceSessionCollection HideDefaultMoveSource {sourceSession.ExeName} {sourceSession.Id} -> {targetSession.Parent.Id}");
                        ((IAudioDeviceSessionInternal)sourceSession).Hide();
                    }
                }
            }

            foreach (var sourceSession in _movedSessions.ToArray())
            {
                if (IsImplicitDefaultMoveSource(sourceSession, targetSession))
                {
                    Trace.WriteLine($"AudioDeviceSessionCollection HideDefaultMovedSource {sourceSession.ExeName} {sourceSession.Id} -> {targetSession.Parent.Id}");
                    ((IAudioDeviceSessionInternal)sourceSession).Hide();
                }
            }
        }

        private static void ReconcileDefaultMoveSources(IAudioDeviceSession targetSession)
        {
            if (targetSession == null ||
                targetSession.IsSystemSoundsSession ||
                targetSession.ProcessId <= 0 ||
                targetSession.Parent?.Parent is not IAudioDeviceManager manager ||
                !IsCurrentDefaultDevice(targetSession) ||
                HasPersistedRoute(targetSession))
            {
                return;
            }

            foreach (var device in manager.Devices.ToArray())
            {
                if (string.Equals(device.Id, targetSession.Parent.Id, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (device is IAudioDeviceInternal internalDevice)
                {
                    internalDevice.HideSessionsForDefaultMove(targetSession);
                }
            }
        }

        private static bool IsCurrentDefaultDevice(IAudioDeviceSession session)
        {
            if (session?.Parent?.Parent is not IAudioDeviceManager manager || session.Parent == null)
            {
                return false;
            }

            if (manager.Default != null &&
                string.Equals(manager.Default.Id, session.Parent.Id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (manager is IAudioDeviceManagerWindowsAudio windowsManager)
            {
                try
                {
                    var currentDefault = windowsManager.GetDefaultDevice(ERole.eMultimedia);
                    return currentDefault != null &&
                           string.Equals(currentDefault.Id, session.Parent.Id, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"AudioDeviceSessionCollection DefaultDeviceQueryFailed {ex.Message}");
                }
            }

            return false;
        }

        private static bool HasPersistedRoute(IAudioDeviceSession session)
        {
            if (session?.Parent?.Parent is not IAudioDeviceManagerWindowsAudio manager)
            {
                return true;
            }

            try
            {
                return !string.IsNullOrWhiteSpace(manager.GetDefaultEndPoint(session.ProcessId));
            }
            catch (Exception ex)
            {
                // Do not hide a source when Windows cannot answer whether the
                // user configured an explicit per-app endpoint.
                Trace.WriteLine($"AudioDeviceSessionCollection PersistedRouteQueryFailed {ex.Message}");
                return true;
            }
        }

        private static bool IsImplicitDefaultMoveSource(IAudioDeviceSession sourceSession, IAudioDeviceSession targetSession)
        {
            if (sourceSession == null ||
                targetSession == null ||
                sourceSession.IsSystemSoundsSession ||
                targetSession.IsSystemSoundsSession ||
                sourceSession.Parent == null ||
                targetSession.Parent == null ||
                string.Equals(sourceSession.Parent.Id, targetSession.Parent.Id, StringComparison.OrdinalIgnoreCase) ||
                sourceSession.ProcessId <= 0 ||
                sourceSession.ProcessId != targetSession.ProcessId ||
                !IsSameApplication(sourceSession, targetSession))
            {
                return false;
            }

            return !HasPersistedRoute(targetSession);
        }

        private static bool IsSameApplication(IAudioDeviceSession sourceSession, IAudioDeviceSession targetSession)
        {
            if (!string.IsNullOrWhiteSpace(sourceSession.AppId) && !string.IsNullOrWhiteSpace(targetSession.AppId))
            {
                return string.Equals(sourceSession.AppId, targetSession.AppId, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(sourceSession.ExeName, targetSession.ExeName, StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(sourceSession.ExeName, targetSession.ExeName, StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerable<IAudioDeviceSession> EnumerateLeafSessions(IAudioDeviceSession session)
        {
            if (session.Children != null && session.Children.Count > 0)
            {
                foreach (var child in session.Children.ToArray())
                {
                    foreach (var leaf in EnumerateLeafSessions(child))
                    {
                        yield return leaf;
                    }
                }

                yield break;
            }

            yield return session;
        }

        public void MoveHiddenAppsToDevice(string appId, string id)
        {
            foreach (var session in _movedSessions)
            {
                if (session.AppId == appId)
                {
                    ((IAudioDeviceSessionInternal)session).MoveToDevice(id, false);
                }
            }
        }

        private void RemoveSession(IAudioDeviceSession session, bool release = true)
        {
            Trace.WriteLine($"AudioDeviceSessionCollection RemoveSession {session.ExeName} {session.Id}");

            session.PropertyChanged -= Session_PropertyChanged;

            foreach (AudioDeviceSessionGroup appGroup in _sessions)
            {
                foreach (AudioDeviceSessionGroup appSessionGroup in appGroup.Sessions)
                {
                    if (appSessionGroup.Sessions.Contains(session))
                    {
                        appSessionGroup.RemoveSession(session);

                        // Delete the now-empty app session group.
                        if (!appSessionGroup.Sessions.Any())
                        {
                            appGroup.RemoveSession(appSessionGroup);
                            break;
                        }
                    }
                }

                // Delete the now-empty app.
                if (!appGroup.Sessions.Any())
                {
                    _sessions.Remove(appGroup);
                    break;
                }
            }

            if (release && session is AudioDeviceSession leaf)
            {
                leaf.Release();
            }
        }

        private void Session_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            var session = (IAudioDeviceSession)sender;

            if (e.PropertyName == nameof(session.State))
            {
                if (session.State == SessionState.Expired)
                {
                    RemoveSession(session, release: true);
                }
                else if (session.State == SessionState.Moved)
                {
                    RemoveSession(session, release: false);
                    if (!ContainsSessionId(session.Id))
                    {
                        _movedSessions.Add(session);
                        session.PropertyChanged += MovedSession_PropertyChanged;
                    }
                    else if (session is AudioDeviceSession leaf)
                    {
                        leaf.Release();
                    }
                }
            }
        }

        private void MovedSession_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            var session = (IAudioDeviceSession)sender;

            if (e.PropertyName == nameof(session.State) && session.State == SessionState.Active)
            {
                _movedSessions.Remove(session);
                session.PropertyChanged -= MovedSession_PropertyChanged;

                if (!AddSession(session) && session is AudioDeviceSession leaf)
                {
                    leaf.Release();
                }
            }
            else if (e.PropertyName == nameof(session.State) && session.State == SessionState.Expired)
            {
                _movedSessions.Remove(session);
                session.PropertyChanged -= MovedSession_PropertyChanged;

                if (session is AudioDeviceSession leaf)
                {
                    leaf.Release();
                }
            }
        }
    }
}
