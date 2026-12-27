using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutoPowerMode
{
    public enum PowerProfile
    {
        UltraEco,
        Efficiency,
        Balanced,
        Performance
    }

    public sealed class PowerProfileSpec
    {
        public static readonly Guid OVERLAY_BEST_EFFICIENCY = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        public static readonly Guid OVERLAY_BALANCED = Guid.Empty;
        public static readonly Guid OVERLAY_BEST_PERFORMANCE = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        public PowerProfile Profile { get; private set; }
        public Guid OverlayGuid { get; private set; }
        public uint Aspm { get; private set; }
        public uint Epp { get; private set; }
        public uint MinCores { get; private set; }
        public uint BoostMode { get; private set; }
        public string Description { get; private set; }

        public static PowerProfileSpec ForProfile(PowerProfile profile)
        {
            switch (profile)
            {
                case PowerProfile.Performance:
                    return new PowerProfileSpec
                    {
                        Profile = PowerProfile.Performance,
                        OverlayGuid = OVERLAY_BEST_PERFORMANCE,
                        Aspm = 0,
                        Epp = 0,
                        MinCores = 100,
                        BoostMode = 2,
                        Description = "Peak Gaming (Best Perf, ASPM Off, EPP 0, Unparked 100%, Boost Aggressive)"
                    };
                case PowerProfile.Balanced:
                    return new PowerProfileSpec
                    {
                        Profile = PowerProfile.Balanced,
                        OverlayGuid = OVERLAY_BALANCED,
                        Aspm = 1,
                        Epp = 50,
                        MinCores = 50,
                        BoostMode = 3,
                        Description = "Balanced (ASPM Mod, EPP 50, MinCores 50%, Boost Efficient)"
                    };
                case PowerProfile.UltraEco:
                    return new PowerProfileSpec
                    {
                        Profile = PowerProfile.UltraEco,
                        OverlayGuid = OVERLAY_BEST_EFFICIENCY,
                        Aspm = 2,
                        Epp = 90,
                        MinCores = 5,
                        BoostMode = 0,
                        Description = "Ultra-Eco (Best Eff, ASPM Max, EPP 90, MinCores 5%, Boost Off)"
                    };
                default:
                    return new PowerProfileSpec
                    {
                        Profile = PowerProfile.Efficiency,
                        OverlayGuid = OVERLAY_BEST_EFFICIENCY,
                        Aspm = 2,
                        Epp = 80,
                        MinCores = 10,
                        BoostMode = 3,
                        Description = "Efficiency (Best Eff, ASPM Max, EPP 80, MinCores 10%, Boost Efficient)"
                    };
            }
        }
    }

    public sealed class AutoPowerConfig
    {
        public bool RefreshSwitchEnabled { get; set; }
        public uint PrimaryIdleHz { get; set; }
        public uint PrimaryGamingHz { get; set; }
        public uint SecondaryIdleHz { get; set; }
        public uint SecondaryGamingHz { get; set; }

        public List<string> GameFolders { get; private set; }
        public HashSet<string> GameExes { get; private set; }
        public HashSet<string> IgnoreExes { get; private set; }

        public AutoPowerConfig()
        {
            RefreshSwitchEnabled = true;
            PrimaryIdleHz = 144;
            PrimaryGamingHz = 280;
            SecondaryIdleHz = 120;
            SecondaryGamingHz = 360;
            GameFolders = new List<string>();
            GameExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IgnoreExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static class ConfigParser
    {
        public static AutoPowerConfig Parse(IEnumerable<string> lines)
        {
            var cfg = new AutoPowerConfig();
            if (lines == null) return cfg;

            var seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string section = "";

            foreach (string raw in lines)
            {
                if (raw == null) continue;
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";"))
                    continue;

                if (line.StartsWith("[") && line.EndsWith("]") && line.Length >= 2)
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (section.Equals("DisplayRefresh", StringComparison.OrdinalIgnoreCase))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    uint num;

                    if (key.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        if (val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1")
                            cfg.RefreshSwitchEnabled = true;
                        else if (val.Equals("false", StringComparison.OrdinalIgnoreCase) || val == "0")
                            cfg.RefreshSwitchEnabled = false;
                    }
                    else if (key.Equals("PrimaryIdleHz", StringComparison.OrdinalIgnoreCase) && uint.TryParse(val, out num) && num > 0)
                        cfg.PrimaryIdleHz = num;
                    else if (key.Equals("PrimaryGamingHz", StringComparison.OrdinalIgnoreCase) && uint.TryParse(val, out num) && num > 0)
                        cfg.PrimaryGamingHz = num;
                    else if (key.Equals("SecondaryIdleHz", StringComparison.OrdinalIgnoreCase) && uint.TryParse(val, out num) && num > 0)
                        cfg.SecondaryIdleHz = num;
                    else if (key.Equals("SecondaryGamingHz", StringComparison.OrdinalIgnoreCase) && uint.TryParse(val, out num) && num > 0)
                        cfg.SecondaryGamingHz = num;
                }
                else if (section.Equals("GameFolders", StringComparison.OrdinalIgnoreCase))
                {
                    string normalized = line.Replace('/', '\\').TrimEnd('\\');
                    if (string.IsNullOrEmpty(normalized)) continue;
                    string dir = normalized + "\\";
                    if (seenFolders.Add(dir))
                        cfg.GameFolders.Add(dir);
                }
                else if (section.Equals("GameExes", StringComparison.OrdinalIgnoreCase))
                {
                    cfg.GameExes.Add(line);
                }
                else if (section.Equals("IgnoreExes", StringComparison.OrdinalIgnoreCase))
                {
                    cfg.IgnoreExes.Add(line);
                }
            }

            return cfg;
        }
    }

    public static class GameClassifier
    {
        public static readonly string[] IgnoredSubstrings = {
            "crashhandler", "crashreport", "webhelper", "cefsubprocess",
            "riotclient", "riot client", "leagueclient", "updater", "installer", "vcredist",
            "dxsetup", "unins0", "anticheat", "beservice", "easyanticheat"
        };

        public static bool IsGameExecutable(string fullPath, AutoPowerConfig config, ICollection<string> windowsTrackedPaths)
        {
            if (string.IsNullOrWhiteSpace(fullPath) || config == null)
                return false;

            string normalizedPath = fullPath.Trim().Replace('/', '\\');
            string exeName;
            try
            {
                exeName = Path.GetFileName(normalizedPath);
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (string.IsNullOrEmpty(exeName))
                return false;

            // 1. Explicit ignore always wins
            if (config.IgnoreExes.Contains(exeName))
                return false;

            // 2. Explicit game exe beats substring filters
            if (config.GameExes.Contains(exeName))
                return true;

            // 3. Helper / launcher / anti-cheat / crash handler substring blocklist
            string lowerExe = exeName.ToLowerInvariant();
            foreach (string bad in IgnoredSubstrings)
            {
                if (lowerExe.Contains(bad))
                    return false;
            }

            // 4. Configured game folders (boundary-safe trailing backslash)
            foreach (string folder in config.GameFolders)
            {
                if (normalizedPath.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            // 5. Windows GameConfigStore / UserGpuPreferences full-path match
            if (windowsTrackedPaths != null && windowsTrackedPaths.Contains(normalizedPath))
                return true;

            return false;
        }
    }

    public static class DisplayRefreshSelector
    {
        /// <summary>
        /// Selects the exact or closest supported refresh rate (in Hz).
        /// On an exact tie, prefers the lower refresh rate for better efficiency.
        /// Returns null if desiredHz is 0, no modes exist, or currentHz is already optimal.
        /// </summary>
        public static uint? SelectTargetHz(uint currentHz, uint desiredHz, IEnumerable<uint> supportedHz)
        {
            if (desiredHz == 0 || supportedHz == null)
                return null;

            uint bestHz = 0;
            uint bestDiff = uint.MaxValue;
            bool found = false;

            foreach (uint hz in supportedHz)
            {
                if (hz == 0) continue;
                uint diff = hz > desiredHz ? hz - desiredHz : desiredHz - hz;
                if (!found || diff < bestDiff || (diff == bestDiff && hz < bestHz))
                {
                    bestDiff = diff;
                    bestHz = hz;
                    found = true;
                }
            }

            if (!found || bestHz == currentHz)
                return null;

            return bestHz;
        }
    }

    public static class TrayFormatter
    {
        public const int MaxNotifyIconTextLength = 63;

        public static string FormatTooltip(string statusText)
        {
            string tip = "AutoPowerMode - " + (statusText ?? "");
            return tip.Length > MaxNotifyIconTextLength
                ? tip.Substring(0, MaxNotifyIconTextLength)
                : tip;
        }
    }

    public static class LogRotator
    {
        public static List<string> AppendAndTrim(IEnumerable<string> existingLines, string newLine, int maxLines)
        {
            if (maxLines <= 0)
                return new List<string>();

            var lines = existingLines != null ? existingLines.ToList() : new List<string>();
            if (newLine != null)
                lines.Add(newLine);

            if (lines.Count > maxLines)
                lines = lines.Skip(lines.Count - maxLines).ToList();

            return lines;
        }
    }

    public interface IPowerBackend
    {
        bool ApplyProfile(PowerProfile profile, out string detail);
    }

    public interface IDisplayBackend
    {
        string ApplyRefreshRates(uint primaryHz, uint secondaryHz);
    }

    public sealed class PowerModeController
    {
        private readonly IPowerBackend _power;
        private readonly IDisplayBackend _display;
        private readonly Action<string> _log;

        private readonly Dictionary<uint, string> _activeGames = new Dictionary<uint, string>();
        private AutoPowerConfig _config;
        private bool _sessionActive = true;
        private bool _autoMode = true;
        private bool _autoUseUltraEco = false;
        private bool _refreshSwitchEnabled;
        private PowerProfile _currentProfile = PowerProfile.Efficiency;
        private bool _hasAppliedProfile = false;

        public bool SessionActive { get { return _sessionActive; } }
        public bool AutoMode { get { return _autoMode; } }
        public bool AutoUseUltraEco { get { return _autoUseUltraEco; } }
        public bool RefreshSwitchEnabled { get { return _refreshSwitchEnabled; } }
        public PowerProfile CurrentProfile { get { return _currentProfile; } }
        public int ActiveGameCount { get { return _activeGames.Count; } }
        public AutoPowerConfig Config { get { return _config; } }

        public PowerModeController(AutoPowerConfig config, IPowerBackend power, IDisplayBackend display, Action<string> log)
        {
            _config = config ?? new AutoPowerConfig();
            _power = power;
            _display = display;
            _log = log ?? (_ => { });
            _refreshSwitchEnabled = _config.RefreshSwitchEnabled;
        }

        public void UpdateConfig(AutoPowerConfig config)
        {
            _config = config ?? new AutoPowerConfig();
            _refreshSwitchEnabled = _config.RefreshSwitchEnabled;
        }

        public void Initialize()
        {
            EvaluateAutoState(forceApply: true, reason: "Startup");
        }

        public bool HasTrackedPid(uint pid)
        {
            return _activeGames.ContainsKey(pid);
        }

        public string GetActiveGamesSummary()
        {
            return _activeGames.Count > 0 ? string.Join(", ", _activeGames.Values.Distinct()) : null;
        }

        public bool OnGameDetected(uint pid, string exeName)
        {
            if (pid == 0 || string.IsNullOrEmpty(exeName))
                return false;
            if (_activeGames.ContainsKey(pid))
                return false;

            _activeGames[pid] = exeName;
            _log("Detected game: " + exeName + " (PID " + pid + ")");
            if (_autoMode)
            {
                EvaluateAutoState(forceApply: false, reason: "Game started: " + exeName);
            }
            return true;
        }

        public bool OnGameExited(uint pid)
        {
            string exeName;
            if (!_activeGames.TryGetValue(pid, out exeName))
                return false;

            _activeGames.Remove(pid);
            _log("Game exited: " + exeName + " (PID " + pid + ")");
            if (_autoMode)
            {
                EvaluateAutoState(forceApply: false, reason: "Game exited: " + exeName);
            }
            return true;
        }

        public void SetAutoMode(bool ultraEco)
        {
            _autoMode = true;
            _autoUseUltraEco = ultraEco;
            EvaluateAutoState(forceApply: true, reason: ultraEco ? "Switched to Auto Ultra-Eco" : "Switched to Auto Efficiency");
        }

        public void SetManualMode(PowerProfile profile)
        {
            _autoMode = false;
            ApplyProfileInternal(profile, "Manual override: " + profile, forceApply: true);
        }

        public void ToggleRefreshSwitching()
        {
            _refreshSwitchEnabled = !_refreshSwitchEnabled;
            if (!_sessionActive) return;

            if (_refreshSwitchEnabled)
            {
                ApplyRefreshForProfile(_currentProfile);
            }
            else if (_display != null)
            {
                string chg = _display.ApplyRefreshRates(_config.PrimaryGamingHz, _config.SecondaryGamingHz);
                if (!string.IsNullOrEmpty(chg))
                    _log("Display Hz restored (" + chg + ")");
            }
        }

        public void OnSessionDisconnected()
        {
            _sessionActive = false;
            _log("Session disconnected (user switched); pausing auto power changes.");
        }

        public void OnSessionConnected()
        {
            _sessionActive = true;
            _log("Session connected; re-applying active power profile.");
            if (_autoMode)
                EvaluateAutoState(forceApply: true, reason: "User session active");
            else
                ApplyProfileInternal(_currentProfile, "User session active (manual)", forceApply: true);
        }

        public void OnWakeFromSleep()
        {
            if (!_sessionActive) return;
            _log("System resumed from sleep; re-applying active power profile.");
            if (_autoMode)
                EvaluateAutoState(forceApply: true, reason: "Wake from sleep");
            else
                ApplyProfileInternal(_currentProfile, "Wake from sleep (manual)", forceApply: true);
        }

        public string GetStatusText()
        {
            if (_autoMode)
            {
                if (_currentProfile == PowerProfile.Performance)
                {
                    string games = GetActiveGamesSummary();
                    return "Auto: Gaming (" + (games ?? "Peak") + ")";
                }
                return _autoUseUltraEco ? "Auto: Ultra-Eco (No Boost)" : "Auto: Best Power Efficiency";
            }
            return "Manual: " + _currentProfile;
        }

        private void EvaluateAutoState(bool forceApply, string reason)
        {
            string activeSummary = GetActiveGamesSummary();
            PowerProfile desired = _activeGames.Count > 0
                ? PowerProfile.Performance
                : (_autoUseUltraEco ? PowerProfile.UltraEco : PowerProfile.Efficiency);

            string fullReason = activeSummary != null ? reason + " [" + activeSummary + "]" : reason;
            ApplyProfileInternal(desired, fullReason, forceApply);
        }

        private void ApplyProfileInternal(PowerProfile target, string reason, bool forceApply)
        {
            if (!_sessionActive)
                return;

            if (forceApply || !_hasAppliedProfile || target != _currentProfile)
            {
                string detail = "";
                bool ok = _power != null && _power.ApplyProfile(target, out detail);
                _currentProfile = target;
                _hasAppliedProfile = true;
                _log((ok ? "Applied " : "Partial/Error applying ") + detail + " (" + reason + ")");
                ApplyRefreshForProfile(target);
            }
        }

        private void ApplyRefreshForProfile(PowerProfile target)
        {
            if (!_refreshSwitchEnabled || _display == null)
                return;

            uint pHz = (target == PowerProfile.Performance) ? _config.PrimaryGamingHz : _config.PrimaryIdleHz;
            uint sHz = (target == PowerProfile.Performance) ? _config.SecondaryGamingHz : _config.SecondaryIdleHz;
            string chg = _display.ApplyRefreshRates(pHz, sHz);
            if (!string.IsNullOrEmpty(chg))
            {
                _log("Display Hz updated: " + chg);
            }
        }
    }
}
