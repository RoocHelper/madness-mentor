using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MadnessItemHelper
{
    /// <summary>
    /// Data for the offline "Panduan / Guide" page (no AI needed): everything comes from the offline files in Mentor Data.
    /// The page (ui/guide.js) does the parsing and ranking; this only collects the raw pieces for one hero.
    /// </summary>
    public static class Guide
    {
        public static JsonObject Data(string heroId, string heroName, int level)
        {
            var o = new JsonObject { ["hero"] = heroId, ["name"] = heroName, ["level"] = level };
            if (string.IsNullOrEmpty(heroId)) return o;

            // video statistics (one line per hero)
            var key = (heroName ?? "").Trim().ToUpperInvariant();
            var video = Lines(CoachPaths.HeroStats).FirstOrDefault(l => key.Length > 0 && l.StartsWith(key + " ("));
            o["video"] = video ?? "";

            // game files: hero augments + souvenir augments + general NPC effects / Eldritch enemies / bosses
            var mode = Text(CoachPaths.ModeData).Replace("\r", "");
            var blocks = Regex.Split(mode, @"\n(?=\[(?:HERO [a-z_]+|UMUM)\])");
            var hb = blocks.FirstOrDefault(b => b.StartsWith("[HERO " + heroId + "]")) ?? "";
            var ub = blocks.FirstOrDefault(b => b.StartsWith("[UMUM]")) ?? "";
            string Line(string block, string prefix) => block.Split('\n').FirstOrDefault(l => l.StartsWith(prefix))?.Substring(prefix.Length).Trim() ?? "";
            o["aug_skill"] = Line(hb, "Augment skill:");
            o["aug_souvenir"] = Line(hb, "Augment souvenir:");
            o["npc_fx"] = Line(ub, "Opsi NPC (efek dari file game):");
            o["eldritch"] = Line(ub, "Musuh Eldritch:");
            o["bosses"] = Line(ub, "Boss (stat dasar sebelum skala difficulty):");

            // midwaystats (cached JSON from the "Update statistics" button)
            try
            {
                var dir = StatsData.CacheDir;
                var listFile = Path.Combine(dir, $"levels_{level}_heroes.json");
                if (File.Exists(listFile) && JsonNode.Parse(File.ReadAllText(listFile)) is JsonObject list && list["heroes"] is JsonArray arr)
                {
                    o["ms_list"] = JsonNode.Parse(arr.ToJsonString());
                    o["ms_updated"] = list["updated"]?.ToString();
                    static string N(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z]", "");
                    var nk = N(heroName);
                    var hit = arr.FirstOrDefault(h => N(h?["name"]?.ToString()) == nk
                        || (nk == "windrunner" && N(h?["name"]?.ToString()) == "windranger")
                        || (nk == "shredder" && N(h?["name"]?.ToString()) == "timbersaw"));
                    var sid = hit?["hero_id"]?.ToString();
                    if (sid != null)
                    {
                        var lvlFile = Path.Combine(dir, $"levels_{level}_heroes_{sid}.json");
                        var allFile = Path.Combine(dir, $"heroes_{sid}.json");
                        JsonNode d = File.Exists(lvlFile) ? JsonNode.Parse(File.ReadAllText(lvlFile)) : null;
                        var src = "level";
                        double runs = 0; try { runs = d?["items"]?["runs"]?.GetValue<double>() ?? 0; } catch { }
                        if ((d == null || runs < 300) && File.Exists(allFile)) { d = JsonNode.Parse(File.ReadAllText(allFile)); src = "all"; }
                        if (d != null) { Strip(d); o["ms"] = d; o["ms_src"] = src; }
                    }
                }
            }
            catch { }
            return o;
        }

        /// <summary>Drops image URLs and lore text (not shown) to keep the message small.</summary>
        static void Strip(JsonNode n)
        {
            if (n is JsonObject obj)
            {
                foreach (var k in new[] { "img", "lore" }) obj.Remove(k);
                foreach (var kv in obj.ToList()) Strip(kv.Value);
            }
            else if (n is JsonArray a) foreach (var x in a) Strip(x);
        }

        static string Text(string path) { try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : ""; } catch { return ""; } }
        static string[] Lines(string path) => Text(path).Replace("\r", "").Split('\n');
    }
}
