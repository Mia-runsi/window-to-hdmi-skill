using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowRelay
{
    public class DisplayInfo
    {
        public string DeviceName = "";
        public string FriendlyName = "";
        public string Technology = "";
        public Rectangle Bounds;
        public bool IsPrimary;
        public string ShortTitle = "";
        public string Title = "";
    }

    internal static class DisplayService
    {
        // ---------------- Win32 display config ----------------
        private const uint QDC_ONLY_ACTIVE_PATHS = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public uint refreshRateNumerator;
            public uint refreshRateDenominator;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)] public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            public uint type;
            public uint size;
            public LUID adapterId;
            public uint id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            public uint flags;
            public uint outputTechnology;
            public ushort edidManufactureId;
            public ushort edidProductCodeId;
            public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
        }

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
            ref uint numModeInfoArrayElements, IntPtr modeInfoArray, out uint currentTopologyId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME deviceName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME deviceName);

        private class Meta
        {
            public string Friendly = "";
            public string Tech = "";
        }

        private static Dictionary<string, Meta> QueryMeta()
        {
            Dictionary<string, Meta> result = new Dictionary<string, Meta>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint numPaths = 0, numModes = 0;
                int err = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out numPaths, out numModes);
                if (err != 0 || numPaths == 0) return result;

                DISPLAYCONFIG_PATH_INFO[] paths = new DISPLAYCONFIG_PATH_INFO[numPaths];
                IntPtr modeBuf = Marshal.AllocHGlobal((int)(numModes * 64));
                try
                {
                    uint pCount = numPaths;
                    uint mCount = numModes;
                    uint topology = 0;
                    err = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pCount, paths, ref mCount, modeBuf, out topology);
                    if (err != 0) return result;

                    for (int i = 0; i < pCount; i++)
                    {
                        DISPLAYCONFIG_PATH_INFO p = paths[i];
                        string gdi = "";
                        try
                        {
                            DISPLAYCONFIG_SOURCE_DEVICE_NAME sn = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                            sn.header.type = 1; // GET_SOURCE_NAME
                            sn.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                            sn.header.adapterId = p.sourceInfo.adapterId;
                            sn.header.id = p.sourceInfo.id;
                            sn.viewGdiDeviceName = "";
                            if (DisplayConfigGetDeviceInfo(ref sn) == 0)
                                gdi = sn.viewGdiDeviceName ?? "";
                        }
                        catch { }

                        string friendly = "";
                        string tech = "";
                        try
                        {
                            DISPLAYCONFIG_TARGET_DEVICE_NAME tn = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
                            tn.header.type = 2; // GET_TARGET_NAME
                            tn.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME));
                            tn.header.adapterId = p.targetInfo.adapterId;
                            tn.header.id = p.targetInfo.id;
                            tn.monitorFriendlyDeviceName = "";
                            tn.monitorDevicePath = "";
                            if (DisplayConfigGetDeviceInfo(ref tn) == 0)
                            {
                                friendly = (tn.monitorFriendlyDeviceName ?? "").Trim();
                                tech = TechName((uint)(tn.outputTechnology & 0xFFFF));
                            }
                        }
                        catch { }

                        if (gdi.Length > 0)
                        {
                            Meta m = new Meta();
                            m.Friendly = friendly;
                            m.Tech = tech;
                            result[gdi] = m;
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(modeBuf);
                }
            }
            catch { }
            return result;
        }

        private static string TechName(uint tech)
        {
            switch (tech)
            {
                case 0: return "VGA";
                case 4: return "DVI";
                case 5: return "HDMI";
                case 10:
                case 11: return "DisplayPort";
                case 15: return "无线显示";
                case 16: return "内置屏";
                default: return "";
            }
        }

        public static List<DisplayInfo> GetAll()
        {
            List<DisplayInfo> list = new List<DisplayInfo>();
            Screen[] screens = Screen.AllScreens;
            Dictionary<string, Meta> meta = QueryMeta();

            int extIndex = 0;
            for (int i = 0; i < screens.Length; i++)
            {
                Screen sc = screens[i];
                DisplayInfo d = new DisplayInfo();
                d.DeviceName = sc.DeviceName;
                d.Bounds = sc.Bounds;
                d.IsPrimary = sc.Primary;

                Meta m;
                if (meta.TryGetValue(sc.DeviceName, out m))
                {
                    d.FriendlyName = m.Friendly;
                    d.Technology = m.Tech;
                }

                string role;
                if (d.IsPrimary) role = "主屏";
                else { extIndex++; role = "扩展屏 " + extIndex; }

                d.ShortTitle = role;
                if (d.Technology.Length > 0) d.ShortTitle += " · " + d.Technology;
                d.ShortTitle += " · " + d.Bounds.Width + "×" + d.Bounds.Height;
                if (d.FriendlyName.Length > 0) d.ShortTitle += " · " + d.FriendlyName;

                d.Title = "投到：" + d.ShortTitle;
                if (d.IsPrimary) d.Title += "（主屏）";
                list.Add(d);
            }
            return list;
        }
    }
}