using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SteamDatabase.ValvePak;

namespace MadnessItemHelper
{
    /// <summary>
    /// Extracts hero and item icons from the player's own Dota 2 install (pak01_dir.vpk) into a local cache.
    /// Base-game icons that cannot be read are fetched from Valve's public CDN as a fallback.
    /// </summary>
    public static class IconCache
    {
        public static string Dir => Path.Combine(AppSettings.DataDir, "icons");
        static string StampFile => Path.Combine(Dir, "stamp.txt");
        static string LogFile => Path.Combine(Dir, "icons_log.txt");
        const string Cdn = "https://cdn.cloudflare.steamstatic.com/apps/dota2/images/dota_react/";

        public sealed class Result
        {
            public string Version;
            public int Ok, FromCdn, Missing, Total;
            public string Message;
        }

        /// <summary>Extracts icons for items added by a game-data update (id → texture name). Only missing files are extracted.</summary>
        public static Task<int> BuildExtraAsync(string dotaPath, Dictionary<string, string> textures) => Task.Run(() =>
        {
            Directory.CreateDirectory(Path.Combine(Dir, "items"));
            var todo = textures.Where(kv => SafeId(kv.Key) && !File.Exists(Path.Combine(Dir, "items", kv.Key + ".png"))).ToList();
            if (todo.Count == 0 || !DotaLocator.IsDota(dotaPath)) return 0;
            var vpk = Path.Combine(dotaPath, "game", "dota", "pak01_dir.vpk");
            if (!File.Exists(vpk)) return 0;
            int n = 0;
            using var pkg = new Package();
            pkg.Read(vpk);
            foreach (var (id, texRaw) in todo)
            {
                var tex = Regex.Replace(texRaw ?? "", "^item_", "");
                var bare = Regex.Replace(id, "^item_", "");
                foreach (var c in new[] { tex, bare, Regex.Replace(bare, "^dc_", "") }.Where(x => x.Length > 0).Distinct())
                {
                    if (!Regex.IsMatch(c, "^[a-z0-9_/]+$")) continue;
                    var entry = pkg.FindEntry($"panorama/images/items/{c}_png.vtex_c") ?? pkg.FindEntry($"panorama/images/items/dark_carnival_game_mode/{c}_png.vtex_c");
                    if (entry == null) continue;
                    try
                    {
                        pkg.ReadEntry(entry, out byte[] bytes);
                        File.WriteAllBytes(Path.Combine(Dir, "items", id + ".png"), TextureDecoder.ToPng(bytes));
                        n++;
                        break;
                    }
                    catch { }
                }
            }
            return n;
        });

        static Dictionary<string, Dictionary<string, string>> LoadManifest()
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icons.json");
            using var doc = JsonDocument.Parse(s);
            var outp = new Dictionary<string, Dictionary<string, string>>();
            foreach (var kind in new[] { "items", "heroes" })
            {
                var d = new Dictionary<string, string>();
                if (doc.RootElement.TryGetProperty(kind, out var el))
                    foreach (var p in el.EnumerateObject()) d[p.Name] = p.Value.GetString();
                outp[kind] = d;
            }
            return outp;
        }

        static bool SafeId(string id) => Regex.IsMatch(id ?? "", "^[a-z0-9_]+$");

        public static Task<Result> BuildAsync(string dotaPath, bool force) => Task.Run(() => Build(dotaPath, force));

        static Result Build(string dotaPath, bool force)
        {
            Directory.CreateDirectory(Dir);
            var manifest = LoadManifest();
            int total = manifest.Values.Sum(d => d.Count);
            string vpk = DotaLocator.IsDota(dotaPath) ? Path.Combine(dotaPath, "game", "dota", "pak01_dir.vpk") : null;
            bool hasVpk = vpk != null && File.Exists(vpk);
            string stamp = (hasVpk ? File.GetLastWriteTimeUtc(vpk).Ticks.ToString() : "nodota") + "-" + total + "-v3";

            if (!force && File.Exists(StampFile) && File.ReadAllText(StampFile).Trim() == stamp)
            {
                int have = manifest.Sum(kv => kv.Value.Keys.Count(id => File.Exists(Path.Combine(Dir, kv.Key, id + ".png"))));
                if (have > 0)
                    return new Result { Version = stamp, Ok = have, Total = total, Missing = total - have, Message = $"{have} dari {total} ikon siap (cache)." };
            }

            var log = new StringBuilder();
            log.AppendLine("Madness Item Helper icon extraction " + DateTime.Now.ToString("s"));
            log.AppendLine("VPK: " + (hasVpk ? vpk : "tidak ditemukan"));
            int ok = 0, cdn = 0;
            var missing = new List<(string kind, string id, string path)>();

            Package pkg = null;
            if (hasVpk)
            {
                try { pkg = new Package(); pkg.Read(vpk); }
                catch (Exception ex) { log.AppendLine("Gagal membuka VPK: " + ex.Message); pkg?.Dispose(); pkg = null; }
            }

            foreach (var (kind, entries) in manifest)
            {
                Directory.CreateDirectory(Path.Combine(Dir, kind));
                foreach (var (id, path) in entries)
                {
                    if (!SafeId(id)) continue;
                    var target = Path.Combine(Dir, kind, id + ".png");
                    bool done = false;
                    if (pkg != null)
                    {
                        try
                        {
                            var entry = pkg.FindEntry(path);
                            if (entry != null)
                            {
                                pkg.ReadEntry(entry, out byte[] bytes);
                                File.WriteAllBytes(target, TextureDecoder.ToPng(bytes));
                                ok++; done = true;
                            }
                            else log.AppendLine($"tidak ada di VPK: {path}");
                        }
                        catch (Exception ex) { log.AppendLine($"gagal decode {path}: {ex.Message}"); }
                    }
                    if (!done) missing.Add((kind, id, path));
                }
            }
            pkg?.Dispose();

            // Fallback: Valve CDN for base-game items and heroes only (Midway-specific icons only exist in the game files).
            if (missing.Count > 0)
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                foreach (var (kind, id, path) in missing.ToList())
                {
                    string url = null;
                    if (kind == "heroes") url = Cdn + "heroes/" + id + ".png";
                    else
                    {
                        var m = Regex.Match(path, @"^panorama/images/items/([a-z0-9_]+)_png\.vtex_c$");
                        if (m.Success) url = Cdn + "items/" + m.Groups[1].Value + ".png";
                    }
                    if (url == null) continue;
                    try
                    {
                        var bytes = http.GetByteArrayAsync(url).GetAwaiter().GetResult();
                        if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50)
                        {
                            File.WriteAllBytes(Path.Combine(Dir, kind, id + ".png"), bytes);
                            cdn++; missing.Remove((kind, id, path));
                            log.AppendLine($"CDN: {kind}/{id}");
                        }
                    }
                    catch (Exception ex) { log.AppendLine($"CDN gagal {url}: {ex.Message}"); }
                }
            }

            foreach (var m in missing) log.AppendLine($"HILANG: {m.kind}/{m.id} ({m.path})");
            log.AppendLine($"Selesai: {ok} dari file game, {cdn} dari CDN, {missing.Count} hilang, total {total}.");
            try { File.WriteAllText(LogFile, log.ToString()); } catch { }
            if (ok + cdn > 0) try { File.WriteAllText(StampFile, stamp); } catch { }

            string msg = hasVpk
                ? $"{ok + cdn} dari {total} ikon siap ({ok} dari file Dota{(cdn > 0 ? ", " + cdn + " dari CDN" : "")}{(missing.Count > 0 ? ", " + missing.Count + " tidak ditemukan" : "")})."
                : $"Folder Dota tidak ditemukan — {cdn} ikon dari CDN. Pilih folder Dota di Pengaturan untuk ikon Midway.";
            return new Result { Version = stamp + "-" + DateTime.UtcNow.Ticks, Ok = ok, FromCdn = cdn, Missing = missing.Count, Total = total, Message = msg };
        }
    }
}
