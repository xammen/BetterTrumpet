using System;
using System.Text.RegularExpressions;

namespace EarTrumpet.Logic
{
    /// <summary>Persistence port; values are Windows audio scalars, not slider percentages.</summary>
    public interface IAppVolumeStore
    {
        bool TryRead(string appKey, out float volume);
        void Write(string appKey, float volume);

        /// <summary>Persists any buffered writes. Called on shutdown.</summary>
        void Flush();
    }

    /// <summary>
    /// Remembers user intent, independently of processes, sessions, endpoints and UI lifetime.
    /// Only deliberate volume writes belong here, never observed OS changes or temporary effects.
    /// While disabled (the "Remember app volumes" setting) nothing is recorded or recalled.
    /// </summary>
    public sealed class AppVolumeMemory
    {
        // Discord, Slack and other Squirrel apps install every update in a new "app-1.2.3" folder.
        private static readonly Regex s_versionedFolder = new Regex(@"\\app-\d[^\\]*\\", RegexOptions.CultureInvariant);

        private readonly IAppVolumeStore _store;
        private readonly Func<bool> _isEnabled;
        private readonly ProcessClaims _launches;

        public AppVolumeMemory(IAppVolumeStore store, Func<bool> isEnabled = null, ProcessClaims launches = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _isEnabled = isEnabled;
            _launches = launches;
        }

        public bool IsEnabled => _isEnabled?.Invoke() ?? true;

        public static string CreateKey(bool isDesktopApp, string executablePath, string appUserModelId, string exeName)
        {
            // Full executable paths distinguish unrelated apps with the same filename.
            // Packaged apps use AUMID, which doesn't change when the package version changes.
            var identity = isDesktopApp ? executablePath : appUserModelId;
            var kind = isDesktopApp ? "desktop:" : "packaged:";
            if (string.IsNullOrWhiteSpace(identity))
            {
                identity = exeName;
                kind = "fallback:";
            }

            if (string.IsNullOrWhiteSpace(identity))
            {
                return null;
            }

            identity = identity.Trim().Replace('/', '\\').ToLowerInvariant();
            return kind + (isDesktopApp ? s_versionedFolder.Replace(identity, @"\app\") : identity);
        }

        public void Remember(string appKey, float volume)
        {
            if (!string.IsNullOrWhiteSpace(appKey) && IsValid(volume) && IsEnabled)
            {
                _store.Write(appKey, volume);
            }
        }

        public bool TryRecall(string appKey, out float volume)
        {
            volume = 0;
            return !string.IsNullOrWhiteSpace(appKey) && IsEnabled &&
                   _store.TryRead(appKey, out volume) && IsValid(volume);
        }

        /// <summary>
        /// Recalls the volume for a stream only when it is the first one seen from a process that
        /// started while we run. Every stream with a key claims its process, the ones that are not
        /// new included (enumerated at startup, re-enumerated after a device reconnect), so a running
        /// app keeps whatever volume it has, for example one set in the Windows mixer.
        /// </summary>
        public bool TryRecallForLaunch(string appKey, int processId, bool isNewStream, out float volume)
        {
            volume = 0;
            if (string.IsNullOrWhiteSpace(appKey))
            {
                return false;
            }

            var isFirstForProcess = _launches?.TryClaim(processId) ?? true;
            return isNewStream && isFirstForProcess && TryRecall(appKey, out volume);
        }

        public void Flush() => _store.Flush();

        private static bool IsValid(float volume) => volume >= 0 && volume <= 1; // NaN fails both comparisons.
    }
}
