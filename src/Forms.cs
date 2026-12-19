using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json.Nodes;

namespace MadnessItemHelper
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            using var mutex = new Mutex(true, "MadnessMentor.SingleInstance", out bool created);
            if (!created && args.Contains("--updated"))
            {
                // started by the updater: wait for the old version to close
                try { created = mutex.WaitOne(TimeSpan.FromSeconds(20)); } catch (AbandonedMutexException) { created = true; }
            }
            if (!created)
            {
                MessageBox.Show(Lang.T("Madness Mentor sudah berjalan.", "Madness Mentor is already running."), "Madness Mentor", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // keep the previous exe for a minute (manual rollback if the new one fails to start), then remove it
            new Thread(() => { Thread.Sleep(60000); Updater.CleanupOld(); }) { IsBackground = true }.Start();
            Native.SetAppId();
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    static class Native
    {
        public const int WM_HOTKEY = 0x0312, WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2, HTBOTTOMRIGHT = 17;
        public const int GWL_EXSTYLE = -20, WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int idx);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int idx, IntPtr val);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);

        /// <summary>Hides the window from screenshots (Windows 10 2004+), so the overlay never covers the analysed screen.</summary>
        public static bool ExcludeFromCapture(IntPtr hwnd)
        {
            try { return SetWindowDisplayAffinity(hwnd, 0x11); } catch { return false; }
        }

        public static void FocusGame()
        {
            try
            {
                var h = FindWindow(null, "Dota 2");
                if (h == IntPtr.Zero) return;
                if (IsIconic(h)) ShowWindow(h, 9);
                SetForegroundWindow(h);
            }
            catch { }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int eventId, uint flags, string item1, IntPtr item2);

        static int ColorRef(string hex, int fallback)
        {
            try
            {
                hex = (hex ?? "").Trim().TrimStart('#');
                if (hex.Length != 6) return fallback;
                int rgb = Convert.ToInt32(hex, 16);
                return ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF);   // RGB -> COLORREF (BGR)
            }
            catch { return fallback; }
        }

        /// <summary>Title bar that matches the app theme (dark/light: Windows 10 2004+; caption colour: Windows 11; ignored elsewhere).</summary>
        public static void TitleBar(IntPtr hwnd, string caption, string text, bool light)
        {
            try
            {
                int dark = light ? 0 : 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref dark, 4);
                int c = ColorRef(caption, 0x00191012), t = ColorRef(text, 0x00F2E8EC);
                DwmSetWindowAttribute(hwnd, 35, ref c, 4);
                DwmSetWindowAttribute(hwnd, 36, ref t, 4);
                DwmSetWindowAttribute(hwnd, 34, ref c, 4);
            }
            catch { }
        }

        /// <summary>Asks Explorer to drop its cached icon for the exe (pins/shortcuts made before the icon existed).</summary>
        public static void RefreshShellIcon(string exePath)
        {
            try
            {
                SHChangeNotify(0x00002000, 0x0005, exePath, IntPtr.Zero);   // SHCNE_UPDATEITEM, SHCNF_PATHW
                SHChangeNotify(0x08000000, 0x0000, null, IntPtr.Zero);      // SHCNE_ASSOCCHANGED → icon cache refresh
            }
            catch { }
        }

        // ---- taskbar identity: own AppUserModelID + relaunch icon from a fresh .ico path, so Windows can't reuse a stale cached icon
        public const string AppId = "Williams.MadnessMentor";
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant pv);
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
            [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
            [PreserveSig] int Commit();
        }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PropertyKey { public Guid fmtid; public uint pid; public PropertyKey(Guid g, uint p) { fmtid = g; pid = p; } }
        [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort vt, r1, r2, r3; public IntPtr p, p2; }
        static readonly Guid AumFmt = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

        public static void SetAppId() { try { SetCurrentProcessExplicitAppUserModelID(AppId); } catch { } }

        public static void SetWindowIdentity(IntPtr hwnd, string iconPath)
        {
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) != 0 || store == null) return;
                void Put(uint pid, string value)
                {
                    var key = new PropertyKey(AumFmt, pid);
                    var pv = new PropVariant { vt = 31, p = Marshal.StringToCoTaskMemUni(value) };   // VT_LPWSTR
                    store.SetValue(ref key, ref pv);
                    PropVariantClear(ref pv);
                }
                Put(5, AppId);                                               // System.AppUserModel.ID
                Put(2, "\"" + Application.ExecutablePath + "\"");            // RelaunchCommand
                Put(4, "Madness Mentor by Williams");                               // RelaunchDisplayNameResource
                if (iconPath != null) Put(3, iconPath + ",0");               // RelaunchIconResource
                store.Commit();
                Marshal.ReleaseComObject(store);
            }
            catch { }
        }

        public const int WM_SETICON = 0x0080;

        /// <summary>Windows 11 rounded corners + a border in the theme colour for the borderless overlay (ignored on Windows 10).</summary>
        public static void RoundCorners(IntPtr hwnd, string borderHex)
        {
            try
            {
                int round = 2;   // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref round, 4);
                int b = ColorRef(borderHex, 0x00191012);
                DwmSetWindowAttribute(hwnd, 34, ref b, 4);
            }
            catch { }
        }

        public static Color ParseColor(string hex, Color fallback)
        {
            try { hex = (hex ?? "").Trim().TrimStart('#'); if (hex.Length == 6) return Color.FromArgb(Convert.ToInt32(hex, 16) | unchecked((int)0xFF000000)); } catch { }
            return fallback;
        }
    }

    static class Web
    {
        public const string Host = "app.midway";
        public static readonly Color Bg = Color.FromArgb(18, 16, 25);

        public static void Setup(CoreWebView2 c, string uiDir)
        {
            c.SetVirtualHostNameToFolderMapping(Host, uiDir, CoreWebView2HostResourceAccessKind.DenyCors);
            Directory.CreateDirectory(IconCache.Dir);
            c.SetVirtualHostNameToFolderMapping("icons.midway", IconCache.Dir, CoreWebView2HostResourceAccessKind.Allow);
            c.Settings.AreDefaultContextMenusEnabled = false;
            c.Settings.AreDevToolsEnabled = false;
            c.Settings.IsStatusBarEnabled = false;
            c.Settings.IsZoomControlEnabled = false;
            c.NewWindowRequested += (s, e) => e.Handled = true;
            c.NavigationStarting += (s, e) =>
            {
                if (!e.Uri.StartsWith("https://" + Host + "/", StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
            };
        }

        public static string Cmd(CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("cmd", out var c))
                    return c.GetString();
            }
            catch { }
            return null;
        }

        public static int IntArg(CoreWebView2WebMessageReceivedEventArgs e, string name)
        {
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                if (doc.RootElement.TryGetProperty(name, out var v) && v.TryGetInt32(out int i)) return i;
            }
            catch { }
            return -1;
        }

        public static double DoubleArg(CoreWebView2WebMessageReceivedEventArgs e, string name)
        {
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                if (doc.RootElement.TryGetProperty(name, out var v) && v.TryGetDouble(out double d)) return d;
            }
            catch { }
            return double.NaN;
        }

        /// <summary>Copies the app icon to a versioned file so pinned shortcuts get a path Windows has never cached.</summary>
        public static string AppIconFile()
        {
            try
            {
                var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0";
                var path = Path.Combine(AppSettings.DataDir, "app-" + ver + ".ico");
                if (!File.Exists(path))
                {
                    Directory.CreateDirectory(AppSettings.DataDir);
                    using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
                    if (s == null) return null;
                    using var f = File.Create(path);
                    s.CopyTo(f);
                }
                return path;
            }
            catch { return null; }
        }

        public static Icon AppIcon(int size)
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
                return s == null ? null : new Icon(s, new Size(size, size));
            }
            catch { return null; }
        }

        public static Icon AppIcon()
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
                return s == null ? null : new Icon(s);
            }
            catch { return null; }
        }
    }

    public class MainForm : Form, ICoachHost
    {
        readonly WebView2 _web;
        readonly CoachController _coach;
        CalibForm _calib;
        KeyboardHook _hook;
        readonly System.Windows.Forms.Timer _coachTimer;
        bool _pageReady;
        readonly AppSettings _cfg;
        Icon _bigIcon;
        CoreWebView2Environment _env;
        string _uiDir;
        GsiServer _gsi;
        bool _listening;
        OverlayForm _overlay;
        string _message;
        bool? _ok;
        DateTime _lastPush = DateTime.MinValue;
        string _pending;
        readonly System.Windows.Forms.Timer _pushTimer;
        string _iconsJson;
        bool _iconsBusy;

        public MainForm()
        {
            _cfg = AppSettings.Load();
            Text = "Madness Mentor by Williams";
            _coach = new CoachController(this);
            // GSI: same port/token/file as the old Python coach, so the installed GSI file keeps working
            _cfg.Port = _coach.Cfg.Int("gsi_port", 3012);
            _cfg.Token = _coach.Cfg.Str("gsi_token");
            if (!DotaLocator.IsDota(_cfg.DotaPath) && DotaLocator.Normalize(_coach.Cfg.Str("dota_path")) is string dp) _cfg.DotaPath = dp;
            _cfg.Save();
            Icon = Web.AppIcon();
            Size = new Size(1360, 880);
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Web.Bg;
            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Web.Bg };
            Controls.Add(_web);

            BackColor = Native.ParseColor(_cfg.ThemeCaption, Web.Bg);
            _web.DefaultBackgroundColor = BackColor;
            var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "";
            if (_cfg.ShellRefreshed != ver) { Native.RefreshShellIcon(Application.ExecutablePath); _cfg.ShellRefreshed = ver; _cfg.Save(); }
            if (string.IsNullOrEmpty(_cfg.Token)) { _cfg.Token = Guid.NewGuid().ToString("N"); _cfg.Save(); }
            if (!DotaLocator.IsDota(_cfg.DotaPath)) { _cfg.DotaPath = DotaLocator.Find(); _cfg.Save(); }

            _pushTimer = new System.Windows.Forms.Timer { Interval = 300 };
            _pushTimer.Tick += (s, e) => FlushGsi();
            _pushTimer.Start();
            _coachTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _coachTimer.Tick += (s, e) => { try { _coach.Tick(); } catch { } };

            Load += async (s, e) => await InitAsync();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.TitleBar(Handle, _cfg?.ThemeCaption, _cfg?.ThemeText, _cfg != null && _cfg.ThemeLight);
            // taskbar: large icon (64 px frame), plus our own AppUserModelID / relaunch icon
            _bigIcon ??= Web.AppIcon(64);
            if (_bigIcon != null) Native.SendMessage(Handle, Native.WM_SETICON, (IntPtr)1, _bigIcon.Handle);
            Native.SetWindowIdentity(Handle, Web.AppIconFile());
        }

        async Task InitAsync()
        {
            try
            {
                _uiDir = UiExtractor.Extract();
                _env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppSettings.DataDir, "WebView2"));
                await _web.EnsureCoreWebView2Async(_env);
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(Lang.T("Aplikasi ini butuh Microsoft Edge WebView2 Runtime (sudah ada di kebanyakan Windows 10/11).\n\nHalaman download akan dibuka. Setelah terpasang, jalankan ulang Madness Mentor.", "This app needs the Microsoft Edge WebView2 Runtime (already on most Windows 10/11 PCs).\n\nThe download page will open. After installing it, start Madness Mentor again."),
                    "Madness Mentor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                try { Process.Start(new ProcessStartInfo("https://go.microsoft.com/fwlink/p/?LinkId=2124703") { UseShellExecute = true }); } catch { }
                Close();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(Lang.T("Gagal memulai tampilan: ", "Could not start the window: ") + ex.Message, "Madness Mentor", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }

            Web.Setup(_web.CoreWebView2, _uiDir);
            _web.CoreWebView2.WebMessageReceived += (s, e) =>
            {
                string json = null;
                try { json = e.WebMessageAsJson; } catch { }
                var cmd = Web.Cmd(e);
                if (cmd == "coach") HandleCoach(json, "main", m => { try { _web.CoreWebView2?.PostWebMessageAsJson(m); } catch { } });
                else OnCommand(cmd, json);
            };
            _web.CoreWebView2.NavigationCompleted += (s, e) => _pageReady = true;
            _web.CoreWebView2.Navigate("https://" + Web.Host + "/index.html#coach");
            _ = BuildIconsAsync(false);

            _gsi = new GsiServer();
            _gsi.Received += json => { _pending = json; _lastGsiJson = json; _coach.OnGsi(json); };
            _listening = _gsi.Start(_cfg.Port, _cfg.Token);
            if (!_listening)
            {
                _message = Lang.T($"Port {_cfg.Port} sedang dipakai aplikasi lain — GSI tidak bisa menerima data.", $"Port {_cfg.Port} is used by another app — GSI cannot receive data."); _ok = false;
                _coach.GsiError = $"port {_cfg.Port} dipakai aplikasi lain";
            }

            Native.RegisterHotKey(Handle, 1, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)Keys.I);
            Native.RegisterHotKey(Handle, 2, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)Keys.O);

            // coach hotkeys (F8 / F7 / F6 / Ctrl+F8) through a keyboard hook: the game still receives the key
            _hook = new KeyboardHook();
            _hook.Add(_coach.Cfg.Str("hotkey_analisis", "<f8>"), () => _coach.StartJob(null, true, false));
            _hook.Add(_coach.Cfg.Str("hotkey_tampil_sembunyi", "<f7>"), ToggleOverlay);
            _hook.Add(_coach.Cfg.Str("hotkey_klik_tembus", "<f6>"), () => { if (_env != null) { EnsureOverlay(); _overlay.ToggleClickThrough(); } });
            _hook.Add(_coach.Cfg.Str("hotkey_kalibrasi", "<ctrl>+<f8>"), () => new Thread(() => _coach.Calibrate(false)) { IsBackground = true }.Start());
            _hook.Install();

            // Also listen on the old Madness Item Helper port/token, so its installed GSI file keeps feeding data
            try
            {
                var oldSettings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MadnessItemHelper", "settings.json");
                if (File.Exists(oldSettings) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(oldSettings)) is System.Text.Json.Nodes.JsonObject os)
                {
                    int oldPort = 3011; try { oldPort = os["Port"]?.GetValue<int>() ?? 3011; } catch { }
                    var oldToken = os["Token"]?.ToString();
                    if (!string.IsNullOrEmpty(oldToken) && oldPort != _cfg.Port)
                    {
                        _gsiOld = new GsiServer();
                        _gsiOld.Received += json => { _pending = json; _lastGsiJson = json; _coach.OnGsi(json); };
                        if (!_gsiOld.Start(oldPort, oldToken)) { _gsiOld.Dispose(); _gsiOld = null; }
                    }
                }
            }
            catch { }
            _gsiDiag = new System.Windows.Forms.Timer { Interval = 10000 };
            _gsiDiag.Tick += (s2, e2) => WriteGsiDiagnostics();
            _gsiDiag.Start();
            WriteGsiDiagnostics();

            _coachTimer.Start();
            EnsureOverlay();
            if (_cfg.OverlayOpen) _overlay.Show();
            _coach.OnStart();
        }

        GsiServer _gsiOld;
        System.Windows.Forms.Timer _gsiDiag;
        string _lastGsiJson;

        /// <summary>Writes Mentor Data\cc_kerja\gsi_status.txt (and the last payload) so GSI problems can be checked.</summary>
        void WriteGsiDiagnostics()
        {
            try
            {
                string Ago(DateTime t) => t == DateTime.MinValue ? "belum pernah" : $"{(int)(DateTime.UtcNow - t).TotalSeconds} dtk lalu";
                var sb = new StringBuilder();
                sb.AppendLine("Status GSI " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("Folder Dota: " + (_cfg.DotaPath ?? "(tidak ketemu)"));
                foreach (var name in new[] { "gamestate_integration_midwaycoach.cfg", "gamestate_integration_madnessitemhelper.cfg" })
                {
                    var f = DotaLocator.IsDota(_cfg.DotaPath) ? Path.Combine(_cfg.DotaPath, "game", "dota", "cfg", "gamestate_integration", name) : null;
                    sb.AppendLine($"File {name}: " + (f != null && File.Exists(f) ? "ADA" : "tidak ada"));
                }
                foreach (var g in new[] { _gsi, _gsiOld })
                {
                    if (g == null) continue;
                    sb.AppendLine($"Port {g.Port}: POST terakhir {Ago(g.LastPost)}, diterima {Ago(g.LastAccepted)}, token salah {Ago(g.LastWrongToken)}");
                }
                if (_gsi != null && !_listening) sb.AppendLine($"Port {_cfg.Port} GAGAL dibuka (dipakai aplikasi lain).");
                Directory.CreateDirectory(CoachPaths.Work);
                File.WriteAllText(Path.Combine(CoachPaths.Work, "gsi_status.txt"), sb.ToString());
                var last = _lastGsiJson;
                if (last != null) File.WriteAllText(Path.Combine(CoachPaths.Work, "gsi_terakhir.json"), last);
            }
            catch { }
        }

        // ---------------------------------------------------------------- coach bridge
        void HandleCoach(string json, string source, Action<string> reply)
        {
            string fn = null; JsonArray args = null; JsonNode id = null;
            try
            {
                if (System.Text.Json.Nodes.JsonNode.Parse(json) is System.Text.Json.Nodes.JsonObject o)
                { fn = o["fn"]?.ToString(); args = o["args"] as JsonArray; id = o["id"]?.DeepClone(); }
            }
            catch { }
            if (fn == null) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                JsonNode result = null;
                try { result = _coach.Invoke(fn, args, source); } catch { }
                if (id == null) return;
                var msg = new System.Text.Json.Nodes.JsonObject { ["type"] = "coachReply", ["id"] = id, ["result"] = result }.ToJsonString();
                try { BeginInvoke(new Action(() => reply(msg))); } catch { }
            });
        }

        public void Broadcast(string json)
        {
            if (!IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    try { _web.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
                    _overlay?.Post(json);
                }));
            }
            catch { }
        }

        public void RunOnUi(Action a)
        {
            if (!IsHandleCreated) return;
            if (InvokeRequired) { try { Invoke(a); } catch { } } else a();
        }

        public bool OverlayExcludedFromCapture => _overlay != null && _overlay.ExcludedFromCapture;
        public bool OverlayVisible => _overlay != null && !_overlay.IsDisposed && _overlay.Visible;

        public void SetOverlayVisible(bool on)
        {
            if (_overlay == null || _overlay.IsDisposed) return;
            if (on) _overlay.Show(); else _overlay.Hide();
        }

        FormWindowState _beforeMin = FormWindowState.Normal;
        public void MinimizeMain(bool on)
        {
            if (on) { _beforeMin = WindowState == FormWindowState.Minimized ? FormWindowState.Normal : WindowState; WindowState = FormWindowState.Minimized; }
            else WindowState = _beforeMin;
        }

        public void FocusGame() => Native.FocusGame();

        public void ShowCoachTab()
        {
            if (!IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { EnsureOverlay(); if (!_overlay.Visible) _overlay.Show(); _overlay.Post("{\"type\":\"coachTab\"}"); })); } catch { }
        }

        public void OpenCalibration(Screen screen, Bitmap shot)
        {
            CloseCalibration();
            bool overlayWasVisible = OverlayVisible;
            if (overlayWasVisible) _overlay.Hide();
            _calib = new CalibForm(_env, _uiDir, screen, (json, reply) => HandleCoach(json, "calib", reply));
            _calib.FormClosed += (s, e) => { if (overlayWasVisible && _overlay != null && !_overlay.IsDisposed) _overlay.Show(); };
            _calib.Show();
            _calib.Activate();
        }

        public void CloseCalibration()
        {
            var c = _calib; _calib = null;
            if (c != null && !c.IsDisposed) { try { c.Close(); } catch { } }
        }

        void FlushGsi()
        {
            var json = Interlocked.Exchange(ref _pending, null);
            if (json == null) return;
            var msg = "{\"type\":\"gsi\",\"data\":" + json + "}";
            try { _web.CoreWebView2?.PostWebMessageAsJson(msg); } catch { }
            _overlay?.Post(msg);
        }

        void SendStatus()
        {
            var status = new
            {
                type = "status",
                data = new
                {
                    dotaPath = _cfg.DotaPath,
                    gsiInstalled = GsiInstaller.IsInstalled(_cfg.DotaPath),
                    listening = _listening,
                    port = _cfg.Port,
                    message = _message,
                    ok = _ok,
                    overlayVisible = _overlay != null && _overlay.Visible
                }
            };
            try { _web.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(status)); } catch { }
        }

        void OnCommand(string cmd, string json = null)
        {
            switch (cmd)
            {
                case "hello":
                    if (_iconsJson != null) Post(_iconsJson);
                    break;
                case "openUrl":
                    try
                    {
                        using var d = JsonDocument.Parse(json);
                        var url = d.RootElement.GetProperty("url").GetString();
                        if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps)
                            Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
                    }
                    catch { }
                    return;
                case "iconsExtra":
                    try
                    {
                        var extra = new System.Collections.Generic.Dictionary<string, string>();
                        using var d = JsonDocument.Parse(json);
                        if (d.RootElement.TryGetProperty("items", out var it) && it.ValueKind == JsonValueKind.Object)
                            foreach (var p in it.EnumerateObject()) if (p.Value.ValueKind == JsonValueKind.String) extra[p.Name] = p.Value.GetString();
                        _ = ExtraIconsAsync(extra);
                    }
                    catch { }
                    return;
                case "rebuildIcons": _ = BuildIconsAsync(true); return;
                case "installGsi":
                    if (!DotaLocator.IsDota(_cfg.DotaPath)) PickFolder();
                    if (DotaLocator.IsDota(_cfg.DotaPath))
                    {
                        try
                        {
                            GsiInstaller.Install(_cfg.DotaPath, _cfg.Port, _cfg.Token);
                            _message = Lang.T("GSI terpasang. Restart Dota 2 supaya file konfigurasi terbaca.", "GSI installed. Restart Dota 2 so it reads the config file."); _ok = true;
                        }
                        catch (Exception ex) { _message = Lang.T("Gagal menulis file GSI: ", "Could not write the GSI file: ") + ex.Message; _ok = false; }
                    }
                    else { _message = Lang.T("Folder Dota 2 belum ditemukan. Pilih folder 'dota 2 beta' secara manual.", "Dota 2 folder not found. Choose the 'dota 2 beta' folder manually."); _ok = false; }
                    break;
                case "pickDotaFolder": PickFolder(); break;
                case "removeGsi":
                    try { GsiInstaller.Remove(_cfg.DotaPath); _message = Lang.T("File GSI dihapus.", "GSI file removed."); _ok = true; }
                    catch (Exception ex) { _message = Lang.T("Gagal menghapus: ", "Could not remove: ") + ex.Message; _ok = false; }
                    break;
                case "toggleOverlay": ToggleOverlay(); break;
                case "toggleClickThrough": EnsureOverlay(); _overlay.ToggleClickThrough(); break;
                case "sync": _overlay?.Post("{\"type\":\"sync\"}"); return;
                case "theme":
                    try
                    {
                        using var d = JsonDocument.Parse(json);
                        var r = d.RootElement;
                        _cfg.ThemeCaption = r.GetProperty("caption").GetString();
                        _cfg.ThemeText = r.GetProperty("text").GetString();
                        _cfg.ThemeLight = r.TryGetProperty("light", out var l) && l.ValueKind == JsonValueKind.True;
                        _cfg.Save();
                        Native.TitleBar(Handle, _cfg.ThemeCaption, _cfg.ThemeText, _cfg.ThemeLight);
                        var bg = Native.ParseColor(_cfg.ThemeCaption, Web.Bg);
                        BackColor = bg;
                        _overlay?.SetBackground(bg);
                        _overlay?.Post("{\"type\":\"sync\"}");
                    }
                    catch { }
                    return;
                case "overlayOpacity":
                    try
                    {
                        using var d = JsonDocument.Parse(json);
                        int v = d.RootElement.GetProperty("v").GetInt32();
                        _cfg.OverlayOpacity = Math.Max(30, Math.Min(100, v));
                        _cfg.Save();
                        _overlay?.ApplyLayer();
                    }
                    catch { }
                    return;
                default: return;
            }
            SendStatus();
        }

        void Post(string json)
        {
            try { _web.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
            _overlay?.Post(json);
        }

        async Task BuildIconsAsync(bool force)
        {
            if (_iconsBusy) return;
            _iconsBusy = true;
            Post(JsonSerializer.Serialize(new { type = "icons", busy = true, msg = "Mengambil ikon dari file Dota…" }));
            try
            {
                var r = await IconCache.BuildAsync(_cfg.DotaPath, force);
                _iconsJson = JsonSerializer.Serialize(new { type = "icons", v = (r.Ok + r.FromCdn) > 0 ? r.Version : null, ok = r.Ok, cdn = r.FromCdn, missing = r.Missing, total = r.Total, msg = r.Message });
            }
            catch (Exception ex)
            {
                _iconsJson = JsonSerializer.Serialize(new { type = "icons", msg = "Gagal mengambil ikon: " + ex.Message });
            }
            _iconsBusy = false;
            Post(_iconsJson);
        }

        async Task ExtraIconsAsync(System.Collections.Generic.Dictionary<string, string> extra)
        {
            try
            {
                int n = await IconCache.BuildExtraAsync(_cfg.DotaPath, extra);
                if (n > 0)
                {
                    _iconsJson = JsonSerializer.Serialize(new { type = "icons", v = "x" + DateTime.UtcNow.Ticks, msg = $"{n} ikon item baru ditambahkan." });
                    Post(_iconsJson);
                }
            }
            catch { }
        }

        void PickFolder()
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Pilih folder instalasi Dota 2 (biasanya ...\\steamapps\\common\\dota 2 beta)",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var p = DotaLocator.Normalize(dlg.SelectedPath);
            if (p != null) { _cfg.DotaPath = p; _cfg.Save(); _message = Lang.T("Folder Dota 2: ", "Dota 2 folder: ") + p; _ok = true; _ = BuildIconsAsync(true); }
            else { _message = Lang.T("Folder itu bukan instalasi Dota 2 (tidak ada game\\dota).", "That folder is not a Dota 2 install (no game\\dota)."); _ok = false; }
        }

        void EnsureOverlay()
        {
            if (_overlay != null && !_overlay.IsDisposed) return;
            _overlay = new OverlayForm(_env, _uiDir, _cfg, cmd => { if (cmd == "toggleOverlay") ToggleOverlay(); },
                (json, reply) => HandleCoach(json, "overlay", reply));
            if (_iconsJson != null) _overlay.Post(_iconsJson);
        }

        void ToggleOverlay()
        {
            if (_env == null) return;
            EnsureOverlay();
            if (_overlay.Visible) _overlay.Hide(); else _overlay.Show();
            SendStatus();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                switch (m.WParam.ToInt32())
                {
                    case 1: ToggleOverlay(); break;
                    case 2: if (_env != null) { EnsureOverlay(); _overlay.ToggleClickThrough(); } break;
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            for (int i = 1; i <= 2; i++) Native.UnregisterHotKey(Handle, i);
            _gsi?.Dispose();
            _gsiOld?.Dispose();
            _hook?.Dispose();
            _coach.Shutdown();
            _cfg.OverlayOpen = _overlay != null && !_overlay.IsDisposed && _overlay.Visible;
            _overlay?.SaveAndClose();
            base.OnFormClosing(e);
        }
    }

    public class OverlayForm : Form
    {
        readonly WebView2 _web;
        readonly AppSettings _cfg;
        bool _ready, _clickThrough;
        readonly System.Collections.Generic.Queue<string> _queue = new System.Collections.Generic.Queue<string>();

        public bool ExcludedFromCapture { get; private set; }

        public OverlayForm(CoreWebView2Environment env, string uiDir, AppSettings cfg, Action<string> onCommand, Action<string, Action<string>> onCoach)
        {
            _cfg = cfg;
            Text = "Madness Mentor Overlay";
            Icon = Web.AppIcon();
            var themeBg = Native.ParseColor(cfg.ThemeCaption, Web.Bg);
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Size = cfg.OverlayManual && cfg.OverlayW >= 240 && cfg.OverlayH >= 120 ? new Size(cfg.OverlayW, cfg.OverlayH) : new Size(410, 470);
            MinimumSize = new Size(240, 120);
            BackColor = themeBg;
            var wa = Screen.PrimaryScreen.WorkingArea;
            var pos = new Point(cfg.OverlayX, cfg.OverlayY);
            bool onScreen = false;
            foreach (var sc in Screen.AllScreens) if (sc.WorkingArea.Contains(pos)) onScreen = true;
            Location = onScreen ? pos : new Point(wa.Right - Width - 16, wa.Top + 80);

            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = themeBg };
            Controls.Add(_web);
            Load += async (s, e) =>
            {
                await _web.EnsureCoreWebView2Async(env);
                Web.Setup(_web.CoreWebView2, uiDir);
                _web.CoreWebView2.WebMessageReceived += (s2, e2) =>
                {
                    var cmd = Web.Cmd(e2);
                    if (cmd == "coach") { string j = null; try { j = e2.WebMessageAsJson; } catch { } onCoach(j, Post); }
                    else if (cmd == "overlayHeight" && _collapsed) { }
                    else if (cmd == "overlayHeight")
                    {
                        // auto height only until the player resizes the overlay by hand
                        int h = Web.IntArg(e2, "h");
                        if (h > 0 && !_cfg.OverlayManual) Height = Math.Max(120, Math.Min(h + 2, Screen.FromControl(this).WorkingArea.Height - 40));
                    }
                    else if (cmd == "overlayCollapse")
                    {
                        bool on = false;
                        try { using var d = JsonDocument.Parse(e2.WebMessageAsJson); on = d.RootElement.GetProperty("on").GetBoolean(); } catch { }
                        SetCollapsed(on);
                    }
                    else if (cmd == "resizeOverlay")
                    {
                        Native.ReleaseCapture();
                        Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTBOTTOMRIGHT, IntPtr.Zero);
                    }
                    else if (cmd == "overlayAutoSize")
                    {
                        _cfg.OverlayManual = false; _cfg.Save();
                        Post("{\"type\":\"remeasure\"}");
                    }
                    else if (cmd == "overlayZoom")
                    {
                        double z = Web.DoubleArg(e2, "z");
                        if (!double.IsNaN(z) && z >= 0.5 && z <= 2.5) _web.ZoomFactor = z;
                    }
                    else if (cmd == "dragOverlay")
                    {
                        Native.ReleaseCapture();
                        Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
                    }
                    else onCommand(cmd);
                };
                _web.CoreWebView2.NavigationCompleted += (s3, e3) =>
                {
                    _ready = true;
                    SendSide();
                    while (_queue.Count > 0) Post(_queue.Dequeue());
                };
                _web.CoreWebView2.Navigate("https://" + Web.Host + "/overlay.html");
            };
            Move += (s, e) => { if (!_collapsed) { _cfg.OverlayX = Left; _cfg.OverlayY = Top; } };
            Size before = Size;
            ResizeBegin += (s, e) => before = Size;
            ResizeEnd += (s, e) =>
            {
                SendSide();
                if (Size != before) { _cfg.OverlayManual = true; _cfg.OverlayW = Width; _cfg.OverlayH = Height; _cfg.Save(); }
            };
        }

        bool _collapsed;
        Rectangle _expanded;
        Size _minSize;

        string Side()
        {
            var wa = Screen.FromControl(this).WorkingArea;
            return Left + Width / 2 > wa.Left + wa.Width / 2 ? "right" : "left";
        }

        void SendSide() => Post("{\"type\":\"side\",\"side\":\"" + Side() + "\"}");

        /// <summary>Shrinks the overlay to the edge tab (like the in-game side panels) or restores it.</summary>
        void SetCollapsed(bool on)
        {
            if (on == _collapsed) return;
            float scale = DeviceDpi / 96f;
            if (on)
            {
                string side = Side();
                _expanded = Bounds;
                _minSize = MinimumSize;
                MinimumSize = Size.Empty;
                int w = (int)(30 * scale), h = (int)(104 * scale);
                int x = side == "right" ? Right - w : Left;
                int y = Top + Height / 2 - h / 2;
                _collapsed = true;
                Bounds = new Rectangle(x, y, w, h);
            }
            else
            {
                _collapsed = false;
                MinimumSize = _minSize;
                Bounds = _expanded;
                Post("{\"type\":\"remeasure\"}");
            }
            Post("{\"type\":\"collapsed\",\"on\":" + (on ? "true" : "false") + "}");
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        public void Post(string json)
        {
            if (!_ready) { if (_queue.Count < 20) _queue.Enqueue(json); return; }
            try { _web.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
        }

        /// <summary>Experimental: lets mouse clicks pass through the overlay to the game.</summary>
        public void ToggleClickThrough()
        {
            _clickThrough = !_clickThrough;
            ApplyLayer();
            Post("{\"type\":\"clickThrough\",\"on\":" + (_clickThrough ? "true" : "false") + "}");
            if (!Visible) Show();
        }

        /// <summary>Window transparency (Options → overlay transparency) and click-through share the layered style.</summary>
        public void ApplyLayer()
        {
            if (!IsHandleCreated) return;
            int pct = Math.Max(30, Math.Min(100, _cfg.OverlayOpacity));
            var ex = Native.GetWindowLongPtr(Handle, Native.GWL_EXSTYLE).ToInt64();
            if (_clickThrough || pct < 100)
            {
                ex |= Native.WS_EX_LAYERED;
                if (_clickThrough) ex |= Native.WS_EX_TRANSPARENT; else ex &= ~(long)Native.WS_EX_TRANSPARENT;
                Native.SetWindowLongPtr(Handle, Native.GWL_EXSTYLE, new IntPtr(ex));
                byte alpha = (byte)(pct < 100 ? Math.Round(pct * 255 / 100.0) : 235);
                Native.SetLayeredWindowAttributes(Handle, 0, alpha, 2);
            }
            else
            {
                ex &= ~(long)(Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT);
                Native.SetWindowLongPtr(Handle, Native.GWL_EXSTYLE, new IntPtr(ex));
            }
        }

        public void SetBackground(Color c)
        {
            BackColor = c;
            if (IsHandleCreated) Native.RoundCorners(Handle, _cfg.ThemeCaption);
            try { _web.DefaultBackgroundColor = c; } catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle, _cfg.ThemeCaption);
            ExcludedFromCapture = Native.ExcludeFromCapture(Handle);
            ApplyLayer();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
        }

        public void SaveAndClose()
        {
            _cfg.Save();
            try { Dispose(); } catch { }
        }
    }
}
