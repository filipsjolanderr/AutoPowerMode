using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AutoPowerMode
{
    internal sealed class NativePowerBackend : IPowerBackend
    {
        // Base Power Scheme: Balanced (AMD recommended for Ryzen 7800X3D CPPC2 / PPM)
        public static Guid SCHEME_BALANCED = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");

        // PCIe Link State Power Management (ASPM): 0=Off, 1=Moderate, 2=Maximum power savings
        public static Guid SUB_PCIEXPRESS = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20");
        public static Guid SETTING_ASPM = new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5");

        // Processor Power Management (CPPC2 / Core Parking / Boost)
        public static Guid SUB_PROCESSOR = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        public static Guid SETTING_PERFEPP = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863");
        public static Guid SETTING_CPMINCORES = new Guid("0cc5b647-c1df-4637-891a-dec35c318583");
        public static Guid SETTING_PERFBOOSTMODE = new Guid("be337238-0d82-4146-a960-4f3749d470c7");

        [DllImport("powrprof.dll")]
        public static extern uint PowerSetActiveOverlayScheme(Guid overlaySchemeGuid);

        [DllImport("powrprof.dll")]
        public static extern uint PowerGetEffectiveOverlayScheme(out Guid effectiveOverlayGuid);

        [DllImport("powrprof.dll")]
        public static extern uint PowerWriteACValueIndex(
            IntPtr rootPowerKey,
            ref Guid schemeGuid,
            ref Guid subGroupOfPowerSettingsGuid,
            ref Guid powerSettingGuid,
            uint acValueIndex);

        [DllImport("powrprof.dll")]
        public static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

        public bool ApplyProfile(PowerProfile profile, out string detail)
        {
            PowerProfileSpec spec = PowerProfileSpec.ForProfile(profile);
            detail = spec.Description;

            Guid scheme = SCHEME_BALANCED;
            Guid subPci = SUB_PCIEXPRESS;
            Guid aspmGuid = SETTING_ASPM;
            Guid subProc = SUB_PROCESSOR;
            Guid eppGuid = SETTING_PERFEPP;
            Guid minCoresGuid = SETTING_CPMINCORES;
            Guid boostGuid = SETTING_PERFBOOSTMODE;

            uint r1 = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref subPci, ref aspmGuid, spec.Aspm);
            uint r2 = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref subProc, ref eppGuid, spec.Epp);
            uint r3 = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref subProc, ref minCoresGuid, spec.MinCores);
            uint r4 = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref subProc, ref boostGuid, spec.BoostMode);
            uint r5 = PowerSetActiveScheme(IntPtr.Zero, ref scheme);
            uint r6 = PowerSetActiveOverlayScheme(spec.OverlayGuid);

            return (r1 == 0 && r2 == 0 && r3 == 0 && r4 == 0 && r5 == 0 && r6 == 0);
        }

        public static string GetEffectiveOverlayName()
        {
            Guid cur;
            if (PowerGetEffectiveOverlayScheme(out cur) != 0)
                return "Unknown";
            if (cur == PowerProfileSpec.OVERLAY_BEST_EFFICIENCY) return "Best Power Efficiency";
            if (cur == PowerProfileSpec.OVERLAY_BEST_PERFORMANCE) return "Best Performance";
            if (cur == PowerProfileSpec.OVERLAY_BALANCED) return "Balanced";
            return cur.ToString();
        }
    }

    internal sealed class NativeDisplayBackend : IDisplayBackend
    {
        public const int ENUM_CURRENT_SETTINGS = -1;
        public const uint DM_DISPLAYFREQUENCY = 0x00400000;
        public const uint CDS_UPDATEREGISTRY = 0x00000001;
        public const uint CDS_NORESET = 0x10000000;
        public const int DISP_CHANGE_SUCCESSFUL = 0;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int dmPositionX, dmPositionY;
            public uint dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ChangeDisplaySettingsEx(string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ChangeDisplaySettingsEx(string lpszDeviceName, IntPtr lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        public string ApplyRefreshRates(uint primaryHz, uint secondaryHz)
        {
            var changes = new List<string>();
            bool anyQueued = false;

            for (uint i = 0; i < 16; i++)
            {
                var dev = new DISPLAY_DEVICE();
                dev.cb = Marshal.SizeOf(dev);
                if (!EnumDisplayDevices(null, i, ref dev, 0)) break;
                if ((dev.StateFlags & 1) == 0) continue;

                bool isPrimary = (dev.StateFlags & 4) != 0;
                uint desiredHz = isPrimary ? primaryHz : secondaryHz;
                if (desiredHz == 0) continue;

                var cur = new DEVMODE();
                cur.dmSize = (ushort)Marshal.SizeOf(cur);
                if (!EnumDisplaySettings(dev.DeviceName, ENUM_CURRENT_SETTINGS, ref cur)) continue;

                var supported = new List<uint>();
                var probe = new DEVMODE();
                probe.dmSize = (ushort)Marshal.SizeOf(probe);
                for (int m = 0; EnumDisplaySettings(dev.DeviceName, m, ref probe); m++)
                {
                    if (probe.dmPelsWidth == cur.dmPelsWidth &&
                        probe.dmPelsHeight == cur.dmPelsHeight &&
                        probe.dmBitsPerPel == cur.dmBitsPerPel)
                    {
                        supported.Add(probe.dmDisplayFrequency);
                    }
                }

                uint? targetHz = DisplayRefreshSelector.SelectTargetHz(cur.dmDisplayFrequency, desiredHz, supported);
                if (!targetHz.HasValue) continue;

                cur.dmDisplayFrequency = targetHz.Value;
                cur.dmFields = DM_DISPLAYFREQUENCY;
                int rc = ChangeDisplaySettingsEx(dev.DeviceName, ref cur, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
                if (rc == DISP_CHANGE_SUCCESSFUL)
                {
                    anyQueued = true;
                    changes.Add((isPrimary ? "Primary" : "Secondary") + "->" + targetHz.Value + "Hz");
                }
            }

            if (anyQueued)
            {
                ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
                return string.Join(", ", changes);
            }
            return null;
        }
    }

    internal static class NativeWin32
    {
        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint SYNCHRONIZE = 0x00100000;
        public const uint INFINITE = 0xFFFFFFFF;

        public delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool QueryFullProcessImageName(
            IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        public static string TryGetProcessPath(uint pid)
        {
            if (pid == 0) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                if (QueryFullProcessImageName(h, 0, sb, ref size))
                    return sb.ToString();
                return null;
            }
            finally
            {
                CloseHandle(h);
            }
        }
    }

    internal sealed class TrayAppContext : ApplicationContext
    {
        private readonly string _configPath;
        private readonly string _logPath;

        private readonly object _lock = new object();
        private readonly PowerModeController _controller;
        private readonly HashSet<string> _windowsTrackedGamePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private DateTime _lastRegistryRefresh = DateTime.MinValue;

        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _autoItem;
        private readonly ToolStripMenuItem _autoUltraEcoItem;
        private readonly ToolStripMenuItem _refreshSwitchItem;
        private readonly ToolStripMenuItem _manualUltraEcoItem;
        private readonly ToolStripMenuItem _manualEffItem;
        private readonly ToolStripMenuItem _manualBalItem;
        private readonly ToolStripMenuItem _manualPerfItem;

        private readonly SynchronizationContext _uiCtx;
        private readonly NativeWin32.WinEventDelegate _winEventDelegate;
        private IntPtr _winEventHook = IntPtr.Zero;
        private Icon _currentIcon;

        public TrayAppContext(string baseDir)
        {
            _configPath = Path.Combine(baseDir, "config.txt");
            string userLogDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoPowerMode");
            Directory.CreateDirectory(userLogDir);
            _logPath = Path.Combine(userLogDir, "AutoPowerMode.log");
            _uiCtx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            AutoPowerConfig cfg = ReadConfigFile();
            _controller = new PowerModeController(cfg, new NativePowerBackend(), new NativeDisplayBackend(), Log);
            RefreshWindowsGameLists(force: true);

            var menu = new ContextMenuStrip();
            _statusItem = new ToolStripMenuItem("Starting...") { Enabled = false };
            _autoItem = new ToolStripMenuItem("Auto Mode (Efficiency <-> Peak Gaming)", null, (s, e) => { _controller.SetAutoMode(false); ScanRunningProcesses(); UpdateTrayUI(); });
            _autoUltraEcoItem = new ToolStripMenuItem("Auto Mode (Ultra-Eco No Boost <-> Peak Gaming)", null, (s, e) => { _controller.SetAutoMode(true); ScanRunningProcesses(); UpdateTrayUI(); });
            _refreshSwitchItem = new ToolStripMenuItem("Auto Display Hz", null, (s, e) => { _controller.ToggleRefreshSwitching(); UpdateTrayUI(); });
            _manualUltraEcoItem = new ToolStripMenuItem("Manual: Ultra-Eco (No Boost)", null, (s, e) => { _controller.SetManualMode(PowerProfile.UltraEco); UpdateTrayUI(); });
            _manualEffItem = new ToolStripMenuItem("Manual: Best Power Efficiency", null, (s, e) => { _controller.SetManualMode(PowerProfile.Efficiency); UpdateTrayUI(); });
            _manualBalItem = new ToolStripMenuItem("Manual: Balanced", null, (s, e) => { _controller.SetManualMode(PowerProfile.Balanced); UpdateTrayUI(); });
            _manualPerfItem = new ToolStripMenuItem("Manual: Peak Gaming Performance", null, (s, e) => { _controller.SetManualMode(PowerProfile.Performance); UpdateTrayUI(); });

            menu.Items.Add(_statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_autoItem);
            menu.Items.Add(_autoUltraEcoItem);
            menu.Items.Add(_refreshSwitchItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_manualUltraEcoItem);
            menu.Items.Add(_manualEffItem);
            menu.Items.Add(_manualBalItem);
            menu.Items.Add(_manualPerfItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Edit config.txt", null, (s, e) => OpenFile(_configPath)));
            menu.Items.Add(new ToolStripMenuItem("Reload config", null, (s, e) => { _controller.UpdateConfig(ReadConfigFile()); RefreshWindowsGameLists(true); ScanRunningProcesses(); UpdateTrayUI(); }));
            menu.Items.Add(new ToolStripMenuItem("View log", null, (s, e) => OpenFile(_logPath)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, (s, e) => ExitThread()));

            _trayIcon = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Visible = true,
                Text = "AutoPowerMode"
            };

            _winEventDelegate = OnForegroundChanged;
            _winEventHook = NativeWin32.SetWinEventHook(
                NativeWin32.EVENT_SYSTEM_FOREGROUND,
                NativeWin32.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _winEventDelegate,
                0,
                0,
                NativeWin32.WINEVENT_OUTOFCONTEXT | NativeWin32.WINEVENT_SKIPOWNPROCESS);

            SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            ScanRunningProcesses();
            _controller.Initialize();
            UpdateTrayUI();
        }

        private AutoPowerConfig ReadConfigFile()
        {
            AutoPowerConfig cfg = File.Exists(_configPath)
                ? ConfigParser.Parse(File.ReadAllLines(_configPath))
                : new AutoPowerConfig();
            Log("Loaded config (" + cfg.GameFolders.Count + " folders, " + cfg.GameExes.Count + " exes, " + cfg.IgnoreExes.Count + " ignored).");
            return cfg;
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                _controller.OnSessionDisconnected();
                UpdateTrayUI();
            }
            else if (e.Reason == SessionSwitchReason.ConsoleConnect || e.Reason == SessionSwitchReason.RemoteConnect)
            {
                ScanRunningProcesses();
                _controller.OnSessionConnected();
                UpdateTrayUI();
            }
        }

        private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                ScanRunningProcesses();
                _controller.OnWakeFromSleep();
                UpdateTrayUI();
            }
        }

        private void OnForegroundChanged(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (hwnd == IntPtr.Zero) return;
            uint pid;
            NativeWin32.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0) return;
            CheckAndTrackProcess(pid);
        }

        private void ScanRunningProcesses()
        {
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try { CheckAndTrackProcess((uint)p.Id); }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
        }

        private void CheckAndTrackProcess(uint pid)
        {
            lock (_lock)
            {
                if (_controller.HasTrackedPid(pid)) return;
            }

            string path = NativeWin32.TryGetProcessPath(pid);
            if (string.IsNullOrEmpty(path)) return;

            bool isGame;
            lock (_lock)
            {
                isGame = GameClassifier.IsGameExecutable(path, _controller.Config, _windowsTrackedGamePaths);
            }

            if (!isGame && (DateTime.UtcNow - _lastRegistryRefresh).TotalSeconds > 30)
            {
                RefreshWindowsGameLists(force: false);
                lock (_lock)
                {
                    isGame = GameClassifier.IsGameExecutable(path, _controller.Config, _windowsTrackedGamePaths);
                }
            }

            if (!isGame) return;

            string exeName = Path.GetFileName(path);
            bool added;
            lock (_lock)
            {
                added = _controller.OnGameDetected(pid, exeName);
            }

            if (added)
            {
                UpdateTrayUI();
                WatchProcessExitAsync(pid);
            }
        }

        private void WatchProcessExitAsync(uint pid)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                IntPtr hProc = NativeWin32.OpenProcess(NativeWin32.SYNCHRONIZE, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    try { NativeWin32.WaitForSingleObject(hProc, NativeWin32.INFINITE); }
                    finally { NativeWin32.CloseHandle(hProc); }
                }
                else
                {
                    while (true)
                    {
                        Thread.Sleep(5000);
                        try
                        {
                            using (var p = Process.GetProcessById((int)pid))
                            {
                                if (p.HasExited) break;
                            }
                        }
                        catch { break; }
                    }
                }

                Thread.Sleep(4000);

                _uiCtx.Post(__ =>
                {
                    lock (_lock)
                    {
                        _controller.OnGameExited(pid);
                    }
                    UpdateTrayUI();
                }, null);
            });
        }

        private void RefreshWindowsGameLists(bool force)
        {
            if (!force && (DateTime.UtcNow - _lastRegistryRefresh).TotalSeconds < 30)
                return;
            _lastRegistryRefresh = DateTime.UtcNow;

            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
                {
                    if (key != null)
                    {
                        foreach (string subName in key.GetSubKeyNames())
                        {
                            using (var sub = key.OpenSubKey(subName))
                            {
                                string path = sub != null ? sub.GetValue("MatchedExeFullPath") as string : null;
                                if (!string.IsNullOrEmpty(path)) found.Add(path);
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (key != null)
                    {
                        foreach (string name in key.GetValueNames())
                        {
                            if (name.Equals("DirectXUserGlobalSettings", StringComparison.OrdinalIgnoreCase)) continue;
                            string val = key.GetValue(name) as string;
                            if (!string.IsNullOrEmpty(val) && val.IndexOf("GpuPreference=2", StringComparison.OrdinalIgnoreCase) >= 0)
                                found.Add(name);
                        }
                    }
                }
            }
            catch { }

            lock (_lock)
            {
                _windowsTrackedGamePaths.Clear();
                foreach (string p in found) _windowsTrackedGamePaths.Add(p);
            }
        }

        private void UpdateTrayUI()
        {
            string statusText = _controller.GetStatusText();
            Color badgeColor;
            if (_controller.AutoMode)
            {
                badgeColor = (_controller.CurrentProfile == PowerProfile.Performance)
                    ? Color.FromArgb(245, 110, 40)
                    : Color.FromArgb(46, 196, 110);
            }
            else
            {
                badgeColor = Color.FromArgb(56, 152, 236);
            }

            AutoPowerConfig cfg = _controller.Config;
            _statusItem.Text = statusText;
            _autoItem.Checked = _controller.AutoMode && !_controller.AutoUseUltraEco;
            _autoUltraEcoItem.Checked = _controller.AutoMode && _controller.AutoUseUltraEco;
            _refreshSwitchItem.Checked = _controller.RefreshSwitchEnabled;
            _refreshSwitchItem.Text = "Auto Display Hz (" + cfg.PrimaryIdleHz + "/" + cfg.SecondaryIdleHz + "Hz <-> " + cfg.PrimaryGamingHz + "/" + cfg.SecondaryGamingHz + "Hz)";
            _manualUltraEcoItem.Checked = !_controller.AutoMode && _controller.CurrentProfile == PowerProfile.UltraEco;
            _manualEffItem.Checked = !_controller.AutoMode && _controller.CurrentProfile == PowerProfile.Efficiency;
            _manualBalItem.Checked = !_controller.AutoMode && _controller.CurrentProfile == PowerProfile.Balanced;
            _manualPerfItem.Checked = !_controller.AutoMode && _controller.CurrentProfile == PowerProfile.Performance;

            _trayIcon.Text = TrayFormatter.FormatTooltip(statusText);
            SetTrayIconColor(badgeColor, _controller.CurrentProfile == PowerProfile.Performance);
        }

        private void SetTrayIconColor(Color color, bool bolt)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var brush = new SolidBrush(color))
                {
                    g.FillEllipse(brush, 2, 2, 28, 28);
                }

                if (bolt)
                {
                    Point[] pts = {
                        new Point(18, 5), new Point(9, 17), new Point(16, 17),
                        new Point(13, 27), new Point(23, 14), new Point(16, 14)
                    };
                    g.FillPolygon(Brushes.White, pts);
                }
                else
                {
                    using (var pen = new Pen(Color.White, 2.8f))
                    {
                        g.DrawArc(pen, 9, 9, 14, 14, 130, 280);
                        g.DrawLine(pen, 16, 7, 16, 15);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon newIcon = (Icon)Icon.FromHandle(hIcon).Clone();
                NativeWin32.DestroyIcon(hIcon);

                Icon oldIcon = _currentIcon;
                _currentIcon = newIcon;
                _trayIcon.Icon = newIcon;
                if (oldIcon != null) oldIcon.Dispose();
            }
        }

        private void OpenFile(string path)
        {
            try
            {
                if (!File.Exists(path)) File.WriteAllText(path, "");
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        private void Log(string message)
        {
            try
            {
                string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message;
                var existing = File.Exists(_logPath) ? File.ReadAllLines(_logPath) : null;
                var trimmed = LogRotator.AppendAndTrim(existing, line, 100);
                File.WriteAllLines(_logPath, trimmed);
            }
            catch { }
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            if (_winEventHook != IntPtr.Zero)
            {
                NativeWin32.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentIcon != null)
            {
                _currentIcon.Dispose();
                _currentIcon = null;
            }
            Log("AutoPowerMode exited.");
            base.ExitThreadCore();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string baseDir = AppContext.BaseDirectory;
            var powerBackend = new NativePowerBackend();

            if (args.Length > 0)
            {
                string cmd = args[0].Trim().ToLowerInvariant();
                string detail;
                if (cmd == "--ultra-eco") return powerBackend.ApplyProfile(PowerProfile.UltraEco, out detail) ? 0 : 1;
                if (cmd == "--efficiency") return powerBackend.ApplyProfile(PowerProfile.Efficiency, out detail) ? 0 : 1;
                if (cmd == "--balanced") return powerBackend.ApplyProfile(PowerProfile.Balanced, out detail) ? 0 : 1;
                if (cmd == "--performance") return powerBackend.ApplyProfile(PowerProfile.Performance, out detail) ? 0 : 1;
                if (cmd == "--status")
                {
                    MessageBox.Show("Current Windows Power Mode: " + NativePowerBackend.GetEffectiveOverlayName(), "AutoPowerMode");
                    return 0;
                }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\AutoPowerMode_SingleInstance", out createdNew))
            {
                if (!createdNew) return 0;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext(baseDir));
                return 0;
            }
        }
    }
}
