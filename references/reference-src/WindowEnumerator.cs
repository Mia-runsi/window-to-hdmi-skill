using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowRelay
{
    public class WindowInfo
    {
        public IntPtr Hwnd;
        public string Title = "";
        public string AppName = "";
        public string ExePath = "";
        public uint Pid;
        public bool Minimized;
    }

    internal static class WindowEnumerator
    {
        private static readonly HashSet<string> ExcludedClasses = BuildExcluded();
        private static readonly Dictionary<uint, string[]> ProcessCache = new Dictionary<uint, string[]>();

        private static HashSet<string> BuildExcluded()
        {
            HashSet<string> s = new HashSet<string>(StringComparer.Ordinal);
            s.Add("Progman");
            s.Add("WorkerW");
            s.Add("Shell_TrayWnd");
            s.Add("Shell_SecondaryTrayWnd");
            s.Add("Windows.UI.Core.CoreWindow");
            s.Add("ApplicationManager_DesktopShellWindow");
            s.Add("MultitaskingViewFrame");
            s.Add("ForegroundStaging");
            s.Add("TaskListThumbnailWnd");
            s.Add("SysShadow");
            s.Add("tooltips_class32");
            return s;
        }

        private static string CleanSingleLine(string s)
        {
            if (s == null) return "";
            string t = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
            while (t.IndexOf("  ", StringComparison.Ordinal) >= 0)
                t = t.Replace("  ", " ");
            return t;
        }

        public static List<WindowInfo> Enumerate()
        {
            List<WindowInfo> list = new List<WindowInfo>();
            uint myPid = (uint)Process.GetCurrentProcess().Id;

            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                try
                {
                    if (!Native.IsWindowVisible(h)) return true;

                    int cloaked = 0;
                    if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
                        return true;

                    long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
                    if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return true;
                    if ((ex & Native.WS_EX_NOACTIVATE) != 0) return true;

                    int len = Native.GetWindowTextLength(h);
                    if (len <= 0) return true;
                    StringBuilder sb = new StringBuilder(len + 2);
                    Native.GetWindowText(h, sb, sb.Capacity);
                    string title = CleanSingleLine(sb.ToString());
                    if (title.Length == 0) return true;

                    StringBuilder clsSb = new StringBuilder(256);
                    Native.GetClassName(h, clsSb, clsSb.Capacity);
                    string cls = clsSb.ToString();
                    if (ExcludedClasses.Contains(cls)) return true;

                    Native.RECT r;
                    if (!Native.GetWindowRect(h, out r)) return true;
                    bool minimized = Native.IsIconic(h);
                    int w = r.Right - r.Left;
                    int hh = r.Bottom - r.Top;
                    if (minimized)
                    {
                        // 最小化窗口的 GetWindowRect 是屏幕外的图标小矩形，改用还原后的位置尺寸判断
                        Native.WINDOWPLACEMENT wp = new Native.WINDOWPLACEMENT();
                        wp.length = Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                        if (Native.GetWindowPlacement(h, ref wp))
                        {
                            w = wp.rcNormalPosition.Right - wp.rcNormalPosition.Left;
                            hh = wp.rcNormalPosition.Bottom - wp.rcNormalPosition.Top;
                        }
                        else
                        {
                            w = 400; hh = 300;
                        }
                    }
                    if (w < 110 || hh < 70) return true;

                    uint pid = 0;
                    Native.GetWindowThreadProcessId(h, out pid);
                    if (pid == 0 || pid == myPid) return true;

                    string app = "";
                    string exe = "";
                    string[] cached;
                    if (ProcessCache.TryGetValue(pid, out cached))
                    {
                        app = cached[0];
                        exe = cached[1];
                    }
                    else
                    {
                        try
                        {
                            Process p = Process.GetProcessById((int)pid);
                            app = p.ProcessName;
                            try { exe = p.MainModule.FileName; } catch { exe = ""; }
                        }
                        catch { }
                        if (app == null) app = "";
                        if (exe == null) exe = "";
                        if (app.Length > 0) ProcessCache[pid] = new string[] { app, exe };
                    }
                    if (app.Length == 0) app = cls;
                    if (app.Length == 0) app = "应用";

                    WindowInfo wi = new WindowInfo();
                    wi.Hwnd = h;
                    wi.Title = title;
                    wi.AppName = app;
                    wi.ExePath = exe;
                    wi.Pid = pid;
                    wi.Minimized = Native.IsIconic(h);
                    list.Add(wi);
                }
                catch { }
                return true;
            }, IntPtr.Zero);

            return list;
        }

        public static Bitmap GetIcon(IntPtr hwnd, string exePath)
        {
            try
            {
                IntPtr res;
                IntPtr hIcon = IntPtr.Zero;

                if (Native.SendMessageTimeout(hwnd, Native.WM_GETICON, new IntPtr(Native.ICON_BIG), IntPtr.Zero, 2, 120, out res) != IntPtr.Zero)
                    hIcon = res;
                if (hIcon == IntPtr.Zero)
                {
                    if (Native.SendMessageTimeout(hwnd, Native.WM_GETICON, new IntPtr(Native.ICON_SMALL2), IntPtr.Zero, 2, 120, out res) != IntPtr.Zero)
                        hIcon = res;
                }
                if (hIcon == IntPtr.Zero)
                {
                    if (Native.SendMessageTimeout(hwnd, Native.WM_GETICON, new IntPtr(Native.ICON_SMALL), IntPtr.Zero, 2, 120, out res) != IntPtr.Zero)
                        hIcon = res;
                }
                if (hIcon == IntPtr.Zero) hIcon = Native.GetClassLongPtr(hwnd, Native.GCL_HICON);
                if (hIcon == IntPtr.Zero) hIcon = Native.GetClassLongPtr(hwnd, Native.GCL_HICONSM);
                if (hIcon != IntPtr.Zero)
                {
                    Icon ic = Icon.FromHandle(hIcon);
                    Bitmap bmp = ic.ToBitmap();
                    return bmp;
                }
            }
            catch { }

            try
            {
                if (!string.IsNullOrEmpty(exePath) && exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(exePath))
                {
                    using (Icon ic = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ic != null) return ic.ToBitmap();
                    }
                }
            }
            catch { }
            return null;
        }
    }
}