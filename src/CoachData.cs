using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MadnessItemHelper
{
    /// <summary>Folders and files of the coach, next to the exe ("Mentor Data"), so they are easy to find and back up.</summary>
    public static class CoachPaths
    {
        public static string Root => Path.Combine(AppContext.BaseDirectory, "Mentor Data");
        public static string Config => Path.Combine(Root, "config.json");
        /// <summary>Built-in rules, rewritten by every new app version (do not edit).</summary>
        public static string Rules => Path.Combine(Root, "aturan_bawaan.txt");
        /// <summary>The player's own extra rules; never touched by updates.</summary>
        public static string ExtraRules => Path.Combine(Root, "aturan_tambahan.txt");
        static string OldRules => Path.Combine(Root, "aturan_coach.txt");
        static string VersionFile => Path.Combine(Root, "versi_data.txt");
        public static string AppVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        public static string HeroStats => Path.Combine(Root, "data_hero_statistik.txt");
        public static string ModeData => Path.Combine(Root, "data_mode_game.txt");
        public static string StatsData => Path.Combine(Root, "data_midwaystats.txt");
        public static string Notes => Path.Combine(Root, "catatan_tetap.txt");
        public static string NewNotes => Path.Combine(Root, "catatan_baru.txt");
        public static string State => Path.Combine(Root, "state.json");
        public static string History => Path.Combine(Root, "riwayat");
        public static string Work => Path.Combine(Root, "cc_kerja");
        public static string Preview => Path.Combine(Root, "contoh_potongan.jpg");

        public static void Ensure()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Work);
            var newVersion = ReadText(VersionFile).Trim() != AppVersion;
            // older versions kept the rules in one editable file: keep it as a backup for the player
            try
            {
                var backup = Path.Combine(Root, "aturan_coach_lama.txt");
                if (File.Exists(OldRules)) { if (!File.Exists(backup)) File.Move(OldRules, backup); else File.Delete(OldRules); }
            }
            catch { }
            var gameCache = Path.Combine(Root, "data_game");
            foreach (var (path, res, always) in new[]
            {
                (Rules, "aturan_coach.txt", true),
                (HeroStats, "data_hero_statistik.txt", true),
                (ModeData, "data_mode_game.txt", !Directory.Exists(gameCache)),   // keep data the player refreshed with "Update game data"
            })
            {
                if (File.Exists(path) && !(newVersion && always)) continue;
                try
                {
                    using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(res);
                    if (s != null) { using var f = File.Create(path); s.CopyTo(f); }
                }
                catch { }
            }
            if (!File.Exists(ExtraRules))
            {
                try
                {
                    var hasBackup = File.Exists(Path.Combine(Root, "aturan_coach_lama.txt"));
                    File.WriteAllText(ExtraRules,
                        "# ATURAN TAMBAHAN / EXTRA RULES\n" +
                        "# Tulis aturan coach milikmu di bawah ini. File ini tidak pernah ditimpa update.\n" +
                        "# Write your own coach rules below. Updates never overwrite this file.\n" +
                        "# Baris yang diawali # diabaikan. / Lines starting with # are ignored.\n" +
                        (hasBackup ? "# Aturan lama kamu disimpan di aturan_coach_lama.txt: salin bagian yang pernah kamu ubah ke sini.\n" : "") +
                        "\n", new UTF8Encoding(false));
                }
                catch { }
            }
            try { File.WriteAllText(VersionFile, AppVersion, new UTF8Encoding(false)); } catch { }
            // catatan_baru.txt (from an update) replaces the fixed notes once
            try
            {
                if (File.Exists(NewNotes))
                {
                    File.WriteAllText(Notes, File.ReadAllText(NewNotes, Encoding.UTF8), new UTF8Encoding(false));
                    var used = Path.Combine(Root, "catatan_baru.dipakai.txt");
                    if (File.Exists(used)) File.Delete(used);
                    File.Move(NewNotes, used);
                }
            }
            catch { }
        }

        /// <summary>Built-in rules plus the player's extra rules (comment lines removed).</summary>
        public static string RulesText()
        {
            var rules = ReadText(Rules, "");
            if (rules.Trim().Length == 0)
            {
                try
                {
                    using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("aturan_coach.txt");
                    if (s != null) rules = new StreamReader(s, Encoding.UTF8).ReadToEnd();
                }
                catch { }
            }
            var extra = string.Join("\n", ReadText(ExtraRules).Replace("\r", "").Split('\n').Where(l => !l.TrimStart().StartsWith("#"))).Trim();
            return extra.Length > 0 ? rules.TrimEnd() + "\n\nATURAN TAMBAHAN PEMAIN (utamakan bila bertentangan dengan aturan di atas):\n" + extra : rules;
        }

        public static string ReadText(string path, string fallback = "")
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : fallback; } catch { return fallback; }
        }
    }

    /// <summary>Coach settings (same keys as the old Python config.json, so it can be copied over).</summary>
    public sealed class CoachConfig
    {
        static readonly string DefaultsJson = @"{
          ""cc_model"": ""sonnet"", ""cc_effort"": ""low"", ""cc_siap_sedia"": true, ""cc_path"": """", ""cc_timeout_detik"": 150,
          ""cc_ganti_system_prompt"": false,
          ""hotkey_analisis"": ""<f8>"", ""hotkey_tampil_sembunyi"": ""<f7>"", ""hotkey_klik_tembus"": ""<f6>"", ""hotkey_kalibrasi"": ""<ctrl>+<f8>"",
          ""area_potong"": [], ""gsi_port"": 3012, ""gsi_token"": """", ""dota_path"": """", ""monitor"": 1,
          ""kualitas_jpeg"": 88, ""sisi_terpanjang_maks"": 1568, ""ukuran_font"": 13,
          ""riwayat_tanya_jawab"": 3, ""mode_model"": ""seimbang"", ""penyedia"": ""claude"", ""cadangan_otomatis"": true,
          ""gemini_aktif"": false, ""agy_path"": """", ""gemini_model"": ""gemini-4-hydrogen-low"", ""gemini_timeout_detik"": 180, ""simpan_riwayat"": true
        }";

        readonly object _lock = new object();
        JsonObject _d;

        public CoachConfig()
        {
            JsonObject file = null;
            try { if (File.Exists(CoachPaths.Config)) file = JsonNode.Parse(File.ReadAllText(CoachPaths.Config, Encoding.UTF8)) as JsonObject; } catch { }
            _d = JsonNode.Parse(DefaultsJson).AsObject();
            if (file != null)
                foreach (var kv in file.ToList()) { _d[kv.Key] = kv.Value?.DeepClone(); }
        }

        public JsonNode Node(string k) { lock (_lock) return _d[k]?.DeepClone(); }
        public string Str(string k, string def = "")
        {
            lock (_lock)
            {
                var n = _d[k];
                if (n == null) return def;
                try { return n.GetValueKind() == JsonValueKind.String ? n.GetValue<string>() : n.ToJsonString(); } catch { return def; }
            }
        }
        public double Num(string k, double def = 0)
        {
            lock (_lock)
            {
                var n = _d[k];
                try { return n == null ? def : n.GetValueKind() == JsonValueKind.Number ? n.GetValue<double>() : double.Parse(n.GetValue<string>()); } catch { return def; }
            }
        }
        public int Int(string k, int def = 0) => (int)Math.Round(Num(k, def));
        public bool Bool(string k, bool def = false)
        {
            lock (_lock)
            {
                var n = _d[k];
                try { return n == null ? def : n.GetValueKind() == JsonValueKind.True || (n.GetValueKind() != JsonValueKind.False && def); } catch { return def; }
            }
        }

        public void Set(string k, JsonNode v)
        {
            lock (_lock)
            {
                _d[k] = v;
                Save();
            }
        }

        public void SetMany(params (string k, JsonNode v)[] items)
        {
            lock (_lock)
            {
                foreach (var (k, v) in items) _d[k] = v;
                Save();
            }
        }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(CoachPaths.Root);
                File.WriteAllText(CoachPaths.Config, _d.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
            }
            catch { }
        }

        public List<double[]> Areas()
        {
            var list = new List<double[]>();
            lock (_lock)
            {
                if (_d["area_potong"] is JsonArray arr)
                    foreach (var a in arr)
                        if (a is JsonArray b && b.Count == 4)
                            try { list.Add(b.Select(x => x.GetValue<double>()).ToArray()); } catch { }
            }
            return list;
        }

        // Claude model presets: (Claude Code model, effort, label)
        public static readonly Dictionary<string, (string model, string effort, string label)> Presets = new()
        {
            ["hemat"] = ("haiku", "low", "Hemat · Haiku"),
            ["seimbang"] = ("sonnet", "low", "Seimbang · Sonnet"),
            ["teliti"] = ("opus", "medium", "Teliti · Opus"),
        };

        public string ApplyPreset(string name, bool save)
        {
            if (name == null || !Presets.ContainsKey(name)) name = "seimbang";
            var p = Presets[name];
            lock (_lock)
            {
                _d["mode_model"] = name; _d["cc_model"] = p.model; _d["cc_effort"] = p.effort;
                if (save) Save();
            }
            return name;
        }
    }

    /// <summary>Mode data (heroes, antiques, souvenirs, item and ability names) from the bundled data.js.</summary>
    public sealed class MidwayData
    {
        public bool Ok;
        public string Version = "";
        public readonly Dictionary<string, JsonObject> Heroes = new();
        readonly Dictionary<string, string> _items = new();
        readonly Dictionary<string, string> _abil = new();
        JsonObject _souvenirs = new(), _antiques = new();
        readonly Dictionary<string, int> _svCount = new();

        public static MidwayData LoadEmbedded()
        {
            var d = new MidwayData();
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ui/data.js");
                using var r = new StreamReader(s, Encoding.UTF8);
                d.Load(r.ReadToEnd());
            }
            catch { }
            return d;
        }

        void Load(string raw)
        {
            int a = raw.IndexOf('{'), b = raw.LastIndexOf('}');
            if (a < 0 || b <= a) return;
            if (JsonNode.Parse(raw.Substring(a, b - a + 1)) is not JsonObject d) return;
            if (d["heroes"] is JsonArray hs)
                foreach (var h in hs.OfType<JsonObject>())
                    if (h["id"]?.GetValue<string>() is string id) Heroes[id] = h;
            if (d["items"] is JsonObject items)
                foreach (var kv in items)
                {
                    string name = kv.Value is JsonArray arr && arr.Count > 0 ? arr[0]?.ToString() : kv.Value is JsonObject o ? o["name"]?.ToString() : null;
                    if (!string.IsNullOrEmpty(name)) _items[kv.Key] = name;
                }
            void AddNames(JsonObject src) { if (src == null) return; foreach (var kv in src) if (kv.Value is JsonObject o && o["name"] != null && !_items.ContainsKey(kv.Key)) _items[kv.Key] = o["name"].ToString(); }
            AddNames(d["shop"] as JsonObject);
            _antiques = d["antiques"] as JsonObject ?? new JsonObject();
            AddNames(_antiques);
            _souvenirs = d["souvenirs"] as JsonObject ?? new JsonObject();
            AddNames(_souvenirs);
            if (d["abil"] is JsonObject ab)
                foreach (var kv in ab)
                    if (kv.Value is JsonArray arr && arr.Count >= 2) _abil[arr[0].ToString()] = arr[1].ToString();
            foreach (var h in Heroes.Values)
                foreach (var s in Strings(h["souvenirs"]).Concat(Strings(h["flex"])))
                    _svCount[s] = _svCount.TryGetValue(s, out var c) ? c + 1 : 1;
            Version = d["version"]?.ToString() ?? "";
            Ok = Heroes.Count > 0;
        }

        static IEnumerable<string> Strings(JsonNode n) => n is JsonArray a ? a.Select(x => x?.ToString()).Where(x => x != null) : Enumerable.Empty<string>();

        public static string Pretty(string raw)
        {
            var s = Regex.Replace(raw ?? "", "^(item_|npc_dota_hero_)", "");
            s = Regex.Replace(s, "^(dc_|dark_carnival_relic_)", "");
            return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.Replace('_', ' '));
        }

        public string Item(string id) => id != null && _items.TryGetValue(id, out var n) ? n : Pretty(id);
        public string Ability(string id) => id != null && _abil.TryGetValue(id, out var n) ? n : Pretty(id);
        public string HeroName(string id) => id != null && Heroes.TryGetValue(id, out var h) ? h["name"]?.ToString() : (string.IsNullOrEmpty(id) ? "" : Pretty(id));

        public string HeroIdFromText(string text)
        {
            var t = (text ?? "").Trim().ToLowerInvariant();
            if (t.Length == 0) return null;
            foreach (var kv in Heroes)
            {
                var name = (kv.Value["name"]?.ToString() ?? "").ToLowerInvariant();
                if (t == kv.Key.ToLowerInvariant() || t == name || t == kv.Key.Replace('_', ' ').ToLowerInvariant()) return kv.Key;
            }
            foreach (var kv in Heroes)
                if ((kv.Value["name"]?.ToString() ?? "").ToLowerInvariant().Contains(t)) return kv.Key;
            return null;
        }

        static string Short(string text, int n)
        {
            text = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            return text.Length <= n ? text : text.Substring(0, n - 1).TrimEnd() + "…";
        }

        /// <summary>Compact pool of the hero for the prompt (antiques, special shop items, souvenirs).</summary>
        public string HeroPack(string hid)
        {
            if (hid == null || !Heroes.TryGetValue(hid, out var h)) return "";
            var lines = new List<string> { $"DATA MODE UNTUK {h["name"]?.ToString().ToUpperInvariant()} (dari file game; ini pool resmi hero ini):" };
            var ants = Strings(h["antiques"]).ToList();
            if (ants.Count > 0)
            {
                lines.Add("Antique yang bisa muncul:");
                foreach (var aid in ants)
                {
                    var a = _antiques[aid] as JsonObject ?? new JsonObject();
                    var tree = a["tree"] as JsonObject ?? new JsonObject();
                    var parts = (tree["children"] as JsonArray)?.Select(c => c?["name"]?.ToString() ?? "?").ToList() ?? new List<string>();
                    if (tree["scroll"] != null && tree["scroll"].ToString() != "0") parts.Add("resep " + tree["scroll"]);
                    var recipe = parts.Count > 0 ? string.Join(" + ", parts) : "?";
                    var cost = tree["cost"] != null ? $" ({tree["cost"]}g)" : "";
                    lines.Add($"• {a["name"]?.ToString() ?? Item(aid)} = {recipe}{cost}. {Short(a["desc"]?.ToString(), 170)}");
                }
            }
            var items = Strings(h["items"]).ToList();
            if (items.Count > 0) lines.Add("Item toko khusus pool hero ini: " + string.Join(", ", items));
            var sv = Strings(h["souvenirs"]).ToList();
            var special = sv.Where(s => _svCount.TryGetValue(s, out var c) && c == 1).ToList();
            var main = sv.Where(s => !(_svCount.TryGetValue(s, out var c) && c == 1)).ToList();
            if (special.Count > 0)
            {
                lines.Add("Souvenir KHUSUS hero ini:");
                foreach (var sid in special)
                {
                    var s = _souvenirs[sid] as JsonObject ?? new JsonObject();
                    lines.Add($"• {s["name"]?.ToString() ?? Item(sid)}: {Short(s["desc"]?.ToString(), 200)}");
                }
            }
            if (main.Count > 0) lines.Add("Pool souvenir utama: " + string.Join(", ", main.Select(Item)));
            var flex = Strings(h["flex"]).ToList();
            if (flex.Count > 0) lines.Add("Souvenir flex: " + string.Join(", ", flex.Select(Item)));
            return string.Join("\n", lines);
        }

        /// <summary>Summary of a GSI payload for the UI and the prompt.</summary>
        public GsiSummary Summarize(JsonObject g)
        {
            if (g == null) return null;
            var hero = g["hero"] as JsonObject ?? new JsonObject();
            var player = g["player"] as JsonObject ?? new JsonObject();
            var items = g["items"] as JsonObject ?? new JsonObject();
            string Slot(string k)
            {
                var it = items[k] as JsonObject;
                var n = it?["name"]?.ToString();
                if (string.IsNullOrEmpty(n) || n == "empty") return null;
                int c = 0; try { c = it["charges"]?.GetValue<int>() ?? 0; } catch { }
                return Item(n) + (c > 1 ? " x" + c : "");
            }
            int? I(JsonNode n) { try { return n?.GetValue<int>(); } catch { return null; } }
            var hid = (hero["name"]?.ToString() ?? "").Replace("npc_dota_hero_", "");
            var skills = new List<string>();
            if (g["abilities"] is JsonObject abs)
                foreach (var kv in abs)
                {
                    var name = kv.Value?["name"]?.ToString() ?? "";
                    if (name.Length == 0 || name.Contains("special_bonus") || name.Contains("hidden") || name.StartsWith("plus_")) continue;
                    skills.Add($"{Ability(name)} {I(kv.Value["level"]) ?? 0}");
                }
            return new GsiSummary
            {
                HeroId = hid.Length > 0 ? hid : null,
                Hero = HeroName(hid.Length > 0 ? hid : null),
                Level = I(hero["level"]), Hp = I(hero["health"]), MaxHp = I(hero["max_health"]), Mana = I(hero["mana"]), MaxMana = I(hero["max_mana"]),
                Gold = I(player["gold"]),
                Inventory = Enumerable.Range(0, 6).Select(i => Slot("slot" + i)).ToList(),
                Backpack = Enumerable.Range(6, 3).Select(i => Slot("slot" + i)).ToList(),
                Stash = Enumerable.Range(0, 6).Select(i => Slot("stash" + i)).ToList(),
                Extra = new[] { Slot("neutral0"), Slot("teleport0") }.Where(x => x != null).ToList(),
                Skills = skills
            };
        }
    }

    public sealed class GsiSummary
    {
        public string HeroId, Hero;
        public int? Level, Hp, MaxHp, Mana, MaxMana, Gold;
        public List<string> Inventory, Backpack, Stash, Extra, Skills;

        public string PromptText()
        {
            string F(List<string> l) => string.Join(", ", l.Select(x => x ?? "-"));
            var lines = new List<string> { "DATA GSI (live dari Dota, akurat. Utamakan angka ini di atas angka yang terbaca di screenshot):" };
            lines.Add($"Hero: {(string.IsNullOrEmpty(Hero) ? "?" : Hero)} level {Level}, HP {Hp}/{MaxHp}, mana {Mana}/{MaxMana}");
            if (Gold != null) lines.Add("Gold: " + Gold);
            lines.Add("Inventory (6 slot): " + F(Inventory));
            lines.Add("Backpack: " + F(Backpack));
            if (Stash.Any(x => x != null)) lines.Add("Stash: " + F(Stash));
            if (Extra.Count > 0) lines.Add("Slot lain: " + string.Join(", ", Extra));
            if (Skills.Count > 0) lines.Add("Level skill: " + string.Join(", ", Skills));
            return string.Join("\n", lines);
        }
    }
}
