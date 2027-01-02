using System;
using System.Collections.Generic;

namespace EarTrumpet.Logic
{
    /// <summary>
    /// Tells a process launch apart from a session that merely re-enters: the first claim of a
    /// process id wins, later ones fail until the process exits. A session re-appears without a
    /// new launch when it moves between devices, is unhidden, is re-enumerated after a Bluetooth
    /// reconnect (#99), or when the same process opens a second stream.
    /// Thread-safe: audio callbacks, the UI thread and the process watcher all call in.
    /// </summary>
    public sealed class ProcessClaims
    {
        private readonly object _lock = new object();
        private readonly HashSet<int> _claimed = new HashSet<int>();
        private readonly Action<int, Action<int>> _watchExit;

        /// <param name="watchExit">Calls its callback with the process id once that process exits,
        /// which forgets the claim, keeps the set bounded and makes a recycled id count again.</param>
        public ProcessClaims(Action<int, Action<int>> watchExit)
        {
            _watchExit = watchExit ?? throw new ArgumentNullException(nameof(watchExit));
        }

        /// <summary>True the first time for a given process id, false after.</summary>
        public bool TryClaim(int processId)
        {
            if (processId <= 0)
            {
                return false;
            }

            lock (_lock)
            {
                if (!_claimed.Add(processId))
                {
                    return false;
                }
            }

            _watchExit(processId, Release);
            return true;
        }

        /// <summary>Forgets a process id so its next claim succeeds again.</summary>
        public void Release(int processId)
        {
            lock (_lock)
            {
                _claimed.Remove(processId);
            }
        }
    }
}
