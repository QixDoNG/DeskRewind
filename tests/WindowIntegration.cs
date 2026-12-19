// Real HWND tests. No desktop switching, input injection, mouse calls, or
// interaction with an existing application. Compile with WindowBridge.cs.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DeskRewind
{
    internal static partial class WindowIntegration
    {
        const string Prefix = "DeskRewindTest_";
        static readonly string Exe = typeof(WindowIntegration).Assembly.Location;
        static readonly string Report = Path.Combine(Path.GetDirectoryName(Exe), "result.txt");
        static string desktop;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo {
            internal int cb;
            internal string reserved, desktop, title;
            internal int x, y, cx, cy, xCount, yCount, fill, flags;
            internal short show, reserved2;
            internal IntPtr reservedData, stdin, stdout, stderr;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo { internal IntPtr process, thread; internal int pid, tid; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Limits {
            internal long processTime, jobTime;
            internal uint flags;
            internal UIntPtr minWorking, maxWorking;
            internal uint active;
            internal UIntPtr affinity;
            internal uint priority, scheduling;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits {
            internal Limits limits;
            internal ulong rOps, wOps, oOps, rBytes, wBytes, oBytes;
            internal UIntPtr processLimit, jobLimit, peakProcess, peakJob;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Bounds { internal int left, top, right, bottom; }

        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr attrs);
        [DllImport("user32.dll", SetLastError=true)] static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll", SetLastError=true)] static extern IntPtr GetThreadDesktop(uint tid);
        [DllImport("user32.dll", SetLastError=true)] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder output, int bytes, out int needed);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string fileName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string currentDirectory, ref StartupInfo startup, out ProcessInfo info);
        [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attrs, string name);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits limits, int size);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError=true)] static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint timeout);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle, out uint status);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr handle, uint code);
        [DllImport("user32.dll", SetLastError=true)] static extern uint GetWindowThreadProcessId(IntPtr handle, out int pid);
        [DllImport("user32.dll", SetLastError=true)] static extern bool GetWindowRect(IntPtr handle, out Bounds bounds);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle, int command);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        private delegate bool Visitor(IntPtr hwnd, IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr desk, Visitor visitor, IntPtr arg);

        static void Check(bool passed, string detail) {
            if (!passed) throw new InvalidOperationException(detail);
        }
        static void Api(bool passed, string detail) {
            if (!passed) throw new Win32Exception(Marshal.GetLastWin32Error(), detail + " failed, Win32 " + Marshal.GetLastWin32Error());
        }
        static void Log(string message) { File.AppendAllText(Report, message + Environment.NewLine); }
        static bool Until(Func<bool> ready, int ms) {
            var watch = Stopwatch.StartNew();
            do { if (ready()) return true; Thread.Sleep(10); } while (watch.ElapsedMilliseconds < ms);
            return ready();
        }
        static string NameOf(IntPtr desk) {
            Api(desk != IntPtr.Zero, "desktop handle");
            var name = new StringBuilder(256);
            int needed;
            Api(GetUserObjectInformation(desk, 2, name, name.Capacity * 2, out needed), "desktop name");
            return name.ToString();
        }
        static IntPtr CurrentDesktop() { return GetThreadDesktop(GetCurrentThreadId()); }
        static void Guard() {
            Guid id;
            Check(desktop.StartsWith(Prefix, StringComparison.Ordinal)
                && Guid.TryParseExact(desktop.Substring(Prefix.Length), "N", out id), "Invalid desktop ID");
            Check(NameOf(CurrentDesktop()) == desktop, "Process is not on the private desktop");
            IntPtr input = OpenInputDesktop(0, false, 1);
            Api(input != IntPtr.Zero, "verify non-input desktop");
            try { Check(NameOf(input) != desktop, "Refusing to test on the input desktop"); }
            finally { CloseDesktop(input); }
        }

        // All children are assigned to one kill-on-close job. Only the launcher
        // holds the job handle. Fixtures inherit job membership from the worker.
        static ProcessInfo Spawn(string role, IntPtr job) {
            var si = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)), desktop = desktop };
            var args = new StringBuilder("\"" + Exe + "\" " + role + " " + desktop);
            ProcessInfo pi;
            Api(CreateProcess(Exe, args, IntPtr.Zero, IntPtr.Zero, false, 0x08000004, IntPtr.Zero,
                Path.GetDirectoryName(Exe), ref si, out pi), "create isolated child");
            try {
                if (job != IntPtr.Zero) Api(AssignProcessToJobObject(job, pi.process), "assign cleanup job");
                Api(ResumeThread(pi.thread) != 0xffffffff, "start isolated child");
                return pi;
            } catch {
                TerminateProcess(pi.process, 2);
                WaitForSingleObject(pi.process, 2000);
                CloseHandle(pi.process);
                throw;
            } finally { CloseHandle(pi.thread); }
        }

        static int Launch() {
            desktop = Prefix + Guid.NewGuid().ToString("N");
            // Access mask excludes DESKTOP_SWITCHDESKTOP.
            var created = CreateDesktop(desktop, IntPtr.Zero, IntPtr.Zero, 0, 0xc7, IntPtr.Zero);
            Api(created != IntPtr.Zero, "create private desktop");
            IntPtr job = IntPtr.Zero;
            try {
                Check(NameOf(created) == desktop && NameOf(CurrentDesktop()) != desktop, "Desktop isolation failed");
                job = CreateJobObject(IntPtr.Zero, null);
                Api(job != IntPtr.Zero, "create cleanup job");
                var limit = new ExtendedLimits();
                limit.limits.flags = 0x2000;
                Api(SetInformationJobObject(job, 9, ref limit, Marshal.SizeOf(limit)), "configure cleanup job");
                var worker = Spawn("worker", job);
                try {
                    Check(WaitForSingleObject(worker.process, 90000) == 0, "Worker timeout");
                    uint code;
                    Check(GetExitCodeProcess(worker.process, out code), "Cannot inspect worker result");
                    if (File.Exists(Report)) Console.Write(File.ReadAllText(Report));
                    Check(code == 0 && File.Exists(Report), "Worker failed, exit " + code);
                } finally { CloseHandle(worker.process); }
            } finally {
                if (job != IntPtr.Zero) CloseHandle(job);
                CloseDesktop(created);
            }
            Console.WriteLine("CLEANUP private test processes exited; job and desktop handles released.");
            return 0;
        }

        static int Fixture(string role) {
            Guard();
            using (var form = new Form())
            using (var timer = new System.Windows.Forms.Timer()) {
                form.Text = role == "C" ? "Control fixture" : "ChatGPT";
                form.StartPosition = FormStartPosition.Manual;
                int shift = (role[0] - 'A') * 36;
                form.Bounds = new Rectangle(25 + shift, 25 + shift, 300, 210);
                timer.Interval = 80000;
                timer.Tick += delegate { form.Close(); };
                timer.Start();
                Application.Run(form);
            }
            return 0;
        }
        static bool BelongsTo(IntPtr hwnd, ProcessInfo owner) {
            if (hwnd == IntPtr.Zero || WaitForSingleObject(owner.process, 0) != 258) return false;
            int pid;
            var tid = GetWindowThreadProcessId(hwnd, out pid);
            return tid == (uint)owner.tid && pid == owner.pid && NameOf(GetThreadDesktop(tid)) == desktop;
        }
        static IntPtr OwnedTop(params ProcessInfo[] owners) {
            var found = IntPtr.Zero;
            EnumDesktopWindows(CurrentDesktop(), delegate(IntPtr hwnd, IntPtr unused) {
                if (IsWindowVisible(hwnd) && owners.Any(o => BelongsTo(hwnd, o))) {
                    found = hwnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }
        static Rectangle Frame(IntPtr hwnd) {
            Bounds b;
            Api(GetWindowRect(hwnd, out b), "read fixture bounds");
            return Rectangle.FromLTRB(b.left, b.top, b.right, b.bottom);
        }
        static void CloseFixture(ProcessInfo process) {
            if (WaitForSingleObject(process.process, 0) == 0) return;
            var hwnd = OwnedTop(process);
            if (BelongsTo(hwnd, process)) PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
            if (WaitForSingleObject(process.process, 2500) != 0) {
                TerminateProcess(process.process, 3);
                WaitForSingleObject(process.process, 2500);
                throw new InvalidOperationException("Fixture did not process WM_CLOSE");
            }
        }

#if ISOLATED_UI
        static void TestStrip(WindowRef a, WindowRef b, IntPtr other) {
            Guard();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var m = Workspace.New();
            m.Bind(0,a);m.Bind(1,b);m.SavePair(0,1,"Studio");
            m.Desks[0].Name="Direction";m.Desks[1].Name="Studio";
            var original = Frame(other);
            using(var bar = new DeskBar(m,null,false)) {
                bar.Show();
                Application.DoEvents();
                Guard();
                int intIgnored;
                Check(NameOf(GetThreadDesktop(GetWindowThreadProcessId(bar.Handle, out intIgnored)))==desktop,"Bar on unexpected desktop");
                var down=typeof(Ribbon).GetMethod("OnMouseDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                var up=typeof(Ribbon).GetMethod("OnMouseUp",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                ShowWindowAsync(a.Handle,6);ShowWindowAsync(b.Handle,6);
                Check(Until(()=>IsIconic(a.Handle)&&IsIconic(b.Handle),1600),"Test minimize failed");
                Rectangle rect=bar.Strip.Segment(0);
                var e=new MouseEventArgs(MouseButtons.Left,1,rect.Left+rect.Width/2,rect.Top+12,0);
                down.Invoke(bar.Strip,new object[]{e});up.Invoke(bar.Strip,new object[]{e});
                Check(Until(()=>!IsIconic(a.Handle),1400)&&IsIconic(b.Handle),"Click did not target only slot A");
                Check(PostMessage(bar.Handle,0x312,new IntPtr(102),IntPtr.Zero),"Local test message rejected");
                Check(Until(()=>{Application.DoEvents();return !IsIconic(b.Handle);},1400),"Hotkey handler did not target B");
                Guard();
                bar.Tile(m.Pairs[0]);
                Application.DoEvents();
                Check(Until(()=>Frame(a.Handle).Right==Frame(b.Handle).Left&&Frame(a.Handle).Top==Frame(b.Handle).Top,1400),"Bar pair did not tile");
                if(GetForegroundWindow()==b.Handle){
                    var order=WindowBridge.ListWindows().Where(w=>w.Handle==a.Handle||w.Handle==b.Handle||w.Handle==other).ToList();
                    Check(order.Count==3&&order[2].Handle==other,"Activated pair must be raised over the control");
                    Log("PASS paired Z order after successful foreground activation.");
                }else{
                    Check(!WindowBridge.PlaceCompanion(a,b),"Must not move behind a window lacking focus");
                    Check(bar.Strip.Message.Length>0,"Focus restriction should be disclosed");
                    Log("PASS foreground denial rejected companion placement and warned; successful foreground Z order unverified.");
                }
                Check(Frame(other)==original&&!IsIconic(other),"UI changed a third window");
                Guid topic=Guid.NewGuid();
                using(var routeEditor=new RouteEditor(m,1)) {
                    routeEditor.Show(bar);Application.DoEvents();
                    foreach(Control c in routeEditor.Controls)Check(c.Visible&&routeEditor.ClientRectangle.Contains(c.Bounds),"Clipped route editor control");
                    routeEditor.Controls.OfType<TextBox>().Single().Text="codex://threads/"+topic;
                    ((Button)routeEditor.AcceptButton).PerformClick();
                    Application.DoEvents();
                    Check(m.Desks[1].ThreadId==topic,"Link did not bind");
                }
                ShowWindowAsync(a.Handle,6);ShowWindowAsync(b.Handle,6);
                Check(Until(()=>IsIconic(a.Handle)&&IsIconic(b.Handle),1600),"Notice setup failed");
                bar.ReceiveAlert(Guid.NewGuid(),"question");
                Check(!Application.OpenForms.OfType<AlertWindow>().Any(),"Wrong notification source");
                var root=Path.Combine(Path.GetDirectoryName(Exe),"fixture");
                var culture=System.Globalization.CultureInfo.InvariantCulture;
                var folder=Directory.CreateDirectory(Path.Combine(root,DateTime.UtcNow.ToString("yyyy/MM/dd",culture)));
                var log=Path.Combine(folder.FullName,"codex-desktop-fixture.log");
                File.WriteAllText(log,"");
                bar.StartFeed(root);
                Thread.Sleep(25);
                File.AppendAllText(log,DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'",culture)+
                    " info [electron-message-handler] [desktop-notifications] show notification conversationId="+
                    topic+" kind=question rendererWebContentsId=42\r\n");
                Check(Until(delegate {Application.DoEvents();return Application.OpenForms.OfType<AlertWindow>().Any();},6000),
                    "Log event did not reach the notification UI");
                var alert=Application.OpenForms.OfType<AlertWindow>().Single();
                Check(IsIconic(a.Handle)&&IsIconic(b.Handle),"An alert must not auto-activate");
                alert.Controls.OfType<Button>().Single(btn=>btn.Dock==DockStyle.Fill).PerformClick();
                Application.DoEvents();
                Check(Until(()=>!IsIconic(b.Handle),1400)&&IsIconic(a.Handle),"Alert did not restore only intended window B");
                Check(Frame(other)==original&&!IsIconic(other),"Notice changed unrelated control");
                Check(!Application.OpenForms.OfType<AlertWindow>().Any(),"Notification not dismissed");
                Log("PASS link editor to synthetic log to actual notification form. No automatic switch. Click restored only intended B. Unrelated event ignored.");
                m.Desks[1].ClearRoute();
                File.Delete(log);
                for(var dir=folder;dir!=null && dir.FullName.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);dir=dir.Parent)
                    dir.Delete(false);
                Directory.Delete(root,false);
                ShowWindowAsync(b.Handle,0);
                Check(Until(()=>!WindowBridge.IsAlive(b),1400)&&WindowBridge.KeepBinding(b),"Hidden window lost its binding");
                Check(!WindowBridge.Activate(b),"Hidden window accepted a focus request");
                ShowWindowAsync(b.Handle,4);
                Check(Until(()=>WindowBridge.IsAlive(b),1400),"Temporary visibility change was irreversible");
                Log("PASS temporarily hidden window retained its binding and could not be activated while hidden.");
                bar.Tile(m.Pairs[0]);
                Check(Until(()=>!IsIconic(a.Handle),1800),"Notice reset failed");
                using(var editor = new DeskEditor(m,1,null,WindowBridge.ListWindows())) {
                    editor.Show(bar);Application.DoEvents();
                    Check(editor.Controls.OfType<ComboBox>().Any(x=>x.Items.Count>=4),"Window chooser missing entries");
                    foreach(Control c in editor.Controls)Check(c.Visible&&editor.ClientRectangle.Contains(c.Bounds),"Editor control clipped: "+c.GetType().Name);
                    foreach(TextBox field in editor.Controls.OfType<TextBox>())if(!field.Multiline)field.Text="Named";
                    ((Button)editor.AcceptButton).PerformClick();
                    Check(m.Label(1)=="Named"&&m.Find(b.Handle)==1,"Editor lost binding or name");
                    editor.Close();
                }
                bar.Close();
                Application.DoEvents();
                Log("PASS interactive bar on non-input desktop. Mouse restored A only, local WM_HOTKEY restored B, pair tiled, editor renamed correct binding. No global keys or tray installed.");
            }
        }
#endif
        [DllImport("user32.dll",EntryPoint="GetWindow")]
        static extern IntPtr RelativeWindow(IntPtr w, uint direction);
        static void Test(ProcessInfo a, ProcessInfo b, ProcessInfo c) {
            Guard();
            var list = WindowBridge.ListWindows();
            var first = list.Single(w => w.Pid == a.pid && w.Title == "ChatGPT");
            var second = list.Single(w => w.Pid == b.pid && w.Title == "ChatGPT");
            var other = OwnedTop(c);
            Check(BelongsTo(first.Handle, a) && BelongsTo(second.Handle, b) && BelongsTo(other, c),
                "Enumerated handles must be exactly our fixtures");
            Check(first.Pid != second.Pid && first.Handle != second.Handle &&
                  first.Started > 0 && second.Started > 0 &&
                  WindowBridge.IsAlive(first) && WindowBridge.IsAlive(second), "Incorrect same-title binding");
            var unchanged = Frame(other);
            Log("PASS two same-title ChatGPT windows distinguished by handles and identities. All three windows are synthetic.");
            var changedPid = new WindowRef { Handle = first.Handle, Pid = b.pid, Started = first.Started, Title = first.Title, App = first.App };
            var changedStart = new WindowRef { Handle = first.Handle, Pid = a.pid, Started = first.Started + TimeSpan.TicksPerSecond * 60, Title = first.Title, App = first.App };
            Check(!WindowBridge.IsAlive(changedPid) && !WindowBridge.IsAlive(changedStart), "Stale identity accepted");
            Log("PASS wrong PID and process start rejected.");
            var stacked=list.Where(w=>w.Handle==first.Handle||w.Handle==second.Handle||w.Handle==other).ToList();
            var anchor=stacked[0];var companion=stacked[2];
            Check(WindowBridge.PlaceBelow(companion,anchor,()=>anchor.Handle),"Insert below fixture failed");
            Check(Until(()=>RelativeWindow(anchor.Handle,2)==companion.Handle,500),"Companion not directly below chosen anchor");
            Check(Frame(other)==unchanged,"Moving in Z order disturbed the control rectangle");
            Log("PASS real Z-order insertion below an existing synthetic anchor, verified by GetWindow. No focus request.");
#if ISOLATED_UI
            TestStrip(first,second,other);
#endif

            int realFocus = 0, zOrder = 0, accepted = 0, sampled = 0;
            var times = new List<double>();
            for (int turn = 0; turn < 50; turn++) {
                Guard();
                var w = turn % 2 == 0 ? first : second;
                var owner = turn % 2 == 0 ? a : b;
                Check(BelongsTo(w.Handle, owner), "Activation target changed");
                var sw = Stopwatch.StartNew();
                bool reported = WindowBridge.Activate(w);
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
                if (reported) accepted++;
                if (Until(() => OwnedTop(a, b) == w.Handle, 80)) zOrder++;
                var fg = GetForegroundWindow();
                if (fg == w.Handle && BelongsTo(fg, owner)) {
                    realFocus++;
                    Check(WindowBridge.Foreground == fg, "Foreground mismatch");
                    var captured = WindowBridge.CaptureForeground();
                    Check(captured != null && captured.Handle == w.Handle && captured.Pid == w.Pid
                        && captured.Started == w.Started, "Foreground capture mismatch");
                    sampled++;
                }
                Check(Frame(other) == unchanged && !IsIconic(other), "Unrelated control changed while switching");
            }
            times.Sort();
            Log(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "MEASURE 50 A/B calls, returned true {0}/50, target above peer {1}/50, verified foreground {2}/50, captured {3}/50. Call-only p50={4:F2}ms p95={5:F2}ms. No transcript or rendering latency measured.",
                accepted, zOrder, realFocus, sampled, times[24], times[47]));
            if (realFocus == 50) {
                Check(accepted == 50 && sampled == 50, "Activation reported failure despite verified focus");
                Log("PASS 50/50 actual foreground switches and captures on private desktop.");
            } else {
                Log("UNVERIFIED foreground switching/capture: non-input desktop; no claims about visible user desktop activation.");
            }
            Guard();
            Check(BelongsTo(first.Handle, a), "Minimize target changed");
            ShowWindowAsync(first.Handle, 6);
            Check(Until(() => IsIconic(first.Handle), 1800), "Could not minimize fixture A");
            bool restored = WindowBridge.Activate(first);
            Check(Until(() => !IsIconic(first.Handle) && IsWindowVisible(first.Handle), 1800), "Minimized target not restored");
            Log("PASS minimized window restored; activation return=" + restored);
            var area = new Rectangle(12, 12, 741, 452);
            var left = new Rectangle(area.Left, area.Top, area.Width / 2, area.Height);
            var right = new Rectangle(left.Right, area.Top, area.Right - left.Right, area.Height);
            Check(BelongsTo(first.Handle, a) && BelongsTo(second.Handle, b), "Layout targets changed");
            Check(!WindowBridge.Arrange(first, first, area) &&
                !WindowBridge.Arrange(first, second, new Rectangle(0, 0, 1, 200)), "Invalid layout accepted");
            ShowWindowAsync(second.Handle, 6);
            Check(Until(() => IsIconic(second.Handle), 1800), "Could not minimize fixture B");
            Check(WindowBridge.Arrange(first, second, area), "Arrange failed");
            Check(Until(() => Frame(first.Handle) == left && Frame(second.Handle) == right, 1800),
                "Incorrect layout: A " + Frame(first.Handle) + " B " + Frame(second.Handle));
            Check(Frame(other) == unchanged && !IsIconic(other), "Unrelated control moved");
            Log("PASS exact paired layout on odd width, auto-restore, rejected invalid layouts; control unchanged.");
            // Exercise both bindings 50 times even where foreground is denied.
            // Layout swaps are measured separately, never as focus changes.
            var swaps = new List<double>();
            for (int turn = 0; turn < 50; turn++) {
                Guard();
                var l = turn % 2 == 0 ? second : first;
                var r = turn % 2 == 0 ? first : second;
                Check(BelongsTo(first.Handle, a) && BelongsTo(second.Handle, b), "Pair identity changed");
                var sw = Stopwatch.StartNew();
                Check(WindowBridge.Arrange(l, r, area), "Layout swap rejected");
                Check(Until(() => Frame(l.Handle) == left && Frame(r.Handle) == right, 1500),
                    "Pair layout targets not reached at swap " + (turn + 1));
                swaps.Add(sw.Elapsed.TotalMilliseconds);
                Check(Frame(other) == unchanged && !IsIconic(other), "Control changed during layout swaps");
            }
            swaps.Sort();
            Log(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "PASS 50/50 A/B layout swaps, verified via window bounds. p50={0:F2}ms p95={1:F2}ms. Not a foreground or rendering test.",
                swaps[24], swaps[47]));
            Guard();
            CloseFixture(a);
            Check(!WindowBridge.IsAlive(first), "Closed window still bound");
            // Never dispatch to a recycled foreign handle. The original PID is
            // dead and a stale reference must not select the other ChatGPT.
            int recycled;
            Check(GetWindowThreadProcessId(first.Handle, out recycled) == 0, "Handle already recycled, refusing stale-action test");
            Check(!WindowBridge.Activate(first) && !WindowBridge.Arrange(first, second, area), "Stale window accepted");
            Check(WindowBridge.IsAlive(second) && Frame(second.Handle) == right &&
                !IsIconic(second.Handle) && Frame(other) == unchanged && !IsIconic(other), "Remaining fixtures disturbed");
            Log("PASS stale window rejected; same-title survivor and unrelated control intact.");
        }

        static int Worker() {
            Guard();
            Log("ISOLATED worker verified unique non-input desktop; no desktop switching.");
            var children = new List<ProcessInfo>();
            try {
                foreach (var role in new[] { "A", "B", "C" }) {
                    var pi = Spawn(role, IntPtr.Zero);
                    children.Add(pi);
                    Check(Until(() => OwnedTop(pi) != IntPtr.Zero, 6000), "Fixture " + role + " did not start");
                }
                Test(children[0], children[1], children[2]);
            } finally {
                foreach (var child in children) {
                    try { CloseFixture(child); } finally { CloseHandle(child.process); }
                }
            }
            Log("PASS synthetic fixture processes exited.");
            return 0;
        }
        [STAThread]
        static int Main(string[] args) {
            try {
#if USER_APPROVED_PROBE
                return RunApprovedProbe(args);
#else
                if (args.Length == 0) return Launch();
                Check(args.Length == 2, "Invalid arguments");
                desktop = args[1];
                if (args[0] == "worker") return Worker();
                Check(args[0] == "A" || args[0] == "B" || args[0] == "C", "Unknown role");
                return Fixture(args[0]);
#endif
            } catch (Exception error) {
                var text = "FAIL " + error.GetType().Name + ": " + error.Message;
                if (args.Length == 0) Console.Error.WriteLine(text);
                else try { Log(text); } catch { }
                return 1;
            }
        }
    }
}
