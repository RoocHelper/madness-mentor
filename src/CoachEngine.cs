using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;

namespace MadnessItemHelper
{
    public sealed class BackendException : Exception
    {
        public bool Fallback { get; }
        public bool ToolDenied { get; set; }
        public BackendException(string msg, bool fallback = true) : base(msg) { Fallback = fallback; }
    }

    /// <summary>Talks to Claude (Claude Code CLI, logged-in account) or Gemini (Antigravity CLI, Google account). No API keys.</summary>
    public sealed class CoachEngine
    {
        public static readonly Dictionary<string, string> Names = new() { ["claude"] = "Claude", ["gemini"] = "Gemini" };
        const double WarmMaxAgeSec = 15 * 60;

        readonly CoachConfig _cfg;
        readonly MidwayData _data;
        readonly object _warmLock = new object();
        Warm _warm, _cur;
        volatile bool _cancel;
        public readonly List<(string q, string a)> History = new();
        int _shots;
        public Dictionary<string, object> LastTiming = new();
        public string LastProvider;

        sealed class Warm
        {
            public HiddenProcess P;
            public string Key;
            public readonly StringBuilder Err = new StringBuilder();
        }

        public CoachEngine(CoachConfig cfg, MidwayData data) { _cfg = cfg; _data = data; }

        public string HeroNameOf(string id) => _data.HeroName(id);

        public List<(string id, string name)> HeroList() => _data.Heroes.Keys.Select(k => (k, _data.HeroName(k))).ToList();

        /// <summary>Gemini is switched off unless "gemini_aktif" is true in Mentor Data\config.json.</summary>
        public bool GeminiEnabled => _cfg.Bool("gemini_aktif", false);

        public string Provider => GeminiEnabled && _cfg.Str("penyedia") == "gemini" ? "gemini" : "claude";

        // ---------------------------------------------------------------- finding the CLIs
        static string Which(params string[] names)
        {
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in path.Split(Path.PathSeparator))
                foreach (var n in names)
                {
                    try { var f = Path.Combine(dir.Trim('"'), n); if (File.Exists(f)) return f; } catch { }
                }
            return null;
        }

        public string FindClaude()
        {
            var custom = _cfg.Str("cc_path").Trim();
            if (custom.Length > 0 && File.Exists(custom)) return custom;
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Which("claude.exe", "claude.cmd")
                ?? new[] { Path.Combine(home, ".local", "bin", "claude.exe"), Path.Combine(appdata, "npm", "claude.cmd") }.FirstOrDefault(File.Exists);
        }

        public string FindAgy()
        {
            var custom = _cfg.Str("agy_path").Trim();
            if (custom.Length > 0 && File.Exists(custom)) return custom;
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Which("agy.exe", "agy.cmd")
                ?? new[] { Path.Combine(la, "agy", "bin", "agy.exe"), Path.Combine(home, ".local", "bin", "agy.exe") }.FirstOrDefault(File.Exists);
        }

        public string Find(string provider) => provider == "gemini" ? (GeminiEnabled ? FindAgy() : null) : FindClaude();

        // ---------------------------------------------------------------- prompt pieces
        public string SystemText(string heroId)
        {
            var rules = CoachPaths.RulesText();
            if (rules.Trim().Length == 0) rules = "Kamu adalah coach Dota 2 Midway of Madness.";
            var pack = heroId != null ? _data.HeroPack(heroId) : "";
            var stats = heroId != null ? HeroStatsText(_data.HeroName(heroId)) : "";
            var mode = GameData.PromptText(heroId);
            var site = StatsData.PromptText(heroId);
            if (Lang.En) rules = EnglishNote + "\n\n" + rules;
            return rules + (pack.Length > 0 ? "\n\n" + pack : "") + (stats.Length > 0 ? "\n\n" + stats : "") + (mode.Length > 0 ? "\n\n" + mode : "") + (site.Length > 0 ? "\n\n" + site : "");
        }

        const string EnglishNote =
            "LANGUAGE: The player uses the app in ENGLISH. The rules and data below are written in Indonesian; follow them, but write EVERY answer in clear, short English. " +
            "Translate the fixed labels: \"Status Pin: PIN <item>\" -> \"Pin: PIN <item>\", \"TIDAK PERLU PIN\" -> \"NO PIN NEEDED\", \"AMBIL:\" -> \"PICK:\", \"BELI\" -> \"BUY\", \"JUAL\" -> \"SELL\", \"Lewati\" -> \"Skip\", " +
            "\"Upgrade Points\", item, hero, souvenir and ability names stay in English as in the game. Read the player's notes even if they are in Indonesian.";

        /// <summary>The line of Mentor Data\data_hero_statistik.txt for this hero (souvenir, augment and NPC win rates), with the file's reading guide.</summary>
        static string HeroStatsText(string heroName)
        {
            if (string.IsNullOrWhiteSpace(heroName)) return "";
            var lines = CoachPaths.ReadText(CoachPaths.HeroStats).Replace("\r", "").Split('\n');
            var key = heroName.Trim().ToUpperInvariant();
            var alt = key == "WINDRANGER" ? "WINDRUNNER" : key == "TIMBERSAW" ? "SHREDDER" : key;
            var line = lines.FirstOrDefault(l => l.StartsWith(key + " (") || l.StartsWith(alt + " (") || l.StartsWith(key + ":"));
            if (line == null) return "";
            var guide = lines.FirstOrDefault(l => l.StartsWith("Cara baca")) ?? "";
            return "STATISTIK HERO (data win rate komunitas; pakai untuk memilih souvenir, augment, dan opsi NPC):\n" + (guide.Length > 0 ? guide + "\n" : "") + line.Trim();
        }

        public static string ContextText(string hero, string notes, string runNotes, string request, int pieces, string gsiText)
        {
            var parts = new List<string>
            {
                "Waktu: " + DateTime.Now.ToString("HH:mm"),
                "Hero saat ini: " + (string.IsNullOrWhiteSpace(hero) ? "belum diketahui (tebak dari screenshot bila terlihat)" : hero.Trim())
            };
            if (!string.IsNullOrEmpty(gsiText)) parts.Add(gsiText);
            if (!string.IsNullOrWhiteSpace(notes)) parts.Add("CATATAN TETAP pemain (wajib diikuti):\n" + notes.Trim());
            if (!string.IsNullOrWhiteSpace(runNotes)) parts.Add("CATATAN RUN INI:\n" + runNotes.Trim());
            if (pieces > 1) parts.Add($"Gambar berisi {pieces} potongan layar yang disusun atas-bawah (dipisah garis abu-abu).");
            else if (pieces == 1) parts.Add("Gambar adalah potongan sebagian layar.");
            parts.Add("Permintaan: " + request.Trim());
            return string.Join("\n\n", parts);
        }

        string HistoryText()
        {
            lock (History)
            {
                if (History.Count == 0) return "";
                var o = new List<string> { "RIWAYAT RUN INI (paling bawah = terbaru):" };
                foreach (var (q, a) in History) o.Add($"[Permintaan] {q}\n[Jawabanmu] {(a.Length <= 700 ? a : a.Substring(0, 700) + " …")}");
                return string.Join("\n\n", o);
            }
        }

        void Remember(string request, bool hadImage, string answer)
        {
            lock (History)
            {
                if (hadImage) { _shots++; request = $"[Screenshot #{_shots}] {request}"; }
                History.Add((request, string.IsNullOrEmpty(answer) ? "(kosong)" : answer));
                int keep = Math.Max(1, _cfg.Int("riwayat_tanya_jawab", 3));
                while (History.Count > keep) History.RemoveAt(0);
            }
        }

        public void Reset() { lock (History) { History.Clear(); _shots = 0; } }

        // ---------------------------------------------------------------- commands
        string SystemFile(string system)
        {
            Directory.CreateDirectory(CoachPaths.Work);
            var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(system))).Substring(0, 10).ToLowerInvariant();
            var path = Path.Combine(CoachPaths.Work, "sistem_" + hash + ".txt");
            try
            {
                if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != system)
                {
                    File.WriteAllText(path, system, new UTF8Encoding(false));
                    foreach (var old in new DirectoryInfo(CoachPaths.Work).GetFiles("sistem_*.txt").OrderByDescending(f => f.LastWriteTimeUtc).Skip(6))
                        try { old.Delete(); } catch { }
                }
                File.WriteAllText(Path.Combine(CoachPaths.Work, "sistem.txt"), system, new UTF8Encoding(false));
            }
            catch { }
            return path;
        }

        List<string> ClaudeArgs(string systemFile)
        {
            var a = new List<string> { "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose",
                "--include-partial-messages", "--tools", "", "--no-session-persistence", "--max-turns", "1",
                "--strict-mcp-config", "--disable-slash-commands" };
            var m = _cfg.Str("cc_model").Trim(); if (m.Length > 0) { a.Add("--model"); a.Add(m); }
            var e = _cfg.Str("cc_effort").Trim(); if (e.Length > 0) { a.Add("--effort"); a.Add(e); }
            a.Add(_cfg.Bool("cc_ganti_system_prompt") ? "--system-prompt-file" : "--append-system-prompt-file");
            a.Add(systemFile);
            return a;
        }

        List<string> GeminiArgs()
        {
            // --mode plan: Gemini may only read (open the screenshot file), never run commands or write files.
            var model = _cfg.Str("gemini_model");
            if (string.IsNullOrWhiteSpace(model)) model = "gemini-4-hydrogen-low";
            return new List<string> { "--model", model, "--mode", "plan", "--add-dir", CoachPaths.Work,
                "--input-format", "stream-json", "--output-format", "stream-json", "-p=" };
        }

        (string exe, List<string> args)? CommandFor(string provider, string system)
        {
            var exe = Find(provider);
            if (exe == null) return null;
            return (exe, provider == "gemini" ? GeminiArgs() : ClaudeArgs(SystemFile(system)));
        }

        static string KeyOf(string exe, List<string> args) => exe + "\u0001" + string.Join("\u0001", args);

        Warm Spawn(string exe, List<string> args)
        {
            Directory.CreateDirectory(CoachPaths.Work);
            var w = new Warm { P = HiddenProcess.Start(exe, args, CoachPaths.Work), Key = KeyOf(exe, args) };
            new Thread(() =>
            {
                try
                {
                    using var r = new StreamReader(w.P.StdErr, Encoding.UTF8);
                    string line;
                    while ((line = r.ReadLine()) != null) lock (w.Err) { w.Err.AppendLine(line); if (w.Err.Length > 8000) w.Err.Remove(0, w.Err.Length - 8000); }
                }
                catch { }
            }) { IsBackground = true }.Start();
            return w;
        }

        static void KillW(Warm w) { if (w == null) return; try { w.P.Kill(); w.P.Dispose(); } catch { } }

        static bool Usable(Warm w, string key) => w != null && w.Key == key && !w.P.HasExited && (DateTime.UtcNow - w.P.Started).TotalSeconds < WarmMaxAgeSec;

        /// <summary>Starts the CLI ahead of time so the start-up seconds are not felt when F8 is pressed.</summary>
        public void Prewarm(string heroId)
        {
            if (!_cfg.Bool("cc_siap_sedia", true)) { DropWarm(); return; }
            var cmd = CommandFor(Provider, SystemText(heroId));
            if (cmd == null) return;
            var key = KeyOf(cmd.Value.exe, cmd.Value.args);
            lock (_warmLock)
            {
                if (Usable(_warm, key)) return;
                KillW(_warm); _warm = null;
                try { _warm = Spawn(cmd.Value.exe, cmd.Value.args); } catch { _warm = null; }
            }
        }

        public void DropWarm() { lock (_warmLock) { KillW(_warm); _warm = null; } }

        (Warm w, bool warm) Take(string exe, List<string> args)
        {
            var key = KeyOf(exe, args);
            Warm w;
            lock (_warmLock) { w = _warm; _warm = null; }
            if (Usable(w, key)) return (w, true);
            KillW(w);
            return (Spawn(exe, args), false);
        }

        public void Cancel()
        {
            _cancel = true;
            try { _cur?.P.Kill(); } catch { }
        }

        // ---------------------------------------------------------------- asking
        public string Ask(string imageB64, string text, string request, Action<string> onDelta, string heroId)
        {
            _cancel = false;
            LastTiming = new Dictionary<string, object>();
            LastProvider = null;
            var system = SystemText(heroId);
            var order = new List<string> { Provider };
            var other = Provider == "gemini" ? "claude" : "gemini";
            if (_cfg.Bool("cadangan_otomatis", true) && Find(other) != null) order.Add(other);
            var errors = new List<(string p, string m)>();
            string answer = null;
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0) onDelta(null);   // clear half-written text from the previous provider
                try
                {
                    answer = order[i] == "gemini" ? AskGemini(imageB64, text, system, onDelta) : AskClaude(imageB64, text, system, onDelta);
                    LastProvider = order[i];
                    break;
                }
                catch (BackendException e)
                {
                    errors.Add((order[i], e.Message));
                    if (!e.Fallback || _cancel || i == order.Count - 1)
                    {
                        if (errors.Count > 1) throw new BackendException(string.Join(" | ", errors.Select(x => Names[x.p] + ": " + x.m)), false);
                        throw;
                    }
                }
            }
            LastTiming["penyedia"] = Names[LastProvider] + (errors.Count > 0 ? " (cadangan)" : "");
            if (errors.Count > 0)
            {
                var m = errors[0].m;
                answer += $"\n⚠ Dijawab {Names[LastProvider]} karena {Names[errors[0].p]}: {(m.Length > 140 ? m.Substring(0, 140) : m)}";
            }
            Remember(request, imageB64 != null, answer);
            return answer;
        }

        static string ClaudeFriendly(string msg)
        {
            var low = msg.ToLowerInvariant();
            if (low.Contains("login") || low.Contains("not logged") || low.Contains("authenticat") || low.Contains("oauth"))
                return Lang.T("Claude Code belum login. Klik Login Claude di menu Coach AI.", "Claude Code is not logged in. Click Login Claude in the Coach AI menu.");
            if (low.Contains("limit") && (low.Contains("usage") || low.Contains("reached") || low.Contains("rate")))
                return "Kuota Claude habis untuk sementara. Detail: " + Cut(msg, 200);
            return "Claude Code error: " + Cut(msg, 300);
        }

        public static string GeminiFriendly(string msg)
        {
            var low = msg.ToLowerInvariant();
            if (low.Contains("capacity") || low.Contains("503") || low.Contains("high traffic") || low.Contains("unavailable"))
                return "Server Gemini sedang penuh. Coba lagi sebentar lagi.";
            if (low.Contains("quota") || low.Contains("exhaust") || low.Contains("429") || (low.Contains("limit") && (low.Contains("week") || low.Contains("reached"))))
                return "Kuota Gemini habis untuk minggu ini. Detail: " + Cut(msg, 160);
            if (low.Contains("login") || low.Contains("sign in") || low.Contains("unauthenticated") || low.Contains("credential") || low.Contains("401"))
                return "Gemini belum login. Klik Login Gemini di menu Coach AI.";
            return "Gemini error: " + Cut(msg, 300);
        }

        static string Cut(string s, int n) => s == null ? "" : (s.Length <= n ? s : s.Substring(0, n));
        static double Secs(DateTime t0) => Math.Round((DateTime.UtcNow - t0).TotalSeconds, 1);

        /// <summary>Runs one turn: writes the payload, reads NDJSON lines until `isDone` returns true.</summary>
        void RunTurn(string exe, List<string> args, byte[] payload, double timeoutSec, Func<JsonObject, bool> onLine, out Warm used, out bool timedOut)
        {
            var (w, warm) = Take(exe, args);
            used = w;
            _cur = w;
            LastTiming["siap"] = warm;
            bool to = false;
            using var timer = new Timer(_ => { to = true; try { w.P.Kill(); } catch { } }, null, (int)(timeoutSec * 1000), Timeout.Infinite);
            new Thread(() => { try { w.P.StdIn.Write(payload, 0, payload.Length); w.P.StdIn.Flush(); w.P.StdIn.Dispose(); } catch { } }) { IsBackground = true }.Start();
            if (_cancel) w.P.Kill();
            try
            {
                using var r = new StreamReader(w.P.StdOut, Encoding.UTF8);
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0) continue;
                    JsonObject msg;
                    try { msg = JsonNode.Parse(line) as JsonObject; } catch { continue; }
                    if (msg != null && onLine(msg)) break;
                }
                if (!w.P.WaitForExit(10000)) w.P.Kill();
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            finally
            {
                _cur = null;
                timedOut = to;
            }
        }

        void LogTiming(string tag, Warm w)
        {
            try
            {
                string err; lock (w.Err) err = w.Err.ToString();
                File.WriteAllText(Path.Combine(CoachPaths.Work, tag == "gemini" ? "stderr_gemini.txt" : "stderr_terakhir.txt"), Cut(err, 2000), new UTF8Encoding(false));
                File.AppendAllText(Path.Combine(CoachPaths.Work, "waktu.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + (tag == "gemini" ? "gemini " : "") + JsonSerializer.Serialize(LastTiming) + "\n");
            }
            catch { }
            try { w.P.Dispose(); } catch { }
        }

        string AskClaude(string imageB64, string text, string system, Action<string> onDelta)
        {
            var t0 = DateTime.UtcNow;
            var cmd = CommandFor("claude", system) ?? throw new BackendException(Lang.T("Claude Code belum terpasang di komputer ini.", "Claude Code is not installed on this computer."));
            LastTiming = new Dictionary<string, object> { ["gambar_kb"] = (imageB64?.Length ?? 0) * 3 / 4 / 1024 };
            var hist = HistoryText();
            var content = new JsonArray();
            if (imageB64 != null) content.Add(new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "image/jpeg", ["data"] = imageB64 } });
            content.Add(new JsonObject { ["type"] = "text", ["text"] = hist.Length > 0 ? hist + "\n\n=====\n\n" + text : text });
            var msg = new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = content }, ["parent_tool_use_id"] = null };
            var payload = Encoding.UTF8.GetBytes(msg.ToJsonString() + "\n");

            var chunks = new StringBuilder(); var assistant = new StringBuilder(); JsonObject result = null;
            RunTurn(cmd.exe, cmd.args, payload, _cfg.Num("cc_timeout_detik", 150), m =>
            {
                var kind = m["type"]?.ToString();
                if (kind == "system" && m["subtype"]?.ToString() == "init") LastTiming.TryAdd("mulai", Secs(t0));
                else if (kind == "stream_event")
                {
                    var ev = m["event"] as JsonObject; var t = ev?["type"]?.ToString();
                    if (t == "message_start") LastTiming.TryAdd("terkirim", Secs(t0));
                    else if (t == "content_block_start" && ev["content_block"]?["type"]?.ToString() == "thinking") LastTiming["berpikir"] = true;
                    else if (t == "content_block_delta" && ev["delta"]?["type"]?.ToString() == "text_delta")
                    {
                        LastTiming.TryAdd("teks_pertama", Secs(t0));
                        var d = ev["delta"]["text"]?.ToString() ?? "";
                        chunks.Append(d); onDelta(d);
                    }
                }
                else if (kind == "assistant" && m["message"]?["content"] is JsonArray blocks)
                {
                    foreach (var b in blocks) { if (b?["type"]?.ToString() == "text") assistant.Append(b["text"]?.ToString()); }
                }
                else if (kind == "result") { result = m; return true; }
                return false;
            }, out var w, out var timedOut);
            LastTiming["total"] = Secs(t0);
            string err; lock (w.Err) err = w.Err.ToString().Trim();
            int code = w.P.ExitCode;
            LogTiming("claude", w);

            if (_cancel) throw new BackendException(Lang.T("Dibatalkan.", "Cancelled."), false);
            if (result == null)
            {
                if (timedOut) throw new BackendException(Lang.T($"Claude Code tidak menjawab dalam {_cfg.Int("cc_timeout_detik", 150)} detik.", $"Claude Code did not answer within {_cfg.Int("cc_timeout_detik", 150)} seconds."));
                throw new BackendException(Lang.T($"Claude Code berhenti tanpa jawaban (kode {code}). ", $"Claude Code stopped without an answer (code {code}). ") + (err.Length > 0 ? Cut(err.Substring(Math.Max(0, err.Length - 400)), 400) : Lang.T("Cek login Claude.", "Check the Claude login.")));
            }
            var sub = result["subtype"]?.ToString();
            bool isErr = false; try { isErr = result["is_error"]?.GetValue<bool>() ?? false; } catch { }
            if (isErr || (sub != null && sub != "success")) throw new BackendException(ClaudeFriendly(result["result"]?.ToString() ?? sub ?? "error"));
            var answer = (chunks.Length > 0 ? chunks.ToString() : assistant.Length > 0 ? assistant.ToString() : result["result"]?.ToString() ?? "").Trim();
            return answer;
        }

        string AskGemini(string imageB64, string text, string system, Action<string> onDelta)
        {
            try { return AskGeminiOnce(imageB64, text, system, onDelta, false); }
            catch (BackendException e) when (e.ToolDenied && !_cancel)
            {
                onDelta(null);   // Gemini tried a tool and was refused: one more try with a firm rule
                return AskGeminiOnce(imageB64, text, system, onDelta, true);
            }
        }

        string AskGeminiOnce(string imageB64, string text, string system, Action<string> onDelta, bool strict)
        {
            var t0 = DateTime.UtcNow;
            var cmd = CommandFor("gemini", system) ?? throw new BackendException("Antigravity CLI (agy) untuk Gemini belum terpasang.");
            LastTiming = new Dictionary<string, object> { ["gambar_kb"] = (imageB64?.Length ?? 0) * 3 / 4 / 1024 };
            Directory.CreateDirectory(CoachPaths.Work);
            string note;
            if (imageB64 != null)
            {
                foreach (var f in new DirectoryInfo(CoachPaths.Work).GetFiles("layar_*.jpg")) try { f.Delete(); } catch { }
                var img = Path.Combine(CoachPaths.Work, $"layar_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.jpg");
                File.WriteAllBytes(img, Convert.FromBase64String(imageB64));
                note = $"\n\nSCREENSHOT: {img}\nBuka file gambar itu dengan alat baca file dan pakai isinya untuk menjawab. " +
                       "Itu satu-satunya alat yang boleh dipakai: jangan jalankan perintah, jangan mencari atau membuka file lain, dan jangan mengubah file apa pun.";
            }
            else note = "\n\nTidak ada screenshot. JANGAN memakai alat apa pun (tidak menjalankan perintah, tidak mencari file). Semua data yang kamu perlukan sudah ada di instruksi ini; langsung tulis jawabannya.";
            if (strict) note += "\nPERCOBAAN KEDUA: tadi kamu mencoba menjalankan perintah dan ditolak. Jangan ulangi; langsung tulis jawaban akhir dalam bentuk teks.";
            var hist = HistoryText();
            var prompt = "INSTRUKSI SISTEM (ikuti seluruhnya):\n" + system + "\n\n=====\n\n" + (hist.Length > 0 ? hist + "\n\n=====\n\n" : "") + text + note;
            var payload = Encoding.UTF8.GetBytes(new JsonObject { ["event"] = "user", ["message"] = new JsonObject { ["content"] = prompt } }.ToJsonString() + "\n");

            JsonObject result = null; JsonNode curStep = null; var streamed = new StringBuilder();
            RunTurn(cmd.exe, cmd.args, payload, _cfg.Num("gemini_timeout_detik", 180), m =>
            {
                var ev = m["event"]?.ToString();
                if (ev == "init") LastTiming.TryAdd("mulai", Secs(t0));
                else if (ev == "step_update" && m["step_update"] is JsonObject st)
                {
                    var type = st["step_type"]?.ToString();
                    if (type == "tool") LastTiming["buka_gambar"] = true;
                    else if (type == "agent_response" && st["text_delta"] != null)
                    {
                        var idx = st["step_index"];
                        if (curStep != null && idx?.ToJsonString() != curStep.ToJsonString() && streamed.Length > 0) { onDelta(null); streamed.Clear(); }
                        curStep = idx?.DeepClone();
                        LastTiming.TryAdd("teks_pertama", Secs(t0));
                        var d = st["text_delta"].ToString();
                        streamed.Append(d); onDelta(d);
                    }
                }
                else if (ev == "result") { result = m["result"] as JsonObject ?? new JsonObject(); return true; }
                return false;
            }, out var w, out var timedOut);
            LastTiming["total"] = Secs(t0);
            string err; lock (w.Err) err = w.Err.ToString();
            int code = w.P.ExitCode;
            LogTiming("gemini", w);

            if (_cancel) throw new BackendException("Dibatalkan.", false);
            if (result == null)
            {
                if (timedOut) throw new BackendException($"Gemini tidak menjawab dalam {_cfg.Int("gemini_timeout_detik", 180)} detik.");
                throw new BackendException(GeminiFriendly(err.Trim().Length > 0 ? Cut(err.Trim(), 300) : $"berhenti tanpa jawaban (kode {code})"));
            }
            if (!string.Equals(result["status"]?.ToString(), "SUCCESS", StringComparison.OrdinalIgnoreCase))
                throw new BackendException(GeminiFriendly(result["error"]?.ToString() ?? result["status"]?.ToString() ?? "error"));
            var answer = (result["response"]?.ToString() is string r && r.Length > 0 ? r : streamed.ToString()).Trim();
            if (answer.Length == 0)
            {
                var low = err.ToLowerInvariant();
                if (low.Contains("permission") || low.Contains("auto-denied"))
                    throw new BackendException("Gemini mencoba menjalankan perintah (ditolak demi keamanan) dan tidak menjawab.") { ToolDenied = true };
                throw new BackendException("Gemini tidak memberi jawaban.");
            }
            return answer;
        }

        // ---------------------------------------------------------------- accounts
        public JsonObject AccountStatus(string provider, bool withModels)
        {
            var exe = Find(provider);
            if (exe == null) return new JsonObject { ["terpasang"] = false, ["login"] = false, ["info"] = Lang.T("belum terpasang", "not installed") };
            try
            {
                if (provider == "claude")
                {
                    var (code, o, e) = HiddenProcess.Run(exe, new[] { "auth", "status", "--json" }, CoachPaths.Root, 25000);
                    bool? ok = null;
                    try { ok = (JsonNode.Parse(o) as JsonObject)?["loggedIn"]?.GetValue<bool>(); } catch { }
                    return new JsonObject { ["terpasang"] = true, ["login"] = ok, ["info"] = ok == true ? Lang.T("sudah login", "logged in") : ok == false ? Lang.T("belum login", "not logged in") : Cut((e + o).Trim(), 120) };
                }
                var (c2, out2, err2) = HiddenProcess.Run(exe, new[] { "usage" }, CoachPaths.Root, 25000);
                var info = new JsonObject { ["terpasang"] = true, ["login"] = null, ["info"] = Cut((err2 + out2).Trim(), 160) };
                bool found = false;
                foreach (var line in out2.Split('\n'))
                {
                    var parts = line.Split('\t').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                    var pct = parts.FirstOrDefault(x => x.EndsWith("%"));
                    if (pct == null) continue;
                    found = true;
                    info["login"] = true; info["kuota"] = pct;
                    var text = "sisa kuota mingguan " + pct;
                    var stamp = parts.FirstOrDefault(x => Regex.IsMatch(x, @"^\d{4}-\d\d-\d\dT"));
                    if (stamp != null && DateTimeOffset.TryParse(stamp, out var dt)) { info["reset"] = dt.ToLocalTime().ToString("dd/MM HH:mm"); text += ", reset " + info["reset"]; }
                    info["info"] = text;
                    break;
                }
                if (!found)
                {
                    var low = (out2 + err2).ToLowerInvariant();
                    if (low.Contains("login") || low.Contains("sign in") || low.Contains("auth")) { info["login"] = false; info["info"] = "belum login"; }
                }
                if (found && withModels)
                {
                    var (c3, out3, e3) = HiddenProcess.Run(exe, new[] { "models" }, CoachPaths.Root, 30000);
                    var models = new JsonArray();
                    foreach (var line in out3.Split('\n'))
                    {
                        var parts = line.Split('\t').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                        if (parts.Count >= 2 && parts[0].StartsWith("gemini")) models.Add(new JsonArray(parts[0], parts[1]));
                    }
                    info["models"] = models;
                }
                return info;
            }
            catch (Exception ex) { return new JsonObject { ["terpasang"] = true, ["login"] = null, ["info"] = Cut("gagal cek: " + ex.Message, 160) }; }
        }

        public static string TimingText(Dictionary<string, object> t)
        {
            if (t == null || t.Count == 0) return "";
            var who = t.TryGetValue("penyedia", out var p) ? p.ToString() : "Claude";
            var bits = new List<string> { t.TryGetValue("siap", out var s) && s is bool b && b ? who + " siap" : who + " dinyalakan dulu" };
            if (t.TryGetValue("mulai", out var m)) bits.Add($"mulai {m} dtk");
            if (t.TryGetValue("teks_pertama", out var f)) bits.Add($"teks pertama {f} dtk" + (t.ContainsKey("berpikir") ? " (sempat berpikir)" : ""));
            if (t.TryGetValue("total", out var tt)) bits.Add($"selesai {tt} dtk");
            if (t.TryGetValue("gambar_kb", out var kb) && kb is int k && k > 0) bits.Add($"gambar {k} KB");
            return string.Join(" · ", bits);
        }
    }
}
