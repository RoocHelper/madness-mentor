using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MadnessItemHelper
{
    /// <summary>Full-screen frozen screenshot where the player draws the areas sent to the AI.</summary>
    public sealed class CalibForm : Form
    {
        readonly WebView2 _web;
        bool _ready;
        readonly Queue<string> _queue = new Queue<string>();

        public CalibForm(CoreWebView2Environment env, string uiDir, Screen screen, Action<string, Action<string>> onCoach)
        {
            Text = Lang.T("Madness Mentor • Kalibrasi", "Madness Mentor • Calibration");
            Icon = Web.AppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = screen.Bounds;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
            Controls.Add(_web);
            Load += async (s, e) =>
            {
                await _web.EnsureCoreWebView2Async(env);
                Web.Setup(_web.CoreWebView2, uiDir);
                _web.CoreWebView2.WebMessageReceived += (s2, e2) =>
                {
                    if (Web.Cmd(e2) != "coach") return;
                    string j = null; try { j = e2.WebMessageAsJson; } catch { }
                    onCoach(j, Post);
                };
                _web.CoreWebView2.NavigationCompleted += (s3, e3) => { _ready = true; while (_queue.Count > 0) Post(_queue.Dequeue()); _web.Focus(); };
                _web.CoreWebView2.Navigate("https://" + Web.Host + "/kalibrasi.html");
            };
        }

        public void Post(string json)
        {
            if (IsDisposed) return;
            if (!_ready) { _queue.Enqueue(json); return; }
            try { _web.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
        }
    }

    /// <summary>
    /// Global hotkeys (F8, F7, F6, Ctrl+F8 …) through a low-level keyboard hook. Unlike RegisterHotKey,
    /// the key still reaches the game. Combos use the old config format: "&lt;f8&gt;", "&lt;ctrl&gt;+&lt;f8&gt;".
    /// </summary>
    public sealed class KeyboardHook : IDisposable
    {
        const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct KBD { public uint vk, scan, flags, time; public IntPtr extra; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        readonly List<(Keys key, bool ctrl, bool alt, bool shift, Action act)> _combos = new();
        readonly HashSet<uint> _down = new();
        readonly Proc _proc;
        IntPtr _hook;

        public KeyboardHook() { _proc = Callback; }

        public void Add(string combo, Action act)
        {
            if (string.IsNullOrWhiteSpace(combo) || act == null) return;
            bool ctrl = false, alt = false, shift = false; Keys key = Keys.None;
            foreach (var raw in combo.Split('+'))
            {
                var p = raw.Trim().Trim('<', '>').ToLowerInvariant();
                if (p == "ctrl" || p == "control" || p == "ctrl_l" || p == "ctrl_r") ctrl = true;
                else if (p == "alt" || p == "alt_l" || p == "alt_r") alt = true;
                else if (p == "shift") shift = true;
                else if (Enum.TryParse<Keys>(p, true, out var k)) key = k;
                else if (p.Length == 1 && char.IsLetterOrDigit(p[0])) key = (Keys)char.ToUpperInvariant(p[0]);
            }
            if (key != Keys.None) _combos.Add((key, ctrl, alt, shift, act));
        }

        public void Install()
        {
            if (_hook != IntPtr.Zero || _combos.Count == 0) return;
            using var cur = Process.GetCurrentProcess();
            _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(cur.MainModule?.ModuleName), 0);
        }

        static bool Pressed(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        IntPtr Callback(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                try
                {
                    var k = Marshal.PtrToStructure<KBD>(l);
                    int msg = w.ToInt32();
                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        if (_down.Add(k.vk))   // ignore auto-repeat
                        {
                            bool ctrl = Pressed(0x11), alt = Pressed(0x12), shift = Pressed(0x10);
                            foreach (var c in _combos)
                                if ((uint)c.key == k.vk && c.ctrl == ctrl && c.alt == alt && c.shift == shift)
                                {
                                    var act = c.act;
                                    // run after the hook returns (hooks must be quick)
                                    System.Threading.SynchronizationContext.Current?.Post(_ => { try { act(); } catch { } }, null);
                                    if (System.Threading.SynchronizationContext.Current == null) System.Threading.Tasks.Task.Run(() => { try { act(); } catch { } });
                                }
                        }
                    }
                    else if (msg == WM_KEYUP || msg == WM_SYSKEYUP) _down.Remove(k.vk);
                }
                catch { }
            }
            return CallNextHookEx(_hook, code, w, l);
        }

        public void Dispose()
        {
            if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
        }
    }
}
