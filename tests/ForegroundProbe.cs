// Build only with the separate consent-gated script. This file is never
// linked into the ordinary isolated test binary or the application.
#if USER_APPROVED_PROBE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DeskRewind
{
    internal static partial class WindowIntegration
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInput { internal uint size, tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr handle, out long start,
            out long exit, out long kernel, out long user);

        sealed class ProbeForm : Form {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        static string Signal(string role) { return Path.Combine(Path.GetDirectoryName(Exe), role + ".hwnd"); }
        static uint LastInputTick() {
            var value = new LastInput { size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            Check(GetLastInputInfo(ref value), "Cannot observe user interruption");
            return value.tick;
        }
        static void CheckNormalDesktop() {
            Check(NameOf(CurrentDesktop()) == "Default", "Not on the normal desktop");
            var input = OpenInputDesktop(0, false, 1);
            Api(input != IntPtr.Zero, "read input desktop");
            try { Check(NameOf(input) == "Default", "Desktop changed"); }
            finally { CloseDesktop(input); }
        }
        static void ContinueOnlyIfIdle(uint tick, IntPtr previous, IntPtr next) {
            CheckNormalDesktop();
            var fg = GetForegroundWindow();
            Check(LastInputTick() == tick, "Aborted after user input");
            Check(fg == previous || fg == next, "Aborted after a foreground change");
        }
        static int ProbeFixture(string role) {
            CheckNormalDesktop();
            using (var w = new ProbeForm())
            using (var timer = new System.Windows.Forms.Timer()) {
                w.Text = "DeskRewind focus test " + role;
                w.FormBorderStyle = FormBorderStyle.FixedSingle;
                w.MaximizeBox = false;
                w.MinimizeBox = false;
                w.StartPosition = FormStartPosition.Manual;
                var area = Screen.PrimaryScreen.WorkingArea;
                w.Bounds = new Rectangle(area.Left + 12 + (role == "A" ? 0 : 236), area.Top + 14, 226, 90);
                w.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                    Text = "Test " + role + "   |   Move mouse to stop", ForeColor = Color.White,
                    BackColor = role == "A" ? Color.DarkCyan : Color.Indigo });
                w.Shown += delegate {
                    File.WriteAllText(Signal(role), w.Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
                };
                timer.Interval = 18000;
                timer.Tick += delegate { w.Close(); };
                timer.Start();
                Application.Run(w);
            }
            return 0;
        }
        static WindowRef WaitReady(ProcessInfo child, string role, uint tick, IntPtr original) {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 5000) {
                ContinueOnlyIfIdle(tick, original, original);
                Check(WaitForSingleObject(child.process, 0) == 258, "Fixture exited before test");
                if (File.Exists(Signal(role))) {
                    long value;
                    try {
                        if (Int64.TryParse(File.ReadAllText(Signal(role)), out value)) {
                            var handle = new IntPtr(value);
                            Check(BelongsTo(handle, child) && IsWindowVisible(handle), "Invalid test HWND");
                            long created, exit, kernel, user;
                            Check(GetProcessTimes(child.process, out created, out exit, out kernel, out user) &&
                                created != 0 && exit == 0, "Stale fixture process");
                            var w = new WindowRef { Handle = handle, Pid = child.pid,
                                Started = DateTime.FromFileTimeUtc(created).Ticks, Title = "DeskRewind focus test " + role,
                                App = Path.GetFileNameWithoutExtension(Exe) };
                            Check(WindowBridge.IsAlive(w), "Test window not switchable");
                            return w;
                        }
                    } catch (IOException) { /* Handshake file still being written. */ }
                }
                Thread.Sleep(10);
            }
            throw new InvalidOperationException("Timed out waiting for fixture");
        }

        static int RunApprovedProbe(string[] args) {
            var challenge = Environment.GetEnvironmentVariable("DESKREWIND_APPROVED_PROBE");
            Check(!String.IsNullOrEmpty(challenge) && challenge.StartsWith("DeskRewindProbe_", StringComparison.Ordinal) &&
                  Path.GetFileName(Path.GetDirectoryName(Exe)) == challenge, "Explicit one-run opt-in is absent");
            desktop = "Default";
            CheckNormalDesktop();
            if (args.Length == 2 && (args[0] == "A" || args[0] == "B") && args[1] == desktop)
                return ProbeFixture(args[0]);
            Check(args.Length == 0, "Invalid foreground probe arguments");
            var idleWait = Stopwatch.StartNew();
            while (unchecked((uint)Environment.TickCount - LastInputTick()) < 1500u) {
                Check(idleWait.ElapsedMilliseconds < 12000, "No quiet interval. No windows opened.");
                Thread.Sleep(100);
            }
            CheckNormalDesktop();
            var original = GetForegroundWindow();
            Check(original != IntPtr.Zero, "No foreground window; cancelled");
            var tick = LastInputTick();
            var children = new List<ProcessInfo>();
            var refs = new List<WindowRef>();
            var job = CreateJobObject(IntPtr.Zero, null);
            Api(job != IntPtr.Zero, "create private cleanup job");
            int count = 0;
            try {
                var limit = new ExtendedLimits();
                limit.limits.flags = 0x2000;
                Api(SetInformationJobObject(job, 9, ref limit, Marshal.SizeOf(limit)), "set cleanup limits");
                foreach (var role in new[] { "A", "B" }) {
                    ContinueOnlyIfIdle(tick, original, original);
                    var child = Spawn(role, job);
                    children.Add(child);
                    refs.Add(WaitReady(child, role, tick, original));
                }
                var previous = original;
                for (int turn = 0; turn < 6; turn++) {
                    var w = refs[turn % 2];
                    var child = children[turn % 2];
                    Check(BelongsTo(w.Handle, child) && WindowBridge.IsAlive(w), "Refusing unknown activation target");
                    ContinueOnlyIfIdle(tick, previous, previous);
                    var sw = Stopwatch.StartNew();
                    bool ok = WindowBridge.Activate(w);
                    Check(ok, "Windows denied activation; no retry");
                    while (GetForegroundWindow() != w.Handle) {
                        ContinueOnlyIfIdle(tick, previous, w.Handle);
                        Check(sw.ElapsedMilliseconds < 500, "Activation timeout");
                        Thread.Sleep(5);
                    }
                    sw.Stop();
                    ContinueOnlyIfIdle(tick, w.Handle, w.Handle);
                    Check(BelongsTo(w.Handle, child) && WindowBridge.Foreground == w.Handle, "Fixture lost focus");
                    count++;
                    Console.WriteLine("VERIFIED " + count + "/6 synthetic target " + (turn % 2 == 0 ? "A" : "B") +
                        ", API to HWND focus " + sw.Elapsed.TotalMilliseconds.ToString("F2", CultureInfo.InvariantCulture) + "ms");
                    previous = w.Handle;
                    for (int i = 0; i < 15; i++) {
                        ContinueOnlyIfIdle(tick, previous, previous);
                        Thread.Sleep(10);
                    }
                }
            } finally {
                // No foreign handles are enumerated or sent a window message.
                // Closing test windows lets Windows expose the previous app.
                for (int i = 0; i < refs.Count; i++)
                    if (BelongsTo(refs[i].Handle, children[i]))
                        PostMessage(refs[i].Handle, 0x0010, IntPtr.Zero, IntPtr.Zero);
                foreach (var child in children) WaitForSingleObject(child.process, 350);
                CloseHandle(job);
                foreach (var child in children) {
                    WaitForSingleObject(child.process, 2500);
                    CloseHandle(child.process);
                }
                Console.WriteLine("CLEANUP synthetic processes only. Original foreground restored by OS: " +
                    (GetForegroundWindow() == original) + ". No forced return.");
            }
            Check(count == 6, "Foreground test incomplete");
            Console.WriteLine("PASS 3 A and 3 B focus checks. Does not measure ChatGPT rendering.");
            return 0;
        }
    }
}
#endif
