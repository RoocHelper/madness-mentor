using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MadnessItemHelper
{
    /// <summary>
    /// Self-update from GitHub Releases (portable: the exe replaces itself).
    /// A release must hold MadnessMentor.exe and MadnessMentor.exe.sha256; the download is only used when its SHA-256 matches.
    /// The running exe is renamed to MadnessMentor.exe.old (allowed on Windows), the new one takes its place and is started with --updated.
    /// </summary>
    public static class Updater
    {
        public const string Owner = "RoocHelper";
        public const string Repo = "madness-mentor";
        public static string ReleasesPage => $"https://github.com/{Owner}/{Repo}/releases";

        public sealed class Info
        {
            public string Version, Notes, ExeUrl, ShaUrl, PageUrl;
            public long Size;
        }

        public static Version Current => typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0);

        static HttpClient Http()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("MadnessMentor/" + Current.ToString(3));
            return h;
        }

        /// <summary>Latest release, or null when the app is already up to date.</summary>
        public static async Task<Info> CheckAsync()
        {
            using var http = Http();
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            var json = JsonNode.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Owner}/{Repo}/releases/latest").ConfigureAwait(false));
            var tag = json?["tag_name"]?.ToString()?.TrimStart('v', 'V') ?? "";
            if (!System.Version.TryParse(tag, out var latest)) throw new Exception("Bad release tag: " + tag);
            if (latest <= new Version(Current.Major, Current.Minor, Math.Max(0, Current.Build))) return null;
            var assets = json?["assets"] as JsonArray ?? new JsonArray();
            JsonNode Asset(string name) => assets.FirstOrDefault(a => string.Equals(a?["name"]?.ToString(), name, StringComparison.OrdinalIgnoreCase));
            var exe = Asset("MadnessMentor.exe");
            var sha = Asset("MadnessMentor.exe.sha256");
            if (exe == null || sha == null) throw new Exception("Release " + tag + " has no MadnessMentor.exe / .sha256");
            return new Info
            {
                Version = latest.ToString(3),
                Notes = json?["body"]?.ToString() ?? "",
                ExeUrl = exe["browser_download_url"]?.ToString(),
                ShaUrl = sha["browser_download_url"]?.ToString(),
                Size = exe["size"]?.GetValue<long>() ?? 0,
                PageUrl = json?["html_url"]?.ToString() ?? ReleasesPage,
            };
        }

        /// <summary>Downloads, verifies and swaps the exe. Returns the path of the new exe (start it, then close this app).</summary>
        public static async Task<string> DownloadAndSwapAsync(Info info, Action<int> percent)
        {
            var exe = Environment.ProcessPath ?? throw new Exception("Exe path unknown");
            var dir = Path.GetDirectoryName(exe)!;
            var tmp = Path.Combine(dir, "MadnessMentor.exe.download");
            using var http = Http();
            var shaText = (await http.GetStringAsync(info.ShaUrl).ConfigureAwait(false)).Trim();
            var expected = shaText.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() ?? "";
            if (expected.Length != 64) throw new Exception("Bad checksum file");

            using (var resp = await http.GetAsync(info.ExeUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? info.Size;
                await using var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                await using var dst = File.Create(tmp);
                var buf = new byte[81920]; long done = 0; int read, last = -1;
                while ((read = await src.ReadAsync(buf).ConfigureAwait(false)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(false);
                    done += read;
                    var p = total > 0 ? (int)(done * 100 / total) : 0;
                    if (p != last) { last = p; percent?.Invoke(p); }
                }
            }
            string actual;
            using (var f = File.OpenRead(tmp)) actual = Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
            if (actual != expected) { try { File.Delete(tmp); } catch { } throw new Exception("SHA-256 mismatch, download discarded"); }

            var old = exe + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(tmp, exe); }
            catch { File.Move(old, exe); throw; }
            return exe;
        }

        public static void StartNew(string exe) =>
            Process.Start(new ProcessStartInfo(exe, "--updated") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! });

        /// <summary>Removes the previous exe and an unfinished download (called at start).</summary>
        public static void CleanupOld()
        {
            try
            {
                var exe = Environment.ProcessPath;
                if (exe == null) return;
                foreach (var p in new[] { exe + ".old", Path.Combine(Path.GetDirectoryName(exe)!, "MadnessMentor.exe.download") })
                    if (File.Exists(p)) { try { File.Delete(p); } catch { } }
            }
            catch { }
        }
    }
}
