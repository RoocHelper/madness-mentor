using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace MadnessItemHelper
{
    public class AppSettings
    {
        public string DotaPath { get; set; }
        public string Token { get; set; }
        public int Port { get; set; } = 3012;
        public int OverlayX { get; set; } = int.MinValue;
        public int OverlayY { get; set; } = int.MinValue;
        public string BuildsDefaultHash { get; set; }
        public bool OverlayManual { get; set; }
        public int OverlayW { get; set; }
        public int OverlayH { get; set; }
        public int OverlayOpacity { get; set; } = 100;
        public string ThemeCaption { get; set; } = "#121019";
        public string ThemeText { get; set; } = "#ECE8F2";
        public bool ThemeLight { get; set; }
        public string ShellRefreshed { get; set; }
        public bool OverlayOpen { get; set; } = true;

        static string _dataDir;
        /// <summary>Portable: everything lives next to the exe in "Mentor Data\app" (falls back to %LOCALAPPDATA% if that folder is read-only).</summary>
        public static string DataDir => _dataDir ??= ResolveDataDir();

        static string ResolveDataDir()
        {
            var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MadnessMentor");
            var portable = Path.Combine(AppContext.BaseDirectory, "Mentor Data", "app");
            try
            {
                Directory.CreateDirectory(portable);
                var probe = Path.Combine(portable, ".tulis");
                File.WriteAllText(probe, "ok"); File.Delete(probe);
                // first portable start: take over the settings of the older installed version (same GSI token, Dota folder, theme)
                var oldSettings = Path.Combine(old, "settings.json");
                var newSettings = Path.Combine(portable, "settings.json");
                if (!File.Exists(newSettings) && File.Exists(oldSettings)) File.Copy(oldSettings, newSettings);
                return portable;
            }
            catch { return old; }
        }
        static string FilePath => Path.Combine(DataDir, "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }

    /// <summary>Finds the Dota 2 install through Steam's registry key and library list.</summary>
    public static class DotaLocator
    {
        public static bool IsDota(string p) =>
            !string.IsNullOrEmpty(p) && Directory.Exists(Path.Combine(p, "game", "dota"));

        public static string Find()
        {
            var roots = new List<string>();
            void AddReg(string key, string name)
            {
                try { if (Registry.GetValue(key, name, null) is string s && s.Length > 0) roots.Add(s.Replace('/', '\\')); } catch { }
            }
            AddReg(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath");
            AddReg(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            AddReg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath");
            roots.Add(@"C:\Program Files (x86)\Steam");
            roots.Add(@"C:\Program Files\Steam");

            var libs = new List<string>();
            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                libs.Add(root);
                try
                {
                    var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(vdf))
                        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                            libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                }
                catch { }
            }
            foreach (var lib in libs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var p = Path.Combine(lib, "steamapps", "common", "dota 2 beta");
                if (IsDota(p)) return p;
            }
            return null;
        }

        /// <summary>Accepts the folder a user picked (dota 2 beta, game, game\dota, or a library) and returns the dota 2 beta root.</summary>
        public static string Normalize(string picked)
        {
            if (string.IsNullOrEmpty(picked)) return null;
            var candidates = new List<string> { picked, Path.Combine(picked, "dota 2 beta"), Path.Combine(picked, "steamapps", "common", "dota 2 beta") };
            var d = new DirectoryInfo(picked);
            for (int i = 0; i < 3 && d?.Parent != null; i++) { d = d.Parent; candidates.Add(d.FullName); }
            return candidates.FirstOrDefault(IsDota);
        }
    }

    public static class GsiInstaller
    {
        public static string CfgPath(string dota) =>
            Path.Combine(dota, "game", "dota", "cfg", "gamestate_integration", "gamestate_integration_midwaycoach.cfg");

        public static bool IsInstalled(string dota) => DotaLocator.IsDota(dota) && File.Exists(CfgPath(dota));

        public static void Install(string dota, int port, string token)
        {
            var path = CfgPath(dota);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var cfg = new StringBuilder();
            cfg.AppendLine("\"Madness Mentor\"");
            cfg.AppendLine("{");
            cfg.AppendLine($"    \"uri\"           \"http://127.0.0.1:{port}/\"");
            cfg.AppendLine("    \"timeout\"       \"5.0\"");
            cfg.AppendLine("    \"buffer\"        \"0.1\"");
            cfg.AppendLine("    \"throttle\"      \"0.5\"");
            cfg.AppendLine("    \"heartbeat\"     \"10.0\"");
            cfg.AppendLine("    \"auth\"");
            cfg.AppendLine("    {");
            cfg.AppendLine($"        \"token\"     \"{token}\"");
            cfg.AppendLine("    }");
            cfg.AppendLine("    \"data\"");
            cfg.AppendLine("    {");
            foreach (var k in new[] { "provider", "map", "player", "hero", "abilities", "items", "events" })
                cfg.AppendLine($"        \"{k}\" \"1\"");
            cfg.AppendLine("    }");
            cfg.AppendLine("}");
            File.WriteAllText(path, cfg.ToString());
        }

        public static void Remove(string dota)
        {
            var p = CfgPath(dota);
            if (File.Exists(p)) File.Delete(p);
        }
    }

    /// <summary>Minimal loopback HTTP receiver for Dota 2 Game State Integration POSTs.</summary>
    public sealed class GsiServer : IDisposable
    {
        TcpListener _listener;
        volatile bool _running;
        string _token;
        public event Action<string> Received;
        public int Port { get; private set; }
        public DateTime LastPost = DateTime.MinValue, LastAccepted = DateTime.MinValue, LastWrongToken = DateTime.MinValue;

        public bool Start(int port, string token)
        {
            _token = token;
            Port = port;
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, port);
                _listener.Start();
            }
            catch { return false; }
            _running = true;
            new Thread(AcceptLoop) { IsBackground = true, Name = "GSI" }.Start();
            return true;
        }

        void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => Handle(client));
                }
                catch { if (!_running) break; }
            }
        }

        static int IndexOf(byte[] buf, int len, byte[] pat)
        {
            for (int i = 0; i + pat.Length <= len; i++)
            {
                int j = 0;
                while (j < pat.Length && buf[i + j] == pat[j]) j++;
                if (j == pat.Length) return i;
            }
            return -1;
        }

        void Handle(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 5000;
                    var s = client.GetStream();
                    var buf = new MemoryStream();
                    var chunk = new byte[8192];
                    var sep = Encoding.ASCII.GetBytes("\r\n\r\n");
                    int headerEnd = -1;
                    while (headerEnd < 0)
                    {
                        int n = s.Read(chunk, 0, chunk.Length);
                        if (n <= 0) return;
                        buf.Write(chunk, 0, n);
                        headerEnd = IndexOf(buf.GetBuffer(), (int)buf.Length, sep);
                        if (headerEnd < 0 && buf.Length > 65536) return;
                    }
                    var head = Encoding.ASCII.GetString(buf.GetBuffer(), 0, headerEnd);
                    int len = 0;
                    foreach (var line in head.Split("\r\n"))
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            int.TryParse(line.Substring(15).Trim(), out len);
                    if (len < 0 || len > 8_000_000) return;

                    var body = new byte[len];
                    int already = (int)buf.Length - (headerEnd + 4);
                    int got = Math.Min(already, len);
                    Array.Copy(buf.GetBuffer(), headerEnd + 4, body, 0, got);
                    while (got < len)
                    {
                        int n = s.Read(body, got, len - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    var resp = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    s.Write(resp, 0, resp.Length);
                    if (got == len && head.StartsWith("POST", StringComparison.Ordinal))
                        Process(Encoding.UTF8.GetString(body));
                }
                catch { }
            }
        }

        void Process(string json)
        {
            try
            {
                LastPost = DateTime.UtcNow;
                if (JsonNode.Parse(json) is not JsonObject node) return;
                var token = node["auth"]?["token"]?.GetValue<string>();
                if (token != _token) { LastWrongToken = DateTime.UtcNow; return; }
                LastAccepted = DateTime.UtcNow;
                node.Remove("auth");
                node.Remove("previously");
                node.Remove("added");
                Received?.Invoke(node.ToJsonString());
            }
            catch { }
        }

        public void Dispose()
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
        }
    }

    /// <summary>Writes the embedded web UI to the local app data folder so WebView2 can serve it.</summary>
    public static class UiExtractor
    {
        public static string Extract()
        {
            var asm = Assembly.GetExecutingAssembly();
            var dir = Path.Combine(AppSettings.DataDir, "ui");
            Directory.CreateDirectory(dir);
            foreach (var name in asm.GetManifestResourceNames())
            {
                if (!name.StartsWith("ui/", StringComparison.Ordinal) && !name.StartsWith("ui\\", StringComparison.Ordinal)) continue;
                var rel = name.Substring(3).Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                var target = Path.GetFullPath(Path.Combine(dir, rel));
                if (!target.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using var src = asm.GetManifestResourceStream(name);
                using var dst = File.Create(target);
                src.CopyTo(dst);
            }
            return dir;
        }
    }
}
