using EarTrumpet.DataModel.Storage;
using EarTrumpet.DataModel.Storage.Internal;
using EarTrumpet.Logic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

internal static class Program
{
    private static int _passed;

    private static void Main()
    {
        Test("stable desktop identity across sessions and PID changes", () =>
        {
            Equal(Desktop(" C:/Riot/League of Legends/Game/League of Legends.exe "),
                Desktop(@"c:\riot\league of legends\game\league of legends.exe"));
            Check(Desktop(@"c:\one\game.exe") != Desktop(@"c:\two\game.exe"));
            Check(Desktop(@"c:\riot\LeagueClient.exe") != Desktop(@"c:\riot\Game\League of Legends.exe"));
        });
        Test("an app that updates into a new versioned folder keeps its volume", () =>
        {
            Equal(Desktop(@"C:\Users\me\AppData\Local\Discord\app-1.0.9180\Discord.exe"),
                Desktop(@"C:\Users\me\AppData\Local\Discord\app-1.0.9200\Discord.exe"));
            Check(Desktop(@"c:\discord\app-1.0.1\discord.exe") != Desktop(@"c:\slack\app-1.0.1\discord.exe"));
            Check(Desktop(@"c:\app-one\game.exe") != Desktop(@"c:\app-two\game.exe"));
        });
        Test("packaged identity survives package version changes", () =>
        {
            Equal(AppVolumeMemory.CreateKey(false, "package_v1", "family!app", "package_v1"),
                AppVolumeMemory.CreateKey(false, "package_v2", "FAMILY!APP", "package_v2"));
        });
        Test("missing identity does not share a global preference", () =>
        {
            Equal<string>(null, AppVolumeMemory.CreateKey(true, null, null, " "));
            var store = new MemorySettings();
            var memory = Memory(store);
            memory.Remember(null, 0.4f);
            Check(!memory.TryRecall(null, out _));
            Equal(0, store.Writes);
        });
        Test("new app has no preference; zero and full volume are valid", () =>
        {
            var memory = Memory(new MemorySettings());
            Check(!memory.TryRecall("new", out _));
            foreach (var value in new[] { 0f, 0.23f, 1f })
            {
                memory.Remember("app", value);
                Check(memory.TryRecall("app", out var recalled));
                Equal(value, recalled);
            }
        });
        Test("invalid writes and corrupt stored scalars are ignored", () =>
        {
            var store = new MemorySettings();
            var memory = Memory(store);
            memory.Remember("app", 0.23f);
            foreach (var value in new[] { -1f, 2f, float.NaN, float.PositiveInfinity })
            {
                memory.Remember("app", value);
            }
            memory.Flush();
            Equal(1, store.Writes);
            foreach (var value in new[] { "garbage", "NaN", "Infinity", "-0.1", "1.1" })
            {
                store.ReplaceValues(value);
                // A fresh store reads the backend instead of its in-memory cache.
                Check(!Memory(store).TryRecall("app", out _));
            }
        });
        Test("duplicate writes don't repeatedly flush settings", () =>
        {
            var store = new MemorySettings();
            var memory = Memory(store);
            memory.Remember("app", 0.3f);
            memory.Remember("app", 0.3f);
            memory.Flush();
            memory.Flush();
            Equal(1, store.Writes);
            Equal(64 + "AppVolumeMemory:".Length, store.LastKey.Length);
            // Moving away and back before the debounce elapses leaves nothing to persist.
            memory.Remember("app", 0.5f);
            memory.Remember("app", 0.3f);
            memory.Flush();
            Equal(1, store.Writes);
        });
        Test("a slider drag is coalesced into a single backend write", () =>
        {
            var store = new MemorySettings();
            var memory = Memory(store);
            for (var i = 1; i <= 100; i++)
            {
                memory.Remember("app", i / 100f);
            }
            Check(memory.TryRecall("app", out var live));
            Equal(1f, live);
            Equal(0, store.Writes);
            memory.Flush();
            Equal(1, store.Writes);
            Check(Memory(store).TryRecall("app", out var persisted));
            Equal(1f, persisted);
        });
        Test("debounced writes reach the backend without an explicit flush", () =>
        {
            var store = new MemorySettings();
            var memory = new AppVolumeMemory(new SettingsAppVolumeStore(store, TimeSpan.FromMilliseconds(20)));
            memory.Remember("app", 0.6f);
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (store.Writes == 0 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(10);
            }
            Equal(1, store.Writes);
            GC.KeepAlive(memory); // An unreachable System.Threading.Timer may be collected before it fires.
        });
        Test("unavailable storage cannot break volume control", () =>
        {
            var store = new MemorySettings { Fail = true };
            var memory = Memory(store);
            memory.Remember("app", 0.2f);
            memory.Flush();
            // The preference still applies for the rest of this process.
            Check(memory.TryRecall("app", out var recalled));
            Equal(0.2f, recalled);
            Check(!Memory(store).TryRecall("app", out _));
        });
        Test("portable restart recalls the last adjustment without culture/slider-scale loss", () =>
        {
            var directory = Path.Combine(Path.GetTempPath(), "BetterTrumpet-tests-" + Guid.NewGuid());
            var path = Path.Combine(directory, "settings.json");
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
                var key = Desktop(@"C:\Riot\Game\League of Legends.exe");
                var memory = Memory(new JsonFileSettingsBag(path));
                // Store the real Windows scalar (including logarithmic-scale values).
                memory.Remember(key, 0.00012345678f);
                memory.Flush();
                // A fresh backend + service represents a BetterTrumpet restart or a new match.
                var restarted = Memory(new JsonFileSettingsBag(path));
                Check(restarted.TryRecall(key, out var recalled));
                Equal(0.00012345678f, recalled);
                restarted.Remember(key, 0.42f);
                restarted.Flush();
                Check(Memory(new JsonFileSettingsBag(path)).TryRecall(key, out recalled));
                Equal(0.42f, recalled);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        });
        Test("only the first stream of a process launched while running is restored", () =>
        {
            var exits = new ProcessExits();
            var memory = Launches(exits);
            memory.Remember("game", 0.3f);
            // Running at startup, or re-enumerated after a Bluetooth reconnect: not a launch,
            // and its process stays claimed so its next stream is not one either.
            Check(!memory.TryRecallForLaunch("game", 100, isNewStream: false, out _));
            Check(!memory.TryRecallForLaunch("game", 100, isNewStream: true, out _));
            // A new match is a new process.
            Check(memory.TryRecallForLaunch("game", 200, isNewStream: true, out var volume));
            Equal(0.3f, volume);
            // Its second stream, or the same stream on another device, is not a launch.
            Check(!memory.TryRecallForLaunch("game", 200, isNewStream: true, out _));
        });
        Test("a process id counts as a launch again once that process exits", () =>
        {
            var exits = new ProcessExits();
            var memory = Launches(exits);
            memory.Remember("game", 0.3f);
            Check(memory.TryRecallForLaunch("game", 300, isNewStream: true, out _));
            exits.Exit(300);
            Check(memory.TryRecallForLaunch("game", 300, isNewStream: true, out _));
        });
        Test("streams without a key (microphone, system sounds) don't claim their process", () =>
        {
            var memory = Launches(new ProcessExits());
            memory.Remember("voice-chat", 0.6f);
            // The app opens its microphone first, then its playback stream.
            Check(!memory.TryRecallForLaunch(null, 400, isNewStream: true, out _));
            Check(memory.TryRecallForLaunch("voice-chat", 400, isNewStream: true, out var volume));
            Equal(0.6f, volume);
        });
        Test("an app with nothing remembered is left alone but still claimed", () =>
        {
            var memory = Launches(new ProcessExits());
            Check(!memory.TryRecallForLaunch("new-app", 500, isNewStream: true, out _));
            memory.Remember("new-app", 0.5f);
            Check(!memory.TryRecallForLaunch("new-app", 500, isNewStream: true, out _));
            Check(!new ProcessClaims((_, __) => { }).TryClaim(0));
        });
        Test("turned off, nothing is recorded or restored; turned back on, old values apply", () =>
        {
            var store = new MemorySettings();
            var enabled = true;
            var memory = new AppVolumeMemory(new SettingsAppVolumeStore(store, Timeout.InfiniteTimeSpan), () => enabled,
                new ProcessClaims((_, __) => { }));
            memory.Remember("game", 0.3f);
            enabled = false;
            memory.Remember("game", 0.9f);
            memory.Flush();
            Check(!memory.TryRecall("game", out _));
            Check(!memory.TryRecallForLaunch("game", 600, isNewStream: true, out _));
            enabled = true;
            Check(memory.TryRecall("game", out var volume));
            Equal(0.3f, volume);
            Equal(1, store.Writes);
        });
        Console.WriteLine(_passed + " tests passed.");
    }

    private static AppVolumeMemory Launches(ProcessExits exits) =>
        new AppVolumeMemory(new SettingsAppVolumeStore(new MemorySettings(), Timeout.InfiniteTimeSpan),
            launches: new ProcessClaims(exits.Watch));

    // Stands in for ProcessWatcherService: Exit(pid) runs the callbacks for that process.
    private sealed class ProcessExits
    {
        private readonly Dictionary<int, List<Action<int>>> _callbacks = new Dictionary<int, List<Action<int>>>();
        public void Watch(int processId, Action<int> onExit)
        {
            if (!_callbacks.TryGetValue(processId, out var list)) _callbacks[processId] = list = new List<Action<int>>();
            list.Add(onExit);
        }
        public void Exit(int processId)
        {
            if (_callbacks.Remove(processId, out var list)) foreach (var callback in list) callback(processId);
        }
    }

    private static string Desktop(string path) => AppVolumeMemory.CreateKey(true, path, null, "game");
    // Automatic flushing disabled so write counts are deterministic.
    private static AppVolumeMemory Memory(ISettingsBag settings) =>
        new AppVolumeMemory(new SettingsAppVolumeStore(settings, Timeout.InfiniteTimeSpan));
    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("Assertion failed");
    }
    private static void Equal<T>(T expected, T actual) => Check(EqualityComparer<T>.Default.Equals(expected, actual));
    private static void Test(string name, Action action)
    {
        action();
        _passed++;
        Console.WriteLine("PASS " + name);
    }

    private sealed class MemorySettings : ISettingsBag
    {
        private readonly Dictionary<string, object> _data = new Dictionary<string, object>();
        public string Namespace => "";
        public int Writes { get; private set; }
        public string LastKey { get; private set; }
        public bool Fail { get; set; }
        public event EventHandler<string> SettingChanged;
        public bool HasKey(string key) => _data.ContainsKey(key);
        public T Get<T>(string key, T defaultValue)
        {
            if (Fail) throw new IOException("Unavailable settings");
            return _data.TryGetValue(key, out var value) ? (T)value : defaultValue;
        }
        public void Set<T>(string key, T value)
        {
            if (Fail) throw new IOException("Read-only settings");
            Writes++;
            LastKey = key;
            _data[key] = value;
            SettingChanged?.Invoke(this, key);
        }
        public void ReplaceValues(string value)
        {
            foreach (var key in new List<string>(_data.Keys)) _data[key] = value;
        }
    }
}
