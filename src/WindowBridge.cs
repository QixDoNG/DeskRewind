// Activate adapts AppSwitcherBar v2.1.0, WndAndApp.ActivateWindow.
// Copyright (c) 2022 Radek Adamec, MIT. See third_party/AppSwitcherBar/.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DeskRewind
{
    internal sealed class WindowRef
    {
        public IntPtr Handle;
        public int Pid;
        public long Started; // UTC DateTime ticks for the process, not the window
        public string Title;
        public string App;
        internal uint OwnerThread;
        internal string WindowClass;
        internal bool Retired;
    }

    // A window is deliberately not a thread/conversation ID. A caption may
    // change, or be shared by many different windows in a single process.
    internal static class WindowBridge
    {
        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        private const uint WS_CHILD = 0x40000000, WS_MINIMIZE = 0x20000000;
        private const uint WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_TOPMOST = 8;
        private const uint WS_EX_NOACTIVATE = 0x08000000;
        private const uint GW_OWNER = 4, PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int DWMWA_CLOAKED = 14, SW_RESTORE = 9, SW_SHOWNOACTIVATE = 4;
        private const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4;
        private const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_NOOWNERZORDER = 0x200;
        private const uint KeepOrder = SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOZORDER;
        private static readonly int OurPid = GetCurrentProcessId();

        public static IntPtr Foreground { get { return GetForegroundWindow(); } }

        public static List<WindowRef> ListWindows()
        {
            var result = new List<WindowRef>();
            IntPtr desktop = GetThreadDesktop(GetCurrentThreadId());
            if (desktop == IntPtr.Zero) return result;
            EnumDesktopWindows(desktop, delegate(IntPtr hwnd, IntPtr unused)
            {
                WindowRef candidate = Describe(hwnd);
                if (candidate != null) result.Add(candidate);
                return true;
            }, IntPtr.Zero);
            return result;
        }

        public static WindowRef CaptureForeground()
        {
            IntPtr hwnd = Foreground;
            WindowRef window = Describe(hwnd);
            return Foreground == hwnd ? window : null;
        }

        private static string ClassOf(IntPtr hwnd)
        {
            var name = new StringBuilder(256);
            return GetClassNameW(hwnd, name, name.Capacity) > 0 ? name.ToString() : null;
        }

        private static bool Switchable(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || hwnd == GetShellWindow() || !IsWindowVisible(hwnd)) return false;
            if ((GetWindowLongW(hwnd, GWL_STYLE) & WS_CHILD) != 0) return false;
            uint style = GetWindowLongW(hwnd, GWL_EXSTYLE);
            if ((style & WS_EX_NOACTIVATE) != 0) return false;
            if ((style & WS_EX_APPWINDOW) == 0 &&
                ((style & WS_EX_TOOLWINDOW) != 0 || GetWindow(hwnd, GW_OWNER) != IntPtr.Zero)) return false;
            int cloaked;
            return DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, 4) != 0 || cloaked == 0;
        }

        // Limited query access is sufficient even when our process and the
        // target have different bitness. Skip windows we cannot identify.
        private static bool Identity(int pid, bool readName, out long started, out string app)
        {
            started = 0;
            app = null;
            if (pid <= 0 || pid == OurPid) return false;
            IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process == IntPtr.Zero) return false;
            try
            {
                long creation, exit, kernel, user;
                if (!GetProcessTimes(process, out creation, out exit, out kernel, out user) ||
                    creation <= 0 || exit != 0) return false;
                started = DateTime.FromFileTimeUtc(creation).Ticks;
                if (!readName) return true;
                int size = 1024;
                var path = new StringBuilder(size);
                if (!QueryFullProcessImageNameW(process, 0, path, ref size)) return false;
                app = Path.GetFileNameWithoutExtension(path.ToString());
                return !string.IsNullOrWhiteSpace(app);
            }
            finally { CloseHandle(process); }
        }

        private static WindowRef Describe(IntPtr hwnd)
        {
            if (!Switchable(hwnd)) return null;
            int pid;
            uint tid = GetWindowThreadProcessId(hwnd, out pid);
            if (tid == 0 || pid == OurPid) return null;
            string cls = ClassOf(hwnd);
            if (cls == null || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                cls == "Progman" || cls == "WorkerW") return null;
            var title = new StringBuilder(1024);
            if (GetWindowTextW(hwnd, title, title.Capacity) == 0) return null;
            string text = title.ToString().Trim();
            if (text.Length == 0) return null;
            long started;
            string app;
            if (!Identity(pid, true, out started, out app)) return null;
            int check;
            if (GetWindowThreadProcessId(hwnd, out check) != tid || check != pid) return null;
            return new WindowRef { Handle = hwnd, Pid = pid, Started = started, Title = text,
                                   App = app, OwnerThread = tid, WindowClass = cls };
        }

        // Keep a binding while a window is hidden or temporarily cloaked.
        // Actual activation still needs every check in IsAlive to pass.
        internal static bool KeepBinding(WindowRef w)
        {
            return w != null && (IsAlive(w) || !w.Retired);
        }

        public static bool IsAlive(WindowRef w)
        {
            if (w == null || w.Retired || w.Handle == IntPtr.Zero || w.Started <= 0) return false;
            int pid;
            uint thread = GetWindowThreadProcessId(w.Handle, out pid);
            // Remember an observed destruction or identity change, even if a
            // later window gets the same HWND. A temporarily cloaked window
            // should be able to return on its original virtual desktop.
            if (thread == 0 || pid != w.Pid || (w.OwnerThread != 0 && w.OwnerThread != thread) ||
                (w.WindowClass != null && ClassOf(w.Handle) != w.WindowClass))
            {
                w.Retired = true;
                return false;
            }
            long started;
            string ignored;
            if (!Identity(pid, false, out started, out ignored) || !Switchable(w.Handle)) return false;
            if (started == w.Started) return true;
            w.Retired = true;
            return false;
        }

        // Adapted from AppSwitcherBar's ActivateWindow. Only call in response
        // to a direct user action. Respect foreground denial without retries.
        public static bool Activate(WindowRef w)
        {
            if (!IsAlive(w) || IsHungAppWindow(w.Handle)) return false;
            IntPtr hwnd = w.Handle;
            bool isMinimized = (GetWindowLongW(hwnd, GWL_STYLE) & WS_MINIMIZE) != 0;
            if (!isMinimized && Foreground == hwnd) return true;

            if (!SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW | KeepOrder)) return false;
            if (isMinimized) ShowWindow(hwnd, SW_RESTORE);
            if (!IsAlive(w)) return false;
            return Foreground == hwnd || SetForegroundWindow(hwnd);
        }

        private static bool RestoreForLayout(WindowRef w)
        {
            if (!IsAlive(w)) return false;
            if (IsIconic(w.Handle) || IsZoomed(w.Handle)) ShowWindow(w.Handle, SW_SHOWNOACTIVATE);
            return !IsIconic(w.Handle) && !IsZoomed(w.Handle);
        }

        // Split a screen-pixel work area, including negative monitor origins.
        // Geometry is independent of foreground permission.
        public static bool Arrange(WindowRef left, WindowRef right, Rectangle area)
        {
            if (left == null || right == null || left.Handle == right.Handle ||
                area.Width < 2 || area.Height < 1 || (long)area.Left + area.Width > int.MaxValue ||
                (long)area.Top + area.Height > int.MaxValue) return false;
            if (!IsAlive(left) || !IsAlive(right) ||
                IsHungAppWindow(left.Handle) || IsHungAppWindow(right.Handle)) return false;
            if (!RestoreForLayout(left) || !RestoreForLayout(right) ||
                !IsAlive(left) || !IsAlive(right)) return false;

            int split = area.Width / 2;
            const uint layoutFlags = KeepOrder;
            IntPtr batch = BeginDeferWindowPos(2);
            if (batch == IntPtr.Zero) return false;
            batch = DeferWindowPos(batch, left.Handle, IntPtr.Zero,
                area.Left, area.Top, split, area.Height, layoutFlags);
            if (batch == IntPtr.Zero) return false;
            batch = DeferWindowPos(batch, right.Handle, IntPtr.Zero,
                area.Left + split, area.Top, area.Width - split, area.Height, layoutFlags);
            return batch != IntPtr.Zero && EndDeferWindowPos(batch);
        }

        // Put the companion directly behind the selected window. Never
        // promote a normal window into a topmost band or request focus twice.
        public static bool PlaceCompanion(WindowRef companion, WindowRef selected)
        {
            return PlaceBelow(companion,selected,()=>Foreground);
        }

        internal static bool PlaceBelow(WindowRef companion, WindowRef selected, Func<IntPtr> anchor)
        {
            if (!IsAlive(selected) || !IsAlive(companion) || selected.Handle == companion.Handle ||
                IsHungAppWindow(companion.Handle) || anchor() != selected.Handle) return false;
            if (((GetWindowLongW(companion.Handle,GWL_EXSTYLE) |
                  GetWindowLongW(selected.Handle,GWL_EXSTYLE)) & WS_EX_TOPMOST) != 0) return false;
            return anchor() == selected.Handle && SetWindowPos(companion.Handle, selected.Handle,0,0,0,0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        private delegate bool EnumProc(IntPtr hwnd, IntPtr data);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern int GetCurrentProcessId();
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(IntPtr process, out long creation,
            out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("user32.dll")] private static extern bool EnumDesktopWindows(IntPtr desktop, EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint relation);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll", ExactSpelling = true)] private static extern uint GetWindowLongW(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetClassNameW(IntPtr hwnd, StringBuilder name, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetWindowTextW(IntPtr hwnd, StringBuilder text, int size);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
            int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr BeginDeferWindowPos(int count);
        [DllImport("user32.dll")] private static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr hwnd,
            IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool EndDeferWindowPos(IntPtr batch);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute,
            out int result, int bytes);
    }
}
