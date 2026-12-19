using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MadnessItemHelper
{
    /// <summary>
    /// Offline win-rate statistics from midwaystats.com (public stats built from OpenDota):
    /// per difficulty level, per hero: final items, antiques, augments, souvenirs, popular skill order.
    /// "Perbarui statistik" downloads the JSON files once (polite, one by one), keeps a copy in Mentor Data\data_stats\
    /// and writes Mentor Data\data_midwaystats.txt, which the coach reads offline.
    /// </summary>
    public static class StatsData
    {
        const string Site = "https://midwaystats.com/data/";
        public static string CacheDir => Path.Combine(CoachPaths.Root, "data_stats");
        static readonly string[] LevelName = { "", "Clown", "Joker", "Jester", "Harlequin", "Puppet King", "Insanity" };

        public static string LastUpdated()
        {
            try { var p = Path.Combine(CacheDir, "diperbarui.txt"); return File.Exists(p) ? File.ReadAllText(p).Trim() : ""; } catch { return ""; }
        }

        /// <summary>Downloads the stats for one difficulty level and rebuilds the text. heroes = (our id, display name).</summary>
        public static async Task<string> UpdateAsync(IEnumerable<(string id, string name)> heroes, int level, Action<string> progress)
        {
            level = Math.Clamp(level, 1, 6);
            var files = new Dictionary<string, string>();
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MadnessMentor/2.0 (personal coach app)");
            async Task<string> Get(string path)
            {
                await Task.Delay(150).ConfigureAwait(false);   // gentle on the site
                var t = await http.GetStringAsync(Site + path).ConfigureAwait(false);
                files[path] = t;
                return t;
            }
            var all = JsonNode.Parse(await Get("heroes.json").ConfigureAwait(false));
            var lvl = JsonNode.Parse(await Get($"levels/{level}/heroes.json").ConfigureAwait(false));
            var list = (lvl?["heroes"] as JsonArray ?? all?["heroes"] as JsonArray ?? new JsonArray()).ToList();
            if (list.Count < 10) throw new Exception("Daftar hero dari situs tidak terbaca.");
            int i = 0;
            foreach (var h in list)
            {
                var hid = h?["hero_id"]?.ToString();
                if (string.IsNullOrEmpty(hid)) continue;
                progress?.Invoke($"Mengunduh statistik {++i}/{list.Count}…");
                try
                {
                    var detail = JsonNode.Parse(await Get($"levels/{level}/heroes/{hid}.json").ConfigureAwait(false));
                    if ((Num(detail?["items"]?["runs"]) ?? 0) < 300) await Get($"heroes/{hid}.json").ConfigureAwait(false);   // too few runs at this level: keep all levels as backup
                }
                catch (HttpRequestException) { await Get($"heroes/{hid}.json").ConfigureAwait(false); }
            }
            var built = Build(files, heroes, level, out var stats);
            if (!stats.StartsWith("ok")) throw new Exception("Format data situs berubah (" + stats + "). Data lama tetap dipakai.");
            if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, true);
            Directory.CreateDirectory(CacheDir);
            foreach (var kv in files) File.WriteAllText(Path.Combine(CacheDir, kv.Key.Replace('/', '_')), kv.Value, new UTF8Encoding(false));
            File.WriteAllText(CoachPaths.StatsData, built, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(CacheDir, "diperbarui.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm") + $" ({LevelName[level]})", new UTF8Encoding(false));
            return "Statistik diperbarui: " + stats.Substring(3);
        }

        // ------------------------------------------------------------------ prompt
        public static string PromptText(string heroId)
        {
            string text;
            try { text = File.Exists(CoachPaths.StatsData) ? File.ReadAllText(CoachPaths.StatsData, Encoding.UTF8).Replace("\r", "") : ""; } catch { return ""; }
            if (text.Length == 0) return "";
            var blocks = Regex.Split(text, @"\n(?=\[(?:HERO [a-z_]+|UMUM)\])");
            var hero = heroId == null ? null : blocks.FirstOrDefault(b => b.StartsWith("[HERO " + heroId + "]"));
            var umum = blocks.FirstOrDefault(b => b.StartsWith("[UMUM]"));
            if (hero == null && umum == null) return "";
            var head = blocks[0].Trim().Split('\n');
            var sb = new StringBuilder("STATISTIK MIDWAYSTATS (win rate pemain, offline):\n");
            foreach (var l in head.Skip(1)) if (l.Trim().Length > 0) sb.Append(l.Trim()).Append('\n');
            if (hero != null) sb.Append(hero.Trim()).Append('\n');
            if (umum != null) sb.Append(umum.Trim()).Append('\n');
            return sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ building
        public static string Build(Dictionary<string, string> files, IEnumerable<(string id, string name)> heroes, int level, out string stats)
        {
            stats = "kosong";
            JsonNode J(string p) { try { return files.TryGetValue(p, out var t) ? JsonNode.Parse(t) : null; } catch { return null; } }
            var allList = (J("heroes.json")?["heroes"] as JsonArray)?.ToList() ?? new List<JsonNode>();
            var lvlRoot = J($"levels/{level}/heroes.json");
            var lvlList = (lvlRoot?["heroes"] as JsonArray)?.ToList() ?? new List<JsonNode>();
            if (allList.Count + lvlList.Count < 10) { stats = "daftar hero tidak terbaca"; return ""; }
            static string Norm(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z]", "");
            var ours = heroes.ToList();
            string OurId(string siteName)
            {
                var n = Norm(siteName);
                var hit = ours.FirstOrDefault(o => Norm(o.name) == n || Norm(o.id) == n);
                if (hit.id != null) return hit.id;
                if (n == "windranger") return ours.FirstOrDefault(o => o.id == "windrunner").id;
                if (n == "timbersaw") return ours.FirstOrDefault(o => o.id == "shredder").id;
                return null;
            }
            var allWr = allList.ToDictionary(h => h?["hero_id"]?.ToString() ?? "", h => Num(h?["win_rate"]) ?? 0);
            var L = new List<string>
            {
                "STATISTIK MIDWAYSTATS (midwaystats.com, dari OpenDota). Dibuat otomatis; tombol Perbarui statistik membuat ulang file ini.",
                $"Data: {LevelName[level]} (difficulty {level}), {Str(lvlRoot?["since"]).Split('T')[0]} s.d. {Str(lvlRoot?["updated"]).Split('T')[0]}.",
                "Cara baca: \"58% (+12, pick 21%)\" = win rate pemain yang memilih ini, selisih poin persen dari rata-rata hero itu (base), dan seberapa sering dipilih. Item/augment/souvenir dihitung dari game 30+ menit, jadi item akhir mahal cenderung terlihat lebih bagus (pemainnya bertahan lama). Pick di bawah 5% = sampel kecil, jangan terlalu dipercaya.",
                ""
            };
            int done = 0;
            foreach (var h in lvlList.Count > 0 ? lvlList : allList)
            {
                var sid = h?["hero_id"]?.ToString();
                var name = Str(h?["name"]);
                var oid = OurId(name);
                if (sid == null || oid == null) continue;
                var d = J($"levels/{level}/heroes/{sid}.json");
                var src = $"{LevelName[level]}";
                if (d == null || (Num(d?["items"]?["runs"]) ?? 0) < 300)
                {
                    var alt = J($"heroes/{sid}.json");
                    if (alt != null) { d = alt; src = "semua difficulty (sampel " + LevelName[level] + " terlalu kecil)"; }
                }
                if (d == null) continue;
                var line = new StringBuilder();
                line.Append($"[HERO {oid}] {name} | {LevelName[level]}: win {Pct(Num(h?["win_rate"]))} dari {Num(h?["runs"]):0} run");
                if (allWr.TryGetValue(sid, out var aw) && aw > 0) line.Append($" | semua difficulty: {Pct(aw)}");
                line.Append($" | detail dari: {src}");
                L.Add(line.ToString());
                var items = d["items"];
                L.Add(Section("Item akhir", items, items?["final"], 0.05, 6, 4));
                L.Add(Section("Antique & komponen antique", items, items?["artifacts"], 0.05, 5, 3));
                var aug = d["augments"];
                L.Add(Section("Augment", aug, aug?["rows"], 0.05, 7, 4, r => Str(r?["name"]) + (r?["attrs"] is JsonArray a && a.Count > 0 ? " [" + Str(a[0]) + "]" : "")));
                var sv = d["souvenirs"];
                L.Add(Section("Souvenir awal", sv, sv?["starting"], 0.03, 6, 4));
                L.Add(SectionBase("Souvenir yang diambil belakangan", Num(sv?["later_win_rate"]), sv?["later"], 0.03, 5, 3));
                var skill = Skills(d["skills"]);
                if (skill.Length > 0) L.Add("Urutan skill paling populer (level 1-15): " + skill);
                L.Add("");
                done++;
            }
            if (done < 10) { stats = "detail hero tidak terbaca"; return ""; }
            var ranked = (lvlList.Count > 0 ? lvlList : allList).OrderByDescending(x => Num(x?["win_rate"]) ?? 0)
                .Select(x => $"{Str(x?["name"])} {Pct(Num(x?["win_rate"]))}").ToList();
            L.Add("[UMUM]");
            L.Add($"Win rate hero di {LevelName[level]} (midwaystats, {Num(lvlRoot?["runs"]):0} run): " + string.Join(", ", ranked));
            stats = $"ok {done} hero ({LevelName[level]})";
            return string.Join("\n", L.Where(x => x != null)) + "\n";
        }

        static string Section(string title, JsonNode group, JsonNode rows, double minPick, int good, int bad, Func<JsonNode, string> label = null)
            => SectionBase(title, Num(group?["win_rate"]), rows, minPick, good, bad, label, Num(group?["runs"]));

        static string SectionBase(string title, double? baseWr, JsonNode rows, double minPick, int good, int bad, Func<JsonNode, string> label = null, double? n = null)
        {
            if (rows is not JsonArray arr || arr.Count == 0 || baseWr == null) return null;
            label ??= r => Str(r?["name"]);
            var list = arr.Where(r => (Num(r?["pick_rate"]) ?? 0) >= minPick && (Num(r?["runs"]) ?? 0) >= 40)
                .Select(r => (r, diff: ((Num(r?["win_rate"]) ?? 0) - baseWr.Value) * 100)).ToList();
            if (list.Count == 0) return null;
            string Fmt((JsonNode r, double diff) x) => $"{label(x.r)} {Pct(Num(x.r?["win_rate"]))} ({(x.diff >= 0 ? "+" : "")}{x.diff:0}, pick {Pct(Num(x.r?["pick_rate"]))})";
            var top = list.Where(x => x.diff > 0).OrderByDescending(x => x.diff).Take(good).Select(Fmt).ToList();
            var low = list.Where(x => x.diff < 0).OrderBy(x => x.diff).Take(bad).Select(Fmt).ToList();
            var head = $"{title} (base {Pct(baseWr)}" + (n != null ? $", {n:0} run" : "") + "): ";
            return head + (top.Count > 0 ? "BAGUS " + string.Join("; ", top) : "BAGUS -") + (low.Count > 0 ? " | KURANG " + string.Join("; ", low) : "");
        }

        static string Skills(JsonNode skills)
        {
            if (skills?["abilities"] is not JsonArray ab || skills["points"] is not JsonArray pts) return "";
            var names = ab.ToDictionary(a => a?["ability_id"]?.ToString() ?? "", a => Str(a?["name"]));
            var seq = new List<string>();
            foreach (var p in pts)
            {
                if (p is not JsonObject o || o.Count == 0) continue;
                var best = o.OrderByDescending(kv => Num(kv.Value) ?? 0).First();
                seq.Add(names.TryGetValue(best.Key, out var n) ? n : best.Key);
            }
            return string.Join(", ", seq.Select((s, i) => $"{i + 1} {s}"));
        }

        static double? Num(JsonNode n)
        {
            if (n == null) return null;
            try { return n.GetValue<double>(); } catch { }
            return double.TryParse(n.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
        }
        static string Str(JsonNode n) { try { return n?.GetValue<string>() ?? ""; } catch { return n?.ToString() ?? ""; } }
        static string Pct(double? v) => v == null ? "?" : (v.Value * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
    }
}
