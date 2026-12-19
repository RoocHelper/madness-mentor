using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MadnessItemHelper
{
    /// <summary>What the coach needs from the windows (implemented by MainForm).</summary>
    public interface ICoachHost
    {
        void Broadcast(string json);               // to main window + overlay
        void RunOnUi(Action a);                    // synchronous on the UI thread
        bool OverlayExcludedFromCapture { get; }
        bool OverlayVisible { get; }
        void SetOverlayVisible(bool on);
        void MinimizeMain(bool on);
        void FocusGame();
        void OpenCalibration(Screen screen, Bitmap shot);
        void CloseCalibration();
        void ShowCoachTab();                       // switch overlay to the Coach tab
    }

    public sealed class CoachController
    {
        const string DefaultRequest = "Analisis screenshot ini sesuai format jenis layarnya.";

        public readonly CoachConfig Cfg;
        public readonly MidwayData Data;
        public readonly CoachEngine Engine;
        readonly ICoachHost _host;
        readonly object _lock = new object();

        // live GSI (set by MainForm)
        JsonObject _gsi; DateTime _gsiAt = DateTime.MinValue;

        public bool Busy { get; private set; }
        bool _calibrating;
        DateTime _busyStarted;
        string _answer = ""; bool _error;
        int? _lastSecs; string _lastDetail = "";
        string _heroManual = "", _runNotes = "", _notes = "";
        readonly List<JsonObject> _log = new();
        JsonObject _accounts = new() { ["claude"] = new JsonObject { ["info"] = "memeriksa…" }, ["gemini"] = new JsonObject { ["info"] = "memeriksa…" } };
        DateTime _acctTime = DateTime.MinValue, _quotaTime = DateTime.MinValue, _lastWarm = DateTime.MinValue;
        volatile bool _acctBusy;
        string _warmHero, _lastHeroId, _lastPushKey = "";
        DateTime _lastDeltaPush = DateTime.MinValue;
        Bitmap _calibShot;
        public string GsiError = "";

        public CoachController(ICoachHost host)
        {
            _host = host;
            CoachPaths.Ensure();
            Cfg = new CoachConfig();
            Cfg.ApplyPreset(Cfg.Str("mode_model", "seimbang"), false);
            if (string.IsNullOrEmpty(Cfg.Str("gsi_token")))
            {
                // a fresh (portable) copy: reuse the token of a GSI file that is already installed, so other copies keep working
                string token = null;
                try
                {
                    var dota = AppSettings.Load().DotaPath;
                    if (!DotaLocator.IsDota(dota)) dota = DotaLocator.Find();
                    if (DotaLocator.IsDota(dota) && File.Exists(GsiInstaller.CfgPath(dota)))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(GsiInstaller.CfgPath(dota)), "\"token\"\\s+\"([^\"]+)\"");
                        if (m.Success) token = m.Groups[1].Value;
                    }
                }
                catch { }
                Cfg.Set("gsi_token", token ?? Guid.NewGuid().ToString("N"));
            }
            Data = MidwayData.LoadEmbedded();
            Engine = new CoachEngine(Cfg, Data);
            try
            {
                if (JsonNode.Parse(CoachPaths.ReadText(CoachPaths.State, "{}")) is JsonObject st)
                {
                    _heroManual = st["hero"]?.ToString() ?? "";
                    _runNotes = st["catatan_run"]?.ToString() ?? "";
                }
            }
            catch { }
            _notes = CoachPaths.ReadText(CoachPaths.Notes);
        }

        // ---------------------------------------------------------------- GSI
        public void OnGsi(string json)
        {
            try { _gsi = JsonNode.Parse(json) as JsonObject; _gsiAt = DateTime.UtcNow; } catch { }
        }

        GsiSummary Summary() => _gsi != null && (DateTime.UtcNow - _gsiAt).TotalSeconds < 30 ? Data.Summarize(_gsi) : null;
        string HeroId(GsiSummary s) => s?.HeroId ?? Data.HeroIdFromText(_heroManual);
        string HeroLabel(GsiSummary s) { var h = HeroId(s); return h != null ? Data.HeroName(h) : _heroManual.Trim(); }

        // ---------------------------------------------------------------- state for the UI
        JsonArray GeminiModels()
        {
            var models = (_accounts["gemini"]?["models"] as JsonArray)?.OfType<JsonArray>()
                .Select(a => (slug: a[0]?.ToString(), name: a[1]?.ToString())).Where(x => x.slug != null).ToList() ?? new();
            if (models.Count == 0) models = new() { ("gemini-4-hydrogen-low", "Gemini 4 Hydrogen (Low)"), ("gemini-4-hydrogen-medium", "Gemini 4 Hydrogen (Medium)") };
            var rank = new Dictionary<string, int> { ["low"] = 0, ["medium"] = 1, ["high"] = 2, ["xhigh"] = 3 };
            int R(string slug) { var t = slug.Split('-').Last(); return rank.TryGetValue(t, out var r) ? r : 9; }
            var arr = new JsonArray();
            foreach (var m in models.OrderBy(m => m.slug.Substring(0, m.slug.LastIndexOf('-') < 0 ? m.slug.Length : m.slug.LastIndexOf('-'))).ThenBy(m => R(m.slug)))
                arr.Add(new JsonArray(m.slug, m.name));
            return arr;
        }

        string ModelLabel()
        {
            if (Engine.Provider == "gemini")
            {
                var slug = Cfg.Str("gemini_model");
                var name = GeminiModels().OfType<JsonArray>().FirstOrDefault(a => a[0]?.ToString() == slug)?[1]?.ToString() ?? slug;
                return name.Replace("Gemini 4 ", "Gemini · ");
            }
            var lbl = CoachConfig.Presets.TryGetValue(Cfg.Str("mode_model"), out var p) ? p.label : CoachConfig.Presets["seimbang"].label;
            return Lang.En ? lbl.Replace("Hemat", "Saver").Replace("Seimbang", "Balanced").Replace("Teliti", "Thorough") : lbl;
        }

        string BackendLabel()
        {
            var prov = Engine.Provider;
            var ok = Engine.Find(prov) != null ? Lang.T("siap", "ready") : Lang.T("BELUM TERPASANG (pakai menu Panduan)", "NOT INSTALLED (use the Guide menu)");
            var name = prov == "claude" ? Lang.T("Claude Code (akun Claude)", "Claude Code (Claude account)") : "Gemini lewat Antigravity (akun Google)";
            var other = prov == "claude" ? "gemini" : "claude";
            var backup = Cfg.Bool("cadangan_otomatis", true) && Engine.Find(other) != null ? " • cadangan " + CoachEngine.Names[other] : "";
            return $"{name} • {ModelLabel()} • {ok}{backup}";
        }

        public JsonObject State()
        {
            var s = Summary();
            string gsiLine = "";
            if (s != null) { var inv = s.Inventory.Where(x => x != null).ToList(); gsiLine = $"Level {s.Level} · " + (inv.Count > 0 ? string.Join(", ", inv) : "inventory kosong"); }
            var foot = Data.Ok ? Lang.T("Data mode ", "Mode data ") + (Data.Version.Length >= 10 ? Data.Version.Substring(0, 10) : Data.Version) : "";
            if (GsiError.Length > 0) foot += " · GSI: " + GsiError;
            JsonArray log; lock (_log) log = new JsonArray(_log.Select(x => (JsonNode)x.DeepClone()).ToArray());
            return new JsonObject
            {
                ["busy"] = Busy, ["busy_secs"] = Busy ? (int)(DateTime.UtcNow - _busyStarted).TotalSeconds : 0,
                ["answer"] = _answer, ["error"] = _error, ["last_secs"] = _lastSecs, ["last_detail"] = _lastDetail,
                ["gsi_ok"] = s != null, ["gsi_line"] = gsiLine,
                ["hero"] = HeroLabel(s), ["gold"] = s?.Gold, ["hero_manual"] = _heroManual, ["notes"] = _notes, ["run_notes"] = _runNotes,
                ["areas"] = Cfg.Areas().Count,
                ["model"] = Cfg.Str("mode_model", "seimbang"), ["model_label"] = ModelLabel(),
                ["provider"] = Engine.Provider, ["fallback"] = Cfg.Bool("cadangan_otomatis", true), ["gemini_enabled"] = Engine.GeminiEnabled,
                ["accounts"] = _accounts.DeepClone(), ["gemini_models"] = GeminiModels(), ["gemini_model"] = Cfg.Str("gemini_model"),
                ["lang"] = Lang.Code, ["app_version"] = CoachPaths.AppVersion, ["update_version"] = _update?.Version, ["update_notes"] = _update?.Notes, ["update_busy"] = _updateBusy, ["update_status"] = _updateStatus, ["auto_update"] = Cfg.Bool("cek_update_otomatis", true), ["game_data"] = GameDataLabel(), ["game_data_busy"] = _gameDataBusy, ["stats_data"] = StatsLabel(), ["stats_busy"] = _statsBusy, ["stats_progress"] = _statsProgress, ["font"] = Cfg.Int("ukuran_font", 13), ["backend_label"] = BackendLabel(), ["foot"] = foot, ["log"] = log,
                ["hotkeys"] = new JsonObject { ["analisis"] = Hk("hotkey_analisis"), ["overlay"] = Hk("hotkey_tampil_sembunyi"), ["klik"] = Hk("hotkey_klik_tembus"), ["kalibrasi"] = Hk("hotkey_kalibrasi") }
            };
        }

        volatile bool _gameDataBusy;

        string GameDataLabel()
        {
            var when = GameData.LastUpdated();
            return when.Length > 0 ? Lang.T("Data game offline: diperbarui ", "Offline game data: updated ") + when : Lang.T("Data game offline: bawaan aplikasi", "Offline game data: built-in");
        }

        void UpdateGameData()
        {
            if (_gameDataBusy) return;
            _gameDataBusy = true; Push();
            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    var msg = await GameData.UpdateAsync(id => Engine.HeroNameOf(id));
                    _answer = msg + "\nCoach memakai data ini mulai pertanyaan berikutnya (offline)."; _error = false;
                    Engine.DropWarm();
                }
                catch (Exception e) { _answer = Lang.T("Gagal memperbarui data game: ", "Could not update game data: ") + e.Message + Lang.T("\nData lama tetap dipakai.", "\nThe previous data stays in use."); _error = true; }
                finally { _gameDataBusy = false; Push(); PushAnswer(); }
            });
        }

        // ---------------------------------------------------------------- language & updates
        void SetLang(string code)
        {
            Lang.Code = code;
            Cfg.Set("bahasa", Lang.Code);
            Engine.DropWarm();
            Push();
        }

        bool _updateChecked; readonly DateTime _startedAt = DateTime.UtcNow;
        Updater.Info _update; volatile bool _updateBusy; volatile string _updateStatus = "";

        public void CheckUpdate(bool manual)
        {
            if (_updateBusy) return;
            if (!manual)
            {
                if (!Cfg.Bool("cek_update_otomatis", true)) return;
                if (DateTime.TryParse(Cfg.Str("cek_update_terakhir"), out var last) && (DateTime.Now - last).TotalHours < 6) return;
            }
            _updateBusy = true; _updateStatus = Lang.T("Mengecek update…", "Checking for updates…"); Push();
            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    _update = await Updater.CheckAsync();
                    Cfg.Set("cek_update_terakhir", DateTime.Now.ToString("s"));
                    _updateStatus = _update != null
                        ? Lang.T($"Versi {_update.Version} tersedia.", $"Version {_update.Version} is available.")
                        : Lang.T($"Sudah versi terbaru ({CoachPaths.AppVersion}).", $"You have the latest version ({CoachPaths.AppVersion}).");
                }
                catch (Exception e) { _updateStatus = manual ? Lang.T("Gagal cek update: ", "Update check failed: ") + e.Message : ""; }
                finally { _updateBusy = false; Push(); }
            });
        }

        void ApplyUpdate()
        {
            if (_updateBusy || _update == null) return;
            _updateBusy = true; Push();
            var info = _update;
            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    var exe = await Updater.DownloadAndSwapAsync(info, p => { _updateStatus = Lang.T($"Mengunduh versi {info.Version}… {p}%", $"Downloading version {info.Version}… {p}%"); Push(); });
                    _updateStatus = Lang.T("Memulai ulang…", "Restarting…"); Push();
                    Updater.StartNew(exe);
                    _host.RunOnUi(() => System.Windows.Forms.Application.Exit());
                }
                catch (Exception e)
                {
                    _updateStatus = Lang.T("Update gagal: ", "Update failed: ") + e.Message + Lang.T(" (versi lama tetap dipakai)", " (the current version stays)");
                    _updateBusy = false; Push();
                }
            });
        }

        volatile bool _statsBusy; volatile string _statsProgress = "";

        string StatsLabel()
        {
            var when = StatsData.LastUpdated();
            return when.Length > 0 ? Lang.T("Statistik midwaystats: diperbarui ", "midwaystats statistics: updated ") + when : Lang.T("Statistik midwaystats: belum diunduh", "midwaystats statistics: not downloaded yet");
        }

        void UpdateStats()
        {
            if (_statsBusy) return;
            _statsBusy = true; _statsProgress = "Mulai…"; Push();
            var level = Cfg.Int("statistik_level", 5);
            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    var msg = await StatsData.UpdateAsync(Engine.HeroList(), level, p => { _statsProgress = p; Push(); });
                    _answer = msg + "\nCoach memakai statistik ini mulai pertanyaan berikutnya (offline)."; _error = false;
                    Engine.DropWarm();
                }
                catch (Exception e) { _answer = Lang.T("Gagal memperbarui statistik: ", "Could not update statistics: ") + e.Message + Lang.T("\nData lama tetap dipakai.", "\nThe previous data stays in use."); _error = true; }
                finally { _statsBusy = false; _statsProgress = ""; Push(); PushAnswer(); }
            });
        }

        string Hk(string k) => Cfg.Str(k).Replace("<", "").Replace(">", "").ToUpperInvariant();

        public void Push() => _host.Broadcast(new JsonObject { ["type"] = "coachState", ["data"] = State() }.ToJsonString());
        void PushAnswer() => _host.Broadcast(new JsonObject { ["type"] = "coachAnswer", ["text"] = _answer, ["error"] = _error, ["busy"] = Busy }.ToJsonString());

        // ---------------------------------------------------------------- once a second (UI timer)
        public void Tick()
        {
            var s = Summary();
            var hid = s?.HeroId;
            if (hid != null && _lastHeroId != null && hid != _lastHeroId)
            {
                Engine.Reset();
                _runNotes = "";
                SaveState();
                AddLog(Lang.T("Run baru", "New run"), Lang.T($"Hero berganti ke {Data.HeroName(hid)}. Riwayat run dihapus.", $"Hero changed to {Data.HeroName(hid)}. Run history cleared."), null);
            }
            if (hid != null) _lastHeroId = hid;
            var whid = HeroId(s);
            if (!Busy && !_calibrating && ((DateTime.UtcNow - _lastWarm).TotalSeconds > 60 || whid != _warmHero))
            {
                _warmHero = whid; _lastWarm = DateTime.UtcNow;
                WarmUp(whid);
            }
            if (!Busy) RefreshAccounts(false, null);
            if (!_updateChecked && (DateTime.UtcNow - _startedAt).TotalSeconds > 15) { _updateChecked = true; CheckUpdate(false); }
            var key = JsonSerializer.Serialize(new object[] { s != null, s?.Gold, hid, s == null ? "" : string.Join("|", s.Inventory) });
            if (key != _lastPushKey && !Busy) { _lastPushKey = key; Push(); }
            else if (Busy && (DateTime.UtcNow - _busyStarted).TotalSeconds % 5 < 1) Push();
        }

        void WarmUp(string heroId) => Task.Run(() => { try { Engine.Prewarm(heroId); } catch { } });

        // ---------------------------------------------------------------- notes, log, history
        void SaveState()
        {
            try
            {
                File.WriteAllText(CoachPaths.Notes, _notes.Trim() + "\n", new UTF8Encoding(false));
                File.WriteAllText(CoachPaths.State, new JsonObject { ["hero"] = _heroManual, ["catatan_run"] = _runNotes }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            }
            catch { }
        }

        void AddLog(string q, string a, int? secs, bool err = false, string detail = "")
        {
            lock (_log)
            {
                _log.Add(new JsonObject { ["time"] = DateTime.Now.ToString("HH:mm:ss"), ["q"] = q, ["a"] = a, ["secs"] = secs, ["err"] = err, ["detail"] = detail });
                while (_log.Count > 40) _log.RemoveAt(0);
            }
        }

        void SaveHistory(string request, string answer, byte[] raw)
        {
            if (!Cfg.Bool("simpan_riwayat", true)) return;
            try
            {
                var now = DateTime.Now;
                var dir = Path.Combine(CoachPaths.History, now.ToString("yyyy-MM-dd"));
                Directory.CreateDirectory(dir);
                var stamp = now.ToString("HHmmss");
                if (raw != null) File.WriteAllBytes(Path.Combine(dir, stamp + ".jpg"), raw);
                File.WriteAllText(Path.Combine(dir, stamp + ".txt"), $"Permintaan: {request}\n\n{answer}\n", new UTF8Encoding(false));
            }
            catch { }
        }

        // ---------------------------------------------------------------- screenshot
        Screen TargetScreen()
        {
            int idx = Cfg.Int("monitor", 1);
            var all = Screen.AllScreens;
            return idx >= 1 && idx <= all.Length ? (idx == 1 ? Screen.PrimaryScreen : all[idx - 1]) : Screen.PrimaryScreen;
        }

        (Bitmap img, Screen screen) Capture(bool fromMain)
        {
            bool hideOverlay = !_host.OverlayExcludedFromCapture && _host.OverlayVisible;
            var screen = TargetScreen();
            try
            {
                if (fromMain) _host.RunOnUi(() => _host.MinimizeMain(true));
                if (hideOverlay) _host.RunOnUi(() => _host.SetOverlayVisible(false));
                if (fromMain || hideOverlay) Thread.Sleep(fromMain ? 450 : 150);
                var b = screen.Bounds;
                var bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.Left, b.Top, 0, 0, b.Size, CopyPixelOperation.SourceCopy);
                return (bmp, screen);
            }
            finally
            {
                if (hideOverlay) _host.RunOnUi(() => _host.SetOverlayVisible(true));
                if (fromMain) _host.RunOnUi(() => _host.MinimizeMain(false));
            }
        }

        static Bitmap CropRegions(Bitmap img, List<double[]> regions, out int pieces)
        {
            pieces = 0;
            if (regions.Count == 0) return img;
            int W = img.Width, H = img.Height;
            var rects = new List<Rectangle>();
            foreach (var r in regions)
            {
                int x0 = Math.Max(0, (int)(r[0] * W)), y0 = Math.Max(0, (int)(r[1] * H));
                int x1 = Math.Min(W, (int)((r[0] + r[2]) * W)), y1 = Math.Min(H, (int)((r[1] + r[3]) * H));
                if (x1 - x0 >= 10 && y1 - y0 >= 10) rects.Add(Rectangle.FromLTRB(x0, y0, x1, y1));
            }
            if (rects.Count == 0) return img;
            pieces = rects.Count;
            const int gap = 8;
            var outBmp = new Bitmap(rects.Max(r => r.Width), rects.Sum(r => r.Height) + gap * (rects.Count - 1), PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(outBmp))
            {
                g.Clear(Color.FromArgb(45, 45, 45));
                int y = 0;
                foreach (var r in rects) { g.DrawImage(img, new Rectangle(0, y, r.Width, r.Height), r, GraphicsUnit.Pixel); y += r.Height + gap; }
            }
            return outBmp;
        }

        static byte[] Jpeg(Bitmap img, int maxEdge, int quality, double maxPixels = 1_150_000)
        {
            int w = img.Width, h = img.Height;
            double scale = Math.Min(1.0, Math.Min(Math.Min(maxEdge <= 0 ? 1568 : maxEdge, 1568) / (double)Math.Max(w, h), Math.Sqrt(maxPixels / ((double)w * h))));
            Bitmap src = img; bool own = false;
            if (scale < 0.999)
            {
                src = new Bitmap(Math.Max(1, (int)Math.Round(w * scale)), Math.Max(1, (int)Math.Round(h * scale)), PixelFormat.Format24bppRgb);
                own = true;
                using var g = Graphics.FromImage(src);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, 0, 0, src.Width, src.Height);
            }
            try
            {
                var enc = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
                using var ps = new EncoderParameters(1);
                ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Max(40, Math.Min(100, quality)));
                using var ms = new MemoryStream();
                src.Save(ms, enc, ps);
                return ms.ToArray();
            }
            finally { if (own) src.Dispose(); }
        }

        // ---------------------------------------------------------------- analysis
        public bool StartJob(string request, bool withImage, bool fromMain)
        {
            lock (_lock)
            {
                if (Busy || _calibrating) return false;
                Busy = true; _busyStarted = DateTime.UtcNow; _answer = ""; _error = false;
            }
            _host.ShowCoachTab();
            new Thread(() => Job(request, withImage, fromMain)) { IsBackground = true }.Start();
            return true;
        }

        void OnDelta(string d)
        {
            if (d == null) { _answer = ""; PushAnswer(); return; }
            _answer += d;
            if ((DateTime.UtcNow - _lastDeltaPush).TotalMilliseconds > 120) { _lastDeltaPush = DateTime.UtcNow; PushAnswer(); }
        }

        void Job(string request, bool withImage, bool fromMain)
        {
            Push();
            request = string.IsNullOrWhiteSpace(request) ? DefaultRequest : request;
            byte[] raw = null;
            try
            {
                string b64 = null; int pieces = 0;
                if (withImage)
                {
                    var (img, _) = Capture(fromMain);
                    using (img)
                    {
                        var cropped = CropRegions(img, Cfg.Areas(), out pieces);
                        try { raw = Jpeg(cropped, Cfg.Int("sisi_terpanjang_maks", 1568), Cfg.Int("kualitas_jpeg", 88)); }
                        finally { if (!ReferenceEquals(cropped, img)) cropped.Dispose(); }
                    }
                    b64 = Convert.ToBase64String(raw);
                }
                var s = Summary();
                var text = CoachEngine.ContextText(HeroLabel(s), _notes, _runNotes, request, pieces, s?.PromptText());
                _answer = Engine.Ask(b64, text, request, OnDelta, HeroId(s));
                _error = false;
            }
            catch (BackendException e) { _answer = e.Message; _error = true; }
            catch (Exception e) { _answer = Lang.T("Gagal: ", "Failed: ") + e.Message; _error = true; }
            int secs = (int)(DateTime.UtcNow - _busyStarted).TotalSeconds;
            _lastSecs = _error ? null : secs;
            _lastDetail = CoachEngine.TimingText(Engine.LastTiming);
            AddLog(request, _answer, secs, _error, _lastDetail);
            if (!_error) SaveHistory(request, _answer, raw);
            Busy = false;
            Push();
            PushAnswer();
            _lastWarm = DateTime.UtcNow;
            WarmUp(HeroId(Summary()));
            if (Engine.LastProvider == "gemini") RefreshAccounts(false, "gemini");
        }

        public void Cancel() { if (Busy) Engine.Cancel(); }

        // ---------------------------------------------------------------- calibration
        public void Calibrate(bool fromMain)
        {
            lock (_lock) { if (Busy || _calibrating) return; _calibrating = true; }
            try
            {
                var (img, screen) = Capture(fromMain);
                _calibShot?.Dispose();
                _calibShot = img;
                _host.RunOnUi(() => _host.OpenCalibration(screen, img));
            }
            catch (Exception e)
            {
                _calibrating = false;
                _answer = Lang.T("Gagal mengambil screenshot: ", "Could not take a screenshot: ") + e.Message; _error = true;
                Push(); PushAnswer();
            }
        }

        public string CalibImage()
        {
            var img = _calibShot;
            if (img == null) return null;
            var bytes = Jpeg(img, 2560, 85, double.MaxValue);
            return "data:image/jpeg;base64," + Convert.ToBase64String(bytes);
        }

        public void CalibSave(JsonArray areas)
        {
            var list = new JsonArray();
            if (areas != null)
                foreach (var a in areas.OfType<JsonArray>())
                    if (a.Count == 4) list.Add(new JsonArray(a.Select(x => (JsonNode)JsonValue.Create(Math.Round(x.GetValue<double>(), 4))).ToArray()));
            if (list.Count > 0)
            {
                Cfg.Set("area_potong", list);
                try
                {
                    if (_calibShot != null)
                    {
                        using var c = CropRegions(_calibShot, Cfg.Areas(), out _);
                        File.WriteAllBytes(CoachPaths.Preview, Jpeg(c, 4000, 85, double.MaxValue));
                    }
                }
                catch { }
                _answer = Lang.T($"Kalibrasi selesai.\n• {list.Count} area screenshot disimpan (contoh: Mentor Data\\contoh_potongan.jpg).", $"Calibration done.\n• {list.Count} screenshot area(s) saved (preview: Mentor Data\\contoh_potongan.jpg).");
            }
            else _answer = Lang.T("Tidak ada kotak baru. Pengaturan lama tetap dipakai.", "No new box. The previous areas stay in use.");
            _error = false;
            CalibClose();
            Push(); PushAnswer();
        }

        public void CalibClose()
        {
            _calibrating = false;
            _host.RunOnUi(() => _host.CloseCalibration());
        }

        // ---------------------------------------------------------------- accounts & models
        public void RefreshAccounts(bool force, string only)
        {
            if (_acctBusy) return;
            var now = DateTime.UtcNow;
            if (only != null && !force)
            {
                if ((now - _quotaTime).TotalSeconds < 300) return;
                _quotaTime = now;
            }
            else if (!force && (now - _acctTime).TotalSeconds < 1800) return;
            _acctBusy = true;
            Task.Run(() =>
            {
                try
                {
                    foreach (var prov in only != null ? new[] { only } : Engine.GeminiEnabled ? new[] { "claude", "gemini" } : new[] { "claude" })
                    {
                        var old = _accounts[prov] as JsonObject;
                        var nw = Engine.AccountStatus(prov, only == null);
                        if (only != null && old?["models"] != null && nw["models"] == null) nw["models"] = old["models"].DeepClone();
                        var copy = (JsonObject)_accounts.DeepClone();
                        copy[prov] = nw;
                        _accounts = copy;
                        Push();
                    }
                    var models = GeminiModels().OfType<JsonArray>().Select(a => a[0]?.ToString()).ToList();
                    if (models.Count > 0 && !models.Contains(Cfg.Str("gemini_model")))
                        Cfg.Set("gemini_model", models.FirstOrDefault(m => m.EndsWith("-low")) ?? models[0]);
                }
                finally
                {
                    if (only == null) _acctTime = DateTime.UtcNow;
                    _acctBusy = false;
                    Push();
                }
            });
        }

        string Login(string prov)
        {
            prov = prov == "gemini" ? "gemini" : "claude";
            var exe = Engine.Find(prov);
            if (exe == null) return prov == "claude" ? Lang.T("Claude Code belum terpasang di komputer ini.", "Claude Code is not installed on this computer.") : "Antigravity CLI (agy) belum terpasang di komputer ini.";
            try
            {
                // Claude Code has its own login command; agy asks for a Google sign-in when opened without an account.
                HiddenProcess.OpenVisible(exe, prov == "claude" ? new[] { "auth", "login" } : Array.Empty<string>(), CoachPaths.Root);
            }
            catch (Exception e) { return Lang.T("Gagal membuka login: ", "Could not open the login: ") + e.Message; }
            foreach (var delay in new[] { 20, 45, 90, 180 })
                Task.Delay(delay * 1000).ContinueWith(_ => RefreshAccounts(true, null));
            return prov == "gemini"
                ? "Jendela Antigravity dibuka. Kalau diminta, login dengan akun Google di browser, lalu tutup jendela itu. Status diperbarui otomatis."
                : Lang.T("Jendela login dibuka. Ikuti langkahnya di browser, status akan diperbarui otomatis.", "The login window is open. Follow the steps in the browser; the status updates by itself.");
        }

        string Logout(string prov)
        {
            prov = prov == "gemini" ? "gemini" : "claude";
            var exe = Engine.Find(prov);
            if (exe == null) return "Belum terpasang.";
            if (Busy) return Lang.T("Tunggu analisis selesai dulu.", "Wait for the analysis to finish first.");
            Engine.DropWarm();   // the prepared process still uses the old account
            string detail = "";
            try
            {
                var r = HiddenProcess.Run(exe, prov == "claude" ? new[] { "auth", "logout" } : new[] { "-p", "/logout", "--output-format", "text" }, CoachPaths.Root, 40000);
                detail = (r.stderr + r.stdout).Trim();
            }
            catch (Exception e) { return Lang.T("Gagal logout: ", "Logout failed: ") + e.Message; }
            var st = Engine.AccountStatus(prov, false);
            if (prov == "gemini" && _accounts["gemini"]?["models"] != null) st["models"] = _accounts["gemini"]["models"].DeepClone();
            var copy = (JsonObject)_accounts.DeepClone(); copy[prov] = st; _accounts = copy;
            Push();
            var name = CoachEngine.Names[prov];
            bool still = false; try { still = st["login"]?.GetValue<bool>() ?? false; } catch { }
            if (still)
                return prov == "gemini"
                    ? "Gemini masih login. Klik Ganti akun Gemini untuk membuka Antigravity, ketik /logout di sana, lalu tutup jendelanya."
                    : Lang.T("Claude masih login: ", "Claude is still logged in: ") + (detail.Length > 160 ? detail.Substring(0, 160) : detail);
            return Lang.T($"{name} sudah logout. Klik Login {name} untuk masuk dengan akun lain.", $"{name} is logged out. Click Login {name} to sign in with another account.");
        }

        void SetProvider(string p)
        {
            Cfg.Set("penyedia", p == "gemini" ? "gemini" : "claude");
            Engine.DropWarm();
            _lastWarm = DateTime.UtcNow; WarmUp(HeroId(Summary()));
            Push();
        }

        void SetModel(string name)
        {
            Cfg.ApplyPreset(name, true);
            _lastWarm = DateTime.UtcNow; WarmUp(HeroId(Summary()));
            Push();
        }

        void SetGeminiModel(string slug)
        {
            if (!GeminiModels().OfType<JsonArray>().Any(a => a[0]?.ToString() == slug)) return;
            Cfg.Set("gemini_model", slug);
            _lastWarm = DateTime.UtcNow; WarmUp(HeroId(Summary()));
            Push();
        }

        void CycleModel()
        {
            if (Engine.Provider == "gemini")
            {
                var all = GeminiModels().OfType<JsonArray>().Select(a => a[0].ToString()).ToList();
                var slugs = all.Where(m => m.EndsWith("-low") || m.EndsWith("-medium")).ToList();
                if (slugs.Count == 0) slugs = all;
                var cur = Cfg.Str("gemini_model");
                SetGeminiModel(slugs.Contains(cur) ? slugs[(slugs.IndexOf(cur) + 1) % slugs.Count] : slugs[0]);
            }
            else
            {
                var order = new[] { "hemat", "seimbang", "teliti" };
                var i = Array.IndexOf(order, Cfg.Str("mode_model"));
                SetModel(i < 0 ? "seimbang" : order[(i + 1) % 3]);
            }
        }

        public string StartupMessage(out bool error)
        {
            error = false;
            if (Engine.Find(Engine.Provider) == null)
            {
                error = true;
                return Engine.Provider == "gemini"
                    ? "Antigravity CLI (agy) untuk Gemini belum terpasang. Pilih Claude di menu Coach AI, atau pasang agy."
                    : Lang.T("Claude Code belum terpasang. Pasang Claude Code lalu login sekali (menu Coach AI → Login Claude). Tanpa Claude, pakai menu Panduan (offline).", "Claude Code is not installed. Install Claude Code and log in once (Coach AI → Login Claude). Without Claude, use the Guide menu (offline).");
            }
            return Lang.T($"Siap. Buka shop atau pilihan souvenir lalu tekan {Hk("hotkey_analisis")}.\n" +
                   $"• {Hk("hotkey_kalibrasi")}: kalibrasi area screenshot\n• {Hk("hotkey_tampil_sembunyi")}: tampil/sembunyi overlay\n• {Hk("hotkey_klik_tembus")}: klik tembus on/off",
                   $"Ready. Open the shop or a souvenir choice, then press {Hk("hotkey_analisis")}.\n" +
                   $"• {Hk("hotkey_kalibrasi")}: calibrate screenshot area\n• {Hk("hotkey_tampil_sembunyi")}: show/hide overlay\n• {Hk("hotkey_klik_tembus")}: click-through on/off");
        }

        public void OnStart()
        {
            RefreshAccounts(true, null);
            _answer = StartupMessage(out _error);
            Push(); PushAnswer();
        }

        // ---------------------------------------------------------------- calls from JavaScript
        static string S(JsonArray a, int i) => a != null && a.Count > i && a[i] != null ? (a[i].GetValueKind() == JsonValueKind.String ? a[i].GetValue<string>() : a[i].ToJsonString()) : "";
        static bool B(JsonArray a, int i) { try { return a != null && a.Count > i && a[i] != null && a[i].GetValue<bool>(); } catch { return false; } }

        /// <summary>Runs a JS call. Returns a JSON value for the reply (or null).</summary>
        public JsonNode Invoke(string fn, JsonArray args, string source)
        {
            switch (fn)
            {
                case "get_state": return State();
                case "analyze": StartJob(null, true, source == "main"); return null;
                case "ask":
                    {
                        bool shot = B(args, 1);
                        StartJob(S(args, 0), shot, shot && source == "main");
                        if (source == "overlay") _host.RunOnUi(_host.FocusGame);
                        return null;
                    }
                case "focus_game": _host.RunOnUi(_host.FocusGame); return null;
                case "cancel": Cancel(); return null;
                case "set_model": SetModel(S(args, 0)); return null;
                case "set_provider": SetProvider(S(args, 0)); return null;
                case "set_fallback": Cfg.Set("cadangan_otomatis", B(args, 0)); Push(); return null;
                case "set_gemini_model": SetGeminiModel(S(args, 0)); return null;
                case "cycle_model": CycleModel(); return null;
                case "login": return Login(S(args, 0));
                case "logout": return Logout(S(args, 0));
                case "refresh_accounts": RefreshAccounts(true, null); return null;
                case "calibrate": new Thread(() => Calibrate(source == "main")) { IsBackground = true }.Start(); return null;
                case "calib_image": return CalibImage();
                case "calib_save": CalibSave(args != null && args.Count > 0 ? args[0] as JsonArray : null); return null;
                case "calib_cancel": CalibClose(); Push(); return null;
                case "reset_area":
                    Cfg.Set("area_potong", new JsonArray());
                    _answer = "Area direset. Screenshot memakai layar penuh."; _error = false; Push(); PushAnswer(); return null;
                case "new_run":
                    Engine.Reset(); _runNotes = ""; SaveState();
                    AddLog(Lang.T("Run baru", "New run"), Lang.T("Riwayat percakapan dihapus.", "Conversation history cleared."), null);
                    _answer = Lang.T("Run baru dimulai. Riwayat dihapus.", "New run started. History cleared."); _error = false; Push(); PushAnswer(); return null;
                case "save_notes": _notes = S(args, 0); _runNotes = S(args, 1); SaveState(); return null;
                case "set_hero": _heroManual = S(args, 0).Trim(); SaveState(); Push(); return null;
                case "update_game_data": UpdateGameData(); return null;
                case "update_stats": UpdateStats(); return null;
                case "set_lang": SetLang(S(args, 0)); return null;
                case "guide_data":
                    {
                        var sum = Summary();
                        var want = S(args, 0);
                        var hid = want.Length > 0 && Data.Heroes.ContainsKey(want) ? want : HeroId(sum);
                        var g = Guide.Data(hid, hid != null ? Data.HeroName(hid) : "", Cfg.Int("statistik_level", 5));
                        g["live_hero"] = HeroId(sum);
                        g["gold"] = sum?.Gold;
                        g["inventory"] = new JsonArray((sum?.Inventory ?? new List<string>()).Concat(sum?.Backpack ?? new List<string>()).Where(x => x != null).Select(x => (JsonNode)x).ToArray());
                        return g;
                    }
                case "check_update": CheckUpdate(true); return null;
                case "apply_update": ApplyUpdate(); return null;
                case "set_auto_update": Cfg.Set("cek_update_otomatis", B(args, 0)); Push(); return null;
                case "open_releases":
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Updater.ReleasesPage) { UseShellExecute = true }); } catch { }
                    return null;
                case "open_folder":
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(CoachPaths.Root) { UseShellExecute = true }); } catch { }
                    return null;
                default: return null;
            }
        }

        public void Shutdown()
        {
            try { SaveState(); } catch { }
            try { Engine.Cancel(); Engine.DropWarm(); } catch { }
        }
    }
}
