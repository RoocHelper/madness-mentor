using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MadnessItemHelper
{
    /// <summary>
    /// Offline mode data built from Dota's game files (SteamDatabase/GameTracking-Dota2 on GitHub):
    /// hero ability augments, souvenir augments, NPC options, Eldritch enemies, boss stats.
    /// "Perbarui data game" downloads the files into Mentor Data\data_game\ and rebuilds Mentor Data\data_mode_game.txt;
    /// the coach then reads only that text file, so everything works offline.
    /// </summary>
    public static class GameData
    {
        const string GH = "https://raw.githubusercontent.com/SteamDatabase/GameTracking-Dota2/master/";
        static readonly string[] Files =
        {
            "game/dota_addons/dark_carnival/scripts/npc/npc_items_affixes.txt",
            "game/dota_addons/dark_carnival/scripts/npc/npc_items_souvenir_affixes.txt",
            "game/dota_addons/dark_carnival/scripts/npc/npc_units_custom.txt",
            "game/dota/pak01_dir/scripts/dark_carnival_game_mode_modifiers.vdata",
            "game/dota/pak01_dir/scripts/dark_carnival_game_mode_item_pool.vdata",
            "game/dota/pak01_dir/resource/localization/dark_carnival_game_mode_english.txt",
            "game/dota_addons/dark_carnival/resource/addon_english.txt",
        };

        public static string CacheDir => Path.Combine(CoachPaths.Root, "data_game");

        /// <summary>Downloads the game files (all or nothing) and rebuilds the text. Returns a short status line.</summary>
        public static async Task<string> UpdateAsync(Func<string, string> heroName)
        {
            var tmp = new Dictionary<string, string>();
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("MadnessMentor/2.0");
                foreach (var f in Files)
                {
                    var text = await http.GetStringAsync(GH + f).ConfigureAwait(false);
                    if (text.Length < 500) throw new Exception("File game terlalu kecil: " + Path.GetFileName(f));
                    tmp[Path.GetFileName(f)] = text;
                }
            }
            var built = Build(tmp, heroName, out var stats);
            if (!stats.StartsWith("ok")) throw new Exception("Format file game berubah (" + stats + "). Data lama tetap dipakai.");
            Directory.CreateDirectory(CacheDir);
            foreach (var kv in tmp) File.WriteAllText(Path.Combine(CacheDir, kv.Key), kv.Value, new UTF8Encoding(false));
            File.WriteAllText(CoachPaths.ModeData, built, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(CacheDir, "diperbarui.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm"), new UTF8Encoding(false));
            return "Data game diperbarui: " + stats.Substring(3);
        }

        /// <summary>Rebuilds from the cached files only (no network).</summary>
        public static string RebuildFromCache(Func<string, string> heroName)
        {
            if (!Directory.Exists(CacheDir)) return "Belum ada file game tersimpan.";
            var files = Files.Select(Path.GetFileName).ToDictionary(n => n, n => File.Exists(Path.Combine(CacheDir, n)) ? File.ReadAllText(Path.Combine(CacheDir, n), Encoding.UTF8) : "");
            var built = Build(files, heroName, out var stats);
            if (!stats.StartsWith("ok")) return "Gagal: " + stats;
            File.WriteAllText(CoachPaths.ModeData, built, new UTF8Encoding(false));
            return "Data game dibuat ulang: " + stats.Substring(3);
        }

        public static string LastUpdated()
        {
            try { var p = Path.Combine(CacheDir, "diperbarui.txt"); return File.Exists(p) ? File.ReadAllText(p).Trim() : ""; } catch { return ""; }
        }

        // ------------------------------------------------------------------ reading for the prompt
        /// <summary>The [HERO id] block and the [UMUM] block of data_mode_game.txt.</summary>
        public static string PromptText(string heroId)
        {
            string text;
            try { text = File.Exists(CoachPaths.ModeData) ? File.ReadAllText(CoachPaths.ModeData, Encoding.UTF8).Replace("\r", "") : ""; } catch { return ""; }
            if (text.Length == 0) return "";
            var blocks = Regex.Split(text, @"\n(?=\[(?:HERO [a-z_]+|UMUM)\])");
            var head = blocks[0].Trim();
            var hero = heroId == null ? null : blocks.FirstOrDefault(b => b.StartsWith("[HERO " + heroId + "]"));
            var umum = blocks.FirstOrDefault(b => b.StartsWith("[UMUM]"));
            if (hero == null && umum == null) return "";
            var sb = new StringBuilder("DATA MODE (file game, offline):\n");
            sb.Append(head.Split('\n').Skip(1).FirstOrDefault() ?? "").Append('\n');
            if (hero != null) sb.Append(hero.Trim()).Append('\n');
            if (umum != null) sb.Append(umum.Trim()).Append('\n');
            return sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ building
        static readonly Regex Line = new Regex(@"^\s*""([^""]+)""\s+""((?:[^""\\]|\\.)*)""", RegexOptions.Multiline);

        public static string Build(Dictionary<string, string> f, Func<string, string> heroName, out string stats)
        {
            string F(string n) => f.TryGetValue(n, out var t) ? t ?? "" : "";
            stats = "kosong";
            // hero pools
            var pools = new List<(string id, List<string> sv)>();
            var pool = F("dark_carnival_game_mode_item_pool.vdata");
            var heroStarts = Regex.Matches(pool, @"m_sHeroName\s*=\s*""npc_dota_hero_([a-z_]+)""");
            for (int i = 0; i < heroStarts.Count; i++)
            {
                var start = heroStarts[i].Index;
                var end = i + 1 < heroStarts.Count ? heroStarts[i + 1].Index : pool.Length;
                var blk = pool.Substring(start, end - start);
                var sv = new List<string>();
                foreach (var sect in new[] { "m_Souvenirs", "m_FlexSouvenirPool" })
                {
                    var m = Regex.Match(blk, sect + @"\s*=\s*\{\s*m_vecItemNames\s*=\s*\[(.*?)\]", RegexOptions.Singleline);
                    if (m.Success) sv.AddRange(Regex.Matches(m.Groups[1].Value, @"""([a-z0-9_]+)""").Select(x => x.Groups[1].Value));
                }
                pools.Add((heroStarts[i].Groups[1].Value, sv.Distinct().ToList()));
            }
            if (pools.Count < 10) { stats = "daftar hero tidak terbaca"; return ""; }
            var heroIds = pools.Select(p => p.id).OrderByDescending(x => x.Length).ToList();

            var loc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var raw = new Dictionary<string, string>();
            foreach (var n in new[] { "addon_english.txt", "dark_carnival_game_mode_english.txt" })
                foreach (Match m in Line.Matches(F(n)))
                {
                    if (!loc.ContainsKey(m.Groups[1].Value)) loc[m.Groups[1].Value] = m.Groups[2].Value;
                    if (!raw.ContainsKey(m.Groups[1].Value)) raw[m.Groups[1].Value] = m.Groups[2].Value;
                }
            string SvName(string id) => loc.TryGetValue("DOTA_Tooltip_Ability_" + id, out var n) ? n : Pretty(id.Replace("item_dark_carnival_relic_", ""));
            string HName(string id) { var n = heroName?.Invoke(id); return string.IsNullOrWhiteSpace(n) ? Pretty(id) : n; }

            // hero ability augments
            var affText = F("npc_items_affixes.txt");
            var comments = Comments(affText);
            var aff = Kv.Parse(affText).Get("DOTAAbilities");
            var heroAugs = new Dictionary<string, List<string>>();
            var itemAugs = new List<string>();
            int augCount = 0;
            foreach (var (iid, bodyObj) in aff?.Items ?? new List<(string, object)>())
            {
                if (bodyObj is not Kv body) continue;
                var shortId = iid.Replace("item_dark_carnival_affix_", "");
                var label = comments.TryGetValue(iid, out var c) ? c : Pretty(shortId);
                label = Regex.Replace(label, " Dc Abilitycooldown Abilitymanacost$", " - Cooldown/Mana");
                if ((body.Str("AffixPool") ?? "") == "Eldritch" || shortId.StartsWith("eldritch_")) continue;
                var flat = new List<string>();
                foreach (var (k, v) in body.Get("AbilityValues")?.Items ?? new List<(string, object)>())
                {
                    if (v is Kv inner) { foreach (var (kk, vv) in inner.Items) if (vv is string s) flat.Add(kk + " " + Vals(s)); }
                    else if (v is string s2) flat.Add(k + " " + Vals(s2));
                }
                var text = string.Join(", ", flat);
                var hid = heroIds.FirstOrDefault(h => shortId.StartsWith(h + "_"));
                if (hid != null)
                {
                    var hn = HName(hid);
                    if (label.StartsWith(hn + " ")) label = label.Substring(hn.Length + 1);
                    if (!heroAugs.TryGetValue(hid, out var list)) heroAugs[hid] = list = new List<string>();
                    list.Add(label + ": " + (text.Length > 0 ? text : "-"));
                    augCount++;
                }
                else itemAugs.Add(label + ": " + (text.Length > 0 ? text : "-"));
            }
            if (augCount < 100) { stats = "augment hero tidak terbaca"; return ""; }

            // souvenir augments
            var svText = F("npc_items_souvenir_affixes.txt");
            var svComments = Comments(svText);
            var svAugs = new Dictionary<string, List<string>>();
            foreach (var (iid, bodyObj) in Kv.Parse(svText).Get("DOTAAbilities")?.Items ?? new List<(string, object)>())
            {
                if (bodyObj is not Kv body) continue;
                foreach (var (relic, innerObj) in body.Get("AbilityValues")?.Items ?? new List<(string, object)>())
                {
                    if (!relic.StartsWith("item_dark_carnival_relic_") || innerObj is not Kv inner) continue;
                    var label = svComments.TryGetValue(iid, out var c) ? c : iid;
                    var dash = label.IndexOf(" - ", StringComparison.Ordinal);
                    if (dash >= 0) label = label.Substring(dash + 3);
                    var st = string.Join(", ", inner.Items.Where(x => x.Item2 is string).Select(x => x.Item1 + " " + RareLeg((string)x.Item2)));
                    if (!svAugs.TryGetValue(relic, out var list)) svAugs[relic] = list = new List<string>();
                    list.Add($"{label} ({st})");
                }
            }

            // NPC options
            const string P = "npc_dota_dark_carnival_funhouse_event_npc_";
            var npcLines = new List<string>();
            foreach (var kv in raw.Where(k => k.Key.StartsWith(P) && k.Key.EndsWith(":n")).OrderBy(k => k.Value))
            {
                var bas = kv.Key.Substring(P.Length, kv.Key.Length - P.Length - 2);
                var opts = new List<string>();
                foreach (var o in raw)
                {
                    if (!o.Key.StartsWith(P + bas + "_") || !o.Key.EndsWith("_description", StringComparison.OrdinalIgnoreCase) || o.Key.Contains("event_body")) continue;
                    var opt = o.Key.Substring(P.Length + bas.Length + 1, o.Key.Length - P.Length - bas.Length - 1 - "_description".Length);
                    if (Regex.IsMatch(opt, "_(str|agi|int)_(str|agi|int)$") || opt.EndsWith("_")) continue;
                    var title = Clean(raw.TryGetValue(P + bas + "_" + opt, out var t) ? t : opt.Replace('_', ' '));
                    var desc = Clean(Regex.Replace(o.Value, @"\{[ds]:[a-z_0-9]+\}", "X"));
                    var line = title + " = " + desc;
                    if (!opts.Contains(line)) opts.Add(line);
                }
                if (opts.Count > 0) npcLines.Add(kv.Value + ": " + string.Join("; ", opts));
            }

            // Eldritch augment penalties, tarot cards
            var mods = F("dark_carnival_game_mode_modifiers.vdata").Replace("\r", "");
            var eld = new List<string>();
            foreach (Match m in Regex.Matches(mods, @"\n\t(eldritch_augment_[a-z_]+) = \n\t\{(.*?)\n\t\}", RegexOptions.Singleline))
            {
                var vals = Regex.Matches(m.Groups[2].Value, @"(MODIFIER_PROPERTY_[A-Z_]+|EDarkCarnivalGameModeAttribute_[A-Za-z]+) = ([-\d.]+)")
                    .Select(x => x.Groups[1].Value.Replace("MODIFIER_PROPERTY_", "").Replace("EDarkCarnivalGameModeAttribute_", "").ToLowerInvariant() + " " + Vals(x.Groups[2].Value));
                eld.Add(m.Groups[1].Value.Replace("eldritch_augment_", "").Replace('_', ' ') + ": " + string.Join(", ", vals));
            }
            var tarot = new List<string>();
            foreach (Match m in Regex.Matches(mods, @"\n\t(the_[a-z_]+|strength|death|temperance|justice|judgement|wheel_of_fortune) = \n\t\{(.*?)\n\t\}", RegexOptions.Singleline))
            {
                var key = m.Groups[1].Value;
                if (!loc.TryGetValue("DarkCarnival_Tarot_" + key, out var nm)) continue;
                var vals = new Dictionary<string, string>();
                foreach (Match v in Regex.Matches(m.Groups[2].Value, @"(?:EDarkCarnivalGameModeAttribute_|MODIFIER_PROPERTY_)?([A-Za-z_]+) = ([-\d.]+)"))
                    vals[v.Groups[1].Value] = v.Groups[2].Value;
                var ds = loc.TryGetValue("DarkCarnival_Tarot_" + key + "_Description", out var d) ? d : "";
                ds = Regex.Replace(ds, @"\{d:([A-Za-z_]+)\}", x => vals.TryGetValue(x.Groups[1].Value, out var vv) ? Vals(vv) : "?");
                tarot.Add(nm + ": " + Clean(ds));
            }

            // boss stats
            var units = Kv.Parse(F("npc_units_custom.txt")).Get("DOTAUnits");
            var bossLines = new List<string>();
            foreach (var (uid, nm) in Bosses)
                if (units?.Get(uid) is Kv b)
                    bossLines.Add($"{nm}: HP dasar {b.Str("StatusHealth") ?? "?"}, armor {b.Str("ArmorPhysical") ?? "?"}, magic resist {b.Str("MagicalResistance") ?? "?"}%");

            // write
            var L = new List<string>
            {
                "DATA MODE DARI FILE GAME (SteamDatabase/GameTracking-Dota2). Dibuat otomatis oleh Madness Mentor; tombol Perbarui data game membuat ulang file ini.",
                "Augment skill: angka a/b/c/d = level augment 1/2/3/4 (Common sekitar level 1-2, Uncommon 2-3, Rare 3-4, Legendary 4+). Augment souvenir hanya Rare/Legendary: angka x/y = Rare/Legendary.",
                ""
            };
            foreach (var (id, sv) in pools.OrderBy(p => HName(p.id)))
            {
                L.Add($"[HERO {id}] {HName(id)}");
                if (heroAugs.TryGetValue(id, out var ha)) L.Add("Augment skill: " + string.Join(" | ", ha));
                var svl = sv.Where(svAugs.ContainsKey).Select(s => SvName(s) + ": " + string.Join("; ", svAugs[s])).ToList();
                if (svl.Count > 0) L.Add("Augment souvenir: " + string.Join(" | ", svl));
                L.Add("");
            }
            L.Add("[UMUM]");
            if (npcLines.Count > 0) L.Add("Opsi NPC (efek dari file game): " + string.Join(" | ", npcLines));
            if (bossLines.Count > 0) L.Add("Boss (stat dasar sebelum skala difficulty): " + string.Join(" | ", bossLines));
            L.Add("Musuh Eldritch: " + string.Join(" | ", Elite.Select(e => e.Key + ": " + e.Value)));
            if (eld.Count > 0) L.Add("Kutukan augment Eldritch (per level): " + string.Join(" | ", eld));
            if (tarot.Count > 0) L.Add("Kartu tarot: " + string.Join(" | ", tarot));
            if (itemAugs.Count > 0) L.Add("Augment item umum: " + string.Join(" | ", itemAugs));
            stats = $"ok {pools.Count} hero, {augCount} augment skill, {svAugs.Count} souvenir, {npcLines.Count} NPC";
            return string.Join("\n", L) + "\n";
        }

        static readonly (string, string)[] Bosses =
        {
            ("npc_dota_boss_cogliacci", "Cogliacci (final)"), ("npc_dota_boss_aghanim", "Aghanim (boss rahasia)"),
            ("npc_dota_axe_automaton", "Axe automaton"), ("npc_dota_lich_automaton", "Lich"), ("npc_dota_sven_automaton", "Sven"),
            ("npc_dota_morphling_automaton", "Morphling"), ("npc_dota_tidehunter_automaton", "Tidehunter"),
            ("npc_dota_pugna_automaton", "Pugna"), ("npc_dota_life_stealer_automaton", "Lifestealer (per kembaran)"),
            ("npc_dota_cogliacci_box_clown", "Jerk-in-the-box (kotak Cogliacci)"),
        };

        static readonly KeyValuePair<string, string>[] Elite =
        {
            new("Deadly", "+25% damage"),
            new("Quick", "+35% move speed, tidak bisa di-slow, tembus unit"),
            new("Shock", "melepas petir di sekitar (radius 450, 140 damage + stun 0.35s), saat mati meledak listrik dan memperlambat"),
            new("Burning", "meninggalkan kolam api 6 detik dan aura panas 350; jangan berdiri di jejak api"),
            new("Freezing", "serangan memperlambat 25% gerak/50 attack speed dan -50% heal; saat mati membekukan area 500 (stun 1s, tidak bisa heal 10s)"),
            new("Meteoric", "tiap 10s memanggil meteor (channel 2.5s, radius 275, stun 1s); keluar dari lingkaran"),
            new("Flickering", "blink 450 saat didekati (tiap 8s)"),
            new("Bulwark", "kebal 75% damage fisik dari DEPAN; pukul dari samping/belakang atau pakai magic"),
            new("Shell", "barrier 50% HP dan memantulkan spell tiap 10s (1.2s); tunggu pantulan habis baru cast"),
            new("Swarm", "memunculkan hingga 6 kloning kecil tiap 5s; bunuh cepat atau tinggalkan"),
            new("Disabling (Puppet King+)", "gelombang tiap 4s: silence + mute + break 3s; hindari garisnya"),
            new("Frenzied (Puppet King+)", "aura 600: musuh sekitar +60 attack speed, +20% gerak, 30% lifesteal; bunuh duluan"),
            new("Reviving (Puppet King+)", "hidup lagi setelah 3s dengan 8+ tengkorak; siapkan damage area"),
            new("Decaying (Puppet King+)", "aura 600 menyedot strength 3/detik (sampai 60%); jangan lama di dekatnya"),
            new("Glimmering (Puppet King+)", "invisible 3s tiap 8s; dust/true sight membantu"),
            new("Clumsy (Puppet King+)", "melempar jaring tiap 4s (root 2s, radius 200, jeda 1.5s); terus bergerak"),
            new("Explosive (Puppet King+)", "serangan splash 50%; saat mati meledak 400 radius (40% damage) setelah 1.5s; menjauh"),
            new("Drunk (Puppet King+)", "+50% move speed dan 40% evasion; pakai true strike/magic"),
            new("Petrifying (Puppet King+)", "menatapnya 1.5s membuatmu jadi batu 3s (+30% damage fisik diterima); berbalik badan saat ia menatap"),
            new("Unstable (Puppet King+)", "menempelkan bom (sumbu 5.5s, radius 300, 200% damage + stun 2.5s); menjauh dari teman saat kena"),
        };

        static Dictionary<string, string> Comments(string text)
        {
            var d = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(text.Replace("\r", ""), @"// DC Affix - (.+?)\s*\n\s*//=+\s*\n\s*""(item_[a-z0-9_]+)"""))
                d[m.Groups[2].Value] = m.Groups[1].Value.Trim();
            return d;
        }

        static string Pretty(string id) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('_', ' '));

        static string Vals(string v) => string.Join("/", v.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p =>
            double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                ? (d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : Math.Round(d, 2).ToString(CultureInfo.InvariantCulture))
                : p));

        static string RareLeg(string v)
        {
            var parts = Vals(v).Split('/');
            return parts.Length == 4 && parts[0] == "0" && parts[1] == "0" ? parts[2] + "/" + parts[3] : string.Join("/", parts);
        }

        static string Clean(string s)
        {
            s = Regex.Replace(s ?? "", @"<br\s*/?>", "; ");
            s = Regex.Replace(s, "<[^>]+>", "").Replace("{s:boost_icon}", "");
            return Regex.Replace(s, @"\s+", " ").Trim(' ', ';');
        }

        /// <summary>Minimal ordered KeyValues1 tree.</summary>
        sealed class Kv
        {
            public readonly List<(string, object)> Items = new();
            public Kv Get(string key) => Items.FirstOrDefault(x => string.Equals(x.Item1, key, StringComparison.OrdinalIgnoreCase)).Item2 as Kv;
            public string Str(string key) => Items.FirstOrDefault(x => string.Equals(x.Item1, key, StringComparison.OrdinalIgnoreCase)).Item2 as string;

            static readonly Regex Tok = new Regex(@"//[^\n]*|""((?:[^""\\]|\\.)*)""|([{}])", RegexOptions.Compiled);

            public static Kv Parse(string text)
            {
                var toks = new List<string>();   // "{" "}" or "\u0001value"
                foreach (Match m in Tok.Matches(text ?? ""))
                {
                    if (m.Value.StartsWith("//")) continue;
                    toks.Add(m.Groups[2].Success ? m.Groups[2].Value : "\u0001" + m.Groups[1].Value);
                }
                int pos = 0;
                Kv Block()
                {
                    var d = new Kv();
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    while (pos < toks.Count)
                    {
                        var t = toks[pos];
                        if (t == "}") { pos++; return d; }
                        if (t == "{") { pos++; continue; }
                        var key = t.Substring(1); pos++;
                        if (pos >= toks.Count) break;
                        var v = toks[pos];
                        object val;
                        if (v == "{") { pos++; val = Block(); }
                        else if (v == "}") continue;
                        else { val = v.Substring(1); pos++; }
                        if (seen.Add(key)) d.Items.Add((key, val));
                    }
                    return d;
                }
                return Block();
            }
        }
    }
}
