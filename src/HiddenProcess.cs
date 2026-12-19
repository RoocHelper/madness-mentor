using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MadnessItemHelper
{
    /// <summary>
    /// Starts a console program (claude / agy) with redirected stdin/stdout/stderr inside a NEW, HIDDEN console.
    /// CREATE_NO_WINDOW alone is not enough: when the child starts other console programs, Windows gives each of them
    /// a visible CMD window that pops up over the game. With a hidden console, every descendant shares it.
    /// </summary>
    public sealed class HiddenProcess : IDisposable
    {
        const uint CREATE_NEW_CONSOLE = 0x10, CREATE_UNICODE_ENVIRONMENT = 0x400;
        const int STARTF_USESHOWWINDOW = 0x1, STARTF_USESTDHANDLES = 0x100;
        const uint HANDLE_FLAG_INHERIT = 1, INFINITE = 0xFFFFFFFF, WAIT_OBJECT_0 = 0;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct STARTUPINFO
        {
            public int cb; public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
        [StructLayout(LayoutKind.Sequential)] struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public bool bInheritHandle; }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CreatePipe(out SafeFileHandle r, out SafeFileHandle w, ref SECURITY_ATTRIBUTES sa, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetHandleInformation(SafeHandle h, uint mask, uint flags);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
        [DllImport("kernel32.dll", SetLastError = true)] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        IntPtr _proc;
        public Stream StdIn { get; private set; }
        public Stream StdOut { get; private set; }
        public Stream StdErr { get; private set; }
        public int Id { get; private set; }
        public DateTime Started { get; } = DateTime.UtcNow;

        public static string Quote(string a)
        {
            if (a == null) return "\"\"";
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (var c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
                sb.Append('\\', bs); bs = 0; sb.Append(c);
            }
            sb.Append('\\', bs * 2);
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Command line for an exe, or cmd.exe /c for .cmd/.bat shims.</summary>
        static string CommandLine(string exe, IList<string> args)
        {
            var parts = new List<string> { Quote(exe) };
            parts.AddRange(args.Select(Quote));
            var line = string.Join(" ", parts);
            var ext = Path.GetExtension(exe).ToLowerInvariant();
            if (ext == ".cmd" || ext == ".bat") line = "cmd.exe /d /s /c \"" + line + "\"";
            return line;
        }

        static IntPtr EnvBlock(IDictionary<string, string> env)
        {
            var sb = new StringBuilder();
            foreach (var kv in env.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\0');
            sb.Append('\0');
            return Marshal.StringToHGlobalUni(sb.ToString());
        }

        public static Dictionary<string, string> CleanEnvironment()
        {
            var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
                env[(string)e.Key] = (string)e.Value;
            env.Remove("ANTHROPIC_API_KEY");   // always use the logged-in account, never an API key
            return env;
        }

        public static HiddenProcess Start(string exe, IList<string> args, string workDir, bool visible = false)
        {
            var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), bInheritHandle = true };
            if (!CreatePipe(out var inR, out var inW, ref sa, 0)) throw new Win32Exception();
            if (!CreatePipe(out var outR, out var outW, ref sa, 0)) throw new Win32Exception();
            if (!CreatePipe(out var errR, out var errW, ref sa, 0)) throw new Win32Exception();
            // our ends must not be inherited
            SetHandleInformation(inW, HANDLE_FLAG_INHERIT, 0);
            SetHandleInformation(outR, HANDLE_FLAG_INHERIT, 0);
            SetHandleInformation(errR, HANDLE_FLAG_INHERIT, 0);

            var si = new STARTUPINFO
            {
                cb = Marshal.SizeOf<STARTUPINFO>(),
                dwFlags = STARTF_USESTDHANDLES | STARTF_USESHOWWINDOW,
                wShowWindow = 0,   // SW_HIDE
                hStdInput = inR.DangerousGetHandle(), hStdOutput = outW.DangerousGetHandle(), hStdError = errW.DangerousGetHandle()
            };
            var env = EnvBlock(CleanEnvironment());
            try
            {
                var cmd = new StringBuilder(CommandLine(exe, args));
                if (!CreateProcessW(null, cmd, IntPtr.Zero, IntPtr.Zero, true, CREATE_NEW_CONSOLE | CREATE_UNICODE_ENVIRONMENT, env,
                        Directory.Exists(workDir) ? workDir : null, ref si, out var pi))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Gagal menjalankan " + Path.GetFileName(exe));
                CloseHandle(pi.hThread);
                inR.Dispose(); outW.Dispose(); errW.Dispose();
                return new HiddenProcess
                {
                    _proc = pi.hProcess, Id = pi.dwProcessId,
                    StdIn = new FileStream(inW, FileAccess.Write, 4096, false),
                    StdOut = new FileStream(outR, FileAccess.Read, 4096, false),
                    StdErr = new FileStream(errR, FileAccess.Read, 4096, false)
                };
            }
            catch
            {
                inR.Dispose(); inW.Dispose(); outR.Dispose(); outW.Dispose(); errR.Dispose(); errW.Dispose();
                throw;
            }
            finally { Marshal.FreeHGlobal(env); }
        }

        public bool HasExited => _proc == IntPtr.Zero || WaitForSingleObject(_proc, 0) == WAIT_OBJECT_0;

        public bool WaitForExit(int ms) => _proc == IntPtr.Zero || WaitForSingleObject(_proc, ms < 0 ? INFINITE : (uint)ms) == WAIT_OBJECT_0;

        public int ExitCode
        {
            get { return _proc != IntPtr.Zero && GetExitCodeProcess(_proc, out var c) ? unchecked((int)c) : -1; }
        }

        public void Kill()
        {
            try { if (_proc != IntPtr.Zero && !HasExited) TerminateProcess(_proc, 1); } catch { }
        }

        public void Dispose()
        {
            try { StdIn?.Dispose(); } catch { }
            try { StdOut?.Dispose(); } catch { }
            try { StdErr?.Dispose(); } catch { }
            if (_proc != IntPtr.Zero) { CloseHandle(_proc); _proc = IntPtr.Zero; }
        }

        /// <summary>Runs a short command hidden and returns (exit code, stdout, stderr).</summary>
        public static (int code, string stdout, string stderr) Run(string exe, IList<string> args, string workDir, int timeoutMs)
        {
            using var p = Start(exe, args, workDir);
            try { p.StdIn.Dispose(); } catch { }
            string o = "", e = "";
            var to = new Thread(() => { try { using var r = new StreamReader(p.StdOut, Encoding.UTF8); o = r.ReadToEnd(); } catch { } }) { IsBackground = true };
            var te = new Thread(() => { try { using var r = new StreamReader(p.StdErr, Encoding.UTF8); e = r.ReadToEnd(); } catch { } }) { IsBackground = true };
            to.Start(); te.Start();
            if (!p.WaitForExit(timeoutMs)) { p.Kill(); to.Join(2000); te.Join(2000); throw new TimeoutException("waktu habis"); }
            to.Join(3000); te.Join(3000);
            return (p.ExitCode, o, e);
        }

        /// <summary>Opens a program in a normal visible console (login windows).</summary>
        public static void OpenVisible(string exe, IList<string> args, string workDir)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = false, WorkingDirectory = workDir };
            foreach (var a in args) psi.ArgumentList.Add(a);
            psi.Environment.Remove("ANTHROPIC_API_KEY");
            System.Diagnostics.Process.Start(psi);
        }
    }
}
