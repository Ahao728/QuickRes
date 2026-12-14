// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace QuickRes.Core
{
    public sealed class DisplayModeInfo
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int RefreshRate { get; set; }
        public int BitsPerPel { get; set; }
        public int Orientation { get; set; }
        internal DEVMODE RawMode { get; set; }

        public string ResolutionKey
        {
            get { return string.Format("{0}x{1}", Width, Height); }
        }

        public string ResolutionLabel
        {
            get { return string.Format("{0} × {1}", Width, Height); }
        }

        public string DisplayText
        {
            get { return string.Format("{0} × {1} @ {2} Hz", Width, Height, RefreshRate); }
        }

        public string TierBadge
        {
            get
            {
                int longEdge = Math.Max(Width, Height);
                int shortEdge = Math.Min(Width, Height);
                if (longEdge >= 3840 && shortEdge >= 2160) return "4K";
                if (longEdge >= 3440 && shortEdge >= 1440) return "UWQHD";
                if (longEdge == 2560 && shortEdge == 1440) return "2K";
                if (longEdge == 2560 && shortEdge == 1600) return "2.5K";
                if (longEdge == 1920 && shortEdge == 1080) return "FHD";
                if (longEdge == 1920 && shortEdge == 1200) return "WUXGA";
                if (longEdge == 1280 && shortEdge == 720) return "HD";
                return null;
            }
        }

        public string AspectRatio
        {
            get { return ComputeAspectRatio(Width, Height); }
        }

        public static string ComputeAspectRatio(int width, int height)
        {
            if (width <= 0 || height <= 0) return "";
            int g = Gcd(width, height);
            int rw = width / g;
            int rh = height / g;
            if (rw == 8 && rh == 5) return "16:10";
            if (rw == 64 && rh == 27) return "21:9";
            if (rw == 43 && rh == 18) return "21:9";
            if (rw == 683 && rh == 384) return "16:9";
            if (rw > 32)
            {
                double ratio = (double)width / height;
                if (Math.Abs(ratio - 16.0 / 9.0) < 0.03) return "16:9";
                if (Math.Abs(ratio - 16.0 / 10.0) < 0.03) return "16:10";
                if (Math.Abs(ratio - 21.0 / 9.0) < 0.05) return "21:9";
                if (Math.Abs(ratio - 32.0 / 9.0) < 0.05) return "32:9";
                if (Math.Abs(ratio - 4.0 / 3.0) < 0.03) return "4:3";
            }
            return string.Format("{0}:{1}", rw, rh);
        }

        private static int Gcd(int a, int b)
        {
            while (b != 0)
            {
                int t = a % b;
                a = b;
                b = t;
            }
            return a == 0 ? 1 : a;
        }
    }

    public sealed class ResolutionGroup
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public string AspectRatio { get; set; }
        public string TierBadge { get; set; }
        public List<DisplayModeInfo> Modes { get; private set; }

        public ResolutionGroup()
        {
            Modes = new List<DisplayModeInfo>();
        }
    }

    public sealed class DpiScaleInfo
    {
        public int CurrentPercent { get; set; }
        public int RecommendedPercent { get; set; }
        public int[] SupportedPercents { get; set; }

        public DpiScaleInfo()
        {
            SupportedPercents = new int[0];
        }
    }

    public sealed class MonitorInfo
    {
        public int Index { get; set; }
        public string DeviceName { get; set; }
        public string FriendlyName { get; set; }
        public bool IsPrimary { get; set; }
        public DisplayModeInfo CurrentMode { get; set; }
        public DpiScaleInfo DpiInfo { get; set; }
        public List<DisplayModeInfo> SupportedModes { get; private set; }

        public MonitorInfo()
        {
            SupportedModes = new List<DisplayModeInfo>();
        }

        public string ShortTitle
        {
            get
            {
                return IsPrimary
                    ? string.Format(Strings.T("显示器 {0} · 主屏", "Display {0} · Main"), Index)
                    : string.Format(Strings.T("显示器 {0}", "Display {0}"), Index);
            }
        }

        public string Title
        {
            get
            {
                string tag = IsPrimary ? Strings.T(" (主显示器)", " (Primary)") : "";
                return string.Format(Strings.T("显示器 {0}: {1}{2}", "Display {0}: {1}{2}"), Index, FriendlyName, tag);
            }
        }

        public List<ResolutionGroup> GetResolutionGroups(bool includeAll, string ratioFilter, string searchQuery)
        {
            var dict = new Dictionary<string, ResolutionGroup>();
            foreach (var m in SupportedModes)
            {
                bool isCurrent = CurrentMode != null &&
                                 m.Width == CurrentMode.Width &&
                                 m.Height == CurrentMode.Height;

                if (!includeAll && !isCurrent && (Math.Max(m.Width, m.Height) < 1024 || Math.Min(m.Width, m.Height) < 600))
                    continue;

                ResolutionGroup grp;
                if (!dict.TryGetValue(m.ResolutionKey, out grp))
                {
                    grp = new ResolutionGroup
                    {
                        Width = m.Width,
                        Height = m.Height,
                        AspectRatio = m.AspectRatio,
                        TierBadge = m.TierBadge
                    };
                    dict[m.ResolutionKey] = grp;
                }
                grp.Modes.Add(m);
            }

            foreach (var grp in dict.Values)
            {
                grp.Modes.Sort((a, b) => b.RefreshRate.CompareTo(a.RefreshRate));
            }

            IEnumerable<ResolutionGroup> seq = dict.Values;
            if (!string.IsNullOrEmpty(ratioFilter) && ratioFilter != "ALL")
            {
                seq = seq.Where(g => string.Equals(g.AspectRatio, ratioFilter, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string q = searchQuery.Trim().ToLowerInvariant().Replace("×", "x");
                seq = seq.Where(g =>
                    string.Format("{0}x{1}", g.Width, g.Height).Contains(q) ||
                    (g.AspectRatio != null && g.AspectRatio.ToLowerInvariant().Contains(q)) ||
                    (g.TierBadge != null && g.TierBadge.ToLowerInvariant().Contains(q)) ||
                    g.Modes.Any(m => m.RefreshRate.ToString().Contains(q)));
            }

            var list = seq.ToList();
            list.Sort((a, b) =>
            {
                long areaA = (long)a.Width * a.Height;
                long areaB = (long)b.Width * b.Height;
                int cmp = areaB.CompareTo(areaA);
                if (cmp != 0) return cmp;
                return b.Width.CompareTo(a.Width);
            });
            return list;
        }
    }

    public static class DisplayService
    {
        private static readonly int[] StandardDpiPercents = new int[] { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

        public static List<MonitorInfo> GetMonitors()
        {
            var result = new List<MonitorInfo>();
            uint devNum = 0;
            int displayIndex = 1;

            while (true)
            {
                var dd = new DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!NativeDisplay.EnumDisplayDevices(null, devNum, ref dd, 0))
                    break;
                devNum++;

                if ((dd.StateFlags & NativeDisplay.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0)
                    continue;

                string friendly = dd.DeviceString;
                var monitorDd = new DISPLAY_DEVICE();
                monitorDd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (NativeDisplay.EnumDisplayDevices(dd.DeviceName, 0, ref monitorDd, 0))
                {
                    if (!string.IsNullOrEmpty(monitorDd.DeviceString))
                        friendly = monitorDd.DeviceString;
                }

                var info = new MonitorInfo
                {
                    Index = displayIndex++,
                    DeviceName = dd.DeviceName,
                    FriendlyName = friendly,
                    IsPrimary = (dd.StateFlags & NativeDisplay.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0,
                    DpiInfo = GetMonitorDpiScale(dd.DeviceName)
                };

                var currentDm = new DEVMODE();
                currentDm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (NativeDisplay.EnumDisplaySettingsEx(dd.DeviceName, NativeDisplay.ENUM_CURRENT_SETTINGS, ref currentDm, 0))
                {
                    info.CurrentMode = new DisplayModeInfo
                    {
                        Width = currentDm.dmPelsWidth,
                        Height = currentDm.dmPelsHeight,
                        RefreshRate = currentDm.dmDisplayFrequency,
                        BitsPerPel = currentDm.dmBitsPerPel,
                        Orientation = currentDm.dmDisplayOrientation,
                        RawMode = currentDm
                    };
                }

                var seen = new HashSet<string>();
                int modeNum = 0;
                while (true)
                {
                    var dm = new DEVMODE();
                    dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                    if (!NativeDisplay.EnumDisplaySettingsEx(dd.DeviceName, modeNum, ref dm, 0))
                        break;
                    modeNum++;

                    if (dm.dmBitsPerPel != 32)
                        continue;

                    string key = string.Format("{0}x{1}@{2}", dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency);
                    if (!seen.Add(key))
                        continue;

                    info.SupportedModes.Add(new DisplayModeInfo
                    {
                        Width = dm.dmPelsWidth,
                        Height = dm.dmPelsHeight,
                        RefreshRate = dm.dmDisplayFrequency,
                        BitsPerPel = dm.dmBitsPerPel,
                        Orientation = dm.dmDisplayOrientation,
                        RawMode = dm
                    });
                }

                result.Add(info);
            }

            return result;
        }

        public static bool ParseModeSpec(string spec, out int width, out int height, out int hz)
        {
            width = 0;
            height = 0;
            hz = 0;
            if (string.IsNullOrWhiteSpace(spec)) return false;

            string[] parts = spec.Trim().ToLowerInvariant().Replace("×", "x").Split('@');
            string[] wh = parts[0].Split('x');
            if (wh.Length != 2 || !int.TryParse(wh[0], out width) || !int.TryParse(wh[1], out height))
                return false;
            if (width <= 0 || height <= 0) return false;

            if (parts.Length > 1)
            {
                string hzStr = parts[1].Replace("hz", "").Trim();
                if (!int.TryParse(hzStr, out hz) || hz < 0) return false;
            }
            return true;
        }

        public static string ApplyMode(string deviceName, DisplayModeInfo target, out bool success)
        {
            DEVMODE dm = target.RawMode;
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmFields = NativeDisplay.DM_PELSWIDTH |
                          NativeDisplay.DM_PELSHEIGHT |
                          NativeDisplay.DM_DISPLAYFREQUENCY |
                          NativeDisplay.DM_BITSPERPEL;

            int testRes = NativeDisplay.ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, NativeDisplay.CDS_TEST, IntPtr.Zero);
            if (testRes != NativeDisplay.DISP_CHANGE_SUCCESSFUL && testRes != NativeDisplay.DISP_CHANGE_RESTART)
            {
                success = false;
                return string.Format(Strings.T("系统不支持该显示模式 (错误码: {0})", "Unsupported mode (code: {0})"), testRes);
            }

            int res = NativeDisplay.ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, NativeDisplay.CDS_UPDATEREGISTRY, IntPtr.Zero);
            if (res == NativeDisplay.DISP_CHANGE_SUCCESSFUL)
            {
                success = true;
                return Strings.T("切换成功", "Switched");
            }
            if (res == NativeDisplay.DISP_CHANGE_RESTART)
            {
                success = true;
                return Strings.T("设置已保存，可能需要重启生效", "Saved (restart may be required)");
            }

            success = false;
            return string.Format(Strings.T("切换失败 (错误码: {0})", "Failed (code: {0})"), res);
        }

        public static string ApplyOrientation(MonitorInfo mon, int targetOrientation, out bool success)
        {
            if (mon == null || mon.CurrentMode == null)
            {
                success = false;
                return Strings.T("未获取到当前显示模式", "Current mode unavailable");
            }

            DEVMODE dm = mon.CurrentMode.RawMode;
            bool curPortrait = (dm.dmDisplayOrientation == NativeDisplay.DMDO_90 || dm.dmDisplayOrientation == NativeDisplay.DMDO_270);
            bool dstPortrait = (targetOrientation == NativeDisplay.DMDO_90 || targetOrientation == NativeDisplay.DMDO_270);

            if (curPortrait != dstPortrait)
            {
                int tmp = dm.dmPelsWidth;
                dm.dmPelsWidth = dm.dmPelsHeight;
                dm.dmPelsHeight = tmp;
            }

            dm.dmDisplayOrientation = targetOrientation;
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmFields = NativeDisplay.DM_PELSWIDTH | NativeDisplay.DM_PELSHEIGHT | NativeDisplay.DM_DISPLAYORIENTATION;

            int res = NativeDisplay.ChangeDisplaySettingsEx(mon.DeviceName, ref dm, IntPtr.Zero, NativeDisplay.CDS_UPDATEREGISTRY, IntPtr.Zero);
            success = (res == NativeDisplay.DISP_CHANGE_SUCCESSFUL);
            return success
                ? Strings.T("屏幕方向已切换", "Orientation updated")
                : string.Format(Strings.T("旋转失败 (错误码: {0})", "Rotation failed (code: {0})"), res);
        }

        public static string FormatHotkey(uint modifiers, uint vk)
        {
            var parts = new List<string>();
            if ((modifiers & NativeDisplay.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & NativeDisplay.MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & NativeDisplay.MOD_SHIFT) != 0) parts.Add("Shift");

            string keyName;
            if (vk >= 0x30 && vk <= 0x39) keyName = ((char)vk).ToString();
            else if (vk >= 0x41 && vk <= 0x5A) keyName = ((char)vk).ToString();
            else if (vk >= 0x70 && vk <= 0x7B) keyName = "F" + (vk - 0x6F);
            else keyName = string.Format("0x{0:X}", vk);

            parts.Add(keyName);
            return string.Join("+", parts.ToArray());
        }

        public static string OrientationLabel(int orient)
        {
            switch (orient)
            {
                case NativeDisplay.DMDO_90: return Strings.T("竖屏 (90°)", "Portrait (90°)");
                case NativeDisplay.DMDO_180: return Strings.T("倒置横屏 (180°)", "Landscape Flipped (180°)");
                case NativeDisplay.DMDO_270: return Strings.T("竖屏 (270°)", "Portrait (270°)");
                default: return Strings.T("横屏 (0°)", "Landscape (0°)");
            }
        }

        public static bool SwitchOrientationWithConfirmation(
            MonitorInfo mon,
            int targetOrientation,
            bool requireConfirm,
            Func<string, string, string, bool> confirmCallback,
            out string statusMessage)
        {
            if (mon == null || mon.CurrentMode == null)
            {
                statusMessage = Strings.T("未获取到当前显示模式", "Current mode unavailable");
                return false;
            }

            int oldOrientation = mon.CurrentMode.Orientation;
            if (oldOrientation == targetOrientation)
            {
                statusMessage = Strings.T("已处于当前方向", "Already in this orientation");
                return true;
            }

            bool ok;
            statusMessage = ApplyOrientation(mon, targetOrientation, out ok);
            if (!ok) return false;

            if (requireConfirm && confirmCallback != null)
            {
                bool keep = confirmCallback(mon.Title, OrientationLabel(oldOrientation), OrientationLabel(targetOrientation));
                if (!keep)
                {
                    // Refresh monitor info so width/height reflect rotated state before reverting
                    var refreshed = GetMonitors().FirstOrDefault(m => string.Equals(m.DeviceName, mon.DeviceName, StringComparison.OrdinalIgnoreCase)) ?? mon;
                    bool revertOk;
                    ApplyOrientation(refreshed, oldOrientation, out revertOk);
                    statusMessage = Strings.T("已恢复方向: ", "Reverted orientation: ") + OrientationLabel(oldOrientation);
                    return false;
                }
            }

            statusMessage = Strings.T("已切换方向: ", "Orientation: ") + OrientationLabel(targetOrientation);
            return true;
        }

        public static bool SwitchDpiWithConfirmation(
            MonitorInfo mon,
            int targetPercent,
            bool requireConfirm,
            Func<string, string, string, bool> confirmCallback,
            out string statusMessage)
        {
            if (mon == null || mon.DpiInfo == null)
            {
                statusMessage = Strings.T("当前显示器不支持缩放调整", "DPI scaling unavailable");
                return false;
            }

            int oldPercent = mon.DpiInfo.CurrentPercent;
            if (oldPercent == targetPercent)
            {
                statusMessage = string.Format(Strings.T("当前缩放已是 {0}%", "Already at {0}%"), targetPercent);
                return true;
            }

            if (!SetMonitorDpiScale(mon.DeviceName, targetPercent))
            {
                statusMessage = Strings.T("DPI 缩放设置失败", "Failed to set DPI scale");
                return false;
            }

            if (requireConfirm && confirmCallback != null)
            {
                bool keep = confirmCallback(
                    mon.Title,
                    string.Format(Strings.T("缩放 {0}%", "Scale {0}%"), oldPercent),
                    string.Format(Strings.T("缩放 {0}%", "Scale {0}%"), targetPercent));
                if (!keep)
                {
                    SetMonitorDpiScale(mon.DeviceName, oldPercent);
                    statusMessage = string.Format(Strings.T("已恢复缩放至 {0}%", "Reverted DPI to {0}%"), oldPercent);
                    return false;
                }
            }

            statusMessage = string.Format(Strings.T("已将缩放调整为 {0}%", "DPI scale set to {0}%"), targetPercent);
            return true;
        }

        /// <summary>
        /// Unified mode + optional DPI switch with safety confirmation callback (Single Source of Truth).
        /// </summary>
        public static bool SwitchWithConfirmation(
            MonitorInfo mon,
            DisplayModeInfo target,
            int? targetDpiPercent,
            bool requireConfirm,
            Func<string, string, string, bool> confirmCallback,
            out string statusMessage)
        {
            DisplayModeInfo oldMode = mon.CurrentMode;
            int oldDpi = mon.DpiInfo != null ? mon.DpiInfo.CurrentPercent : 0;

            bool ok;
            statusMessage = ApplyMode(mon.DeviceName, target, out ok);
            if (!ok) return false;

            if (targetDpiPercent.HasValue && targetDpiPercent.Value > 0)
            {
                SetMonitorDpiScale(mon.DeviceName, targetDpiPercent.Value);
            }

            if (requireConfirm && oldMode != null && confirmCallback != null)
            {
                bool keep = confirmCallback(mon.Title, oldMode.DisplayText, target.DisplayText);
                if (!keep)
                {
                    bool revertOk;
                    ApplyMode(mon.DeviceName, oldMode, out revertOk);
                    if (targetDpiPercent.HasValue && oldDpi > 0)
                        SetMonitorDpiScale(mon.DeviceName, oldDpi);
                    statusMessage = Strings.T("已恢复至 ", "Reverted to ") + oldMode.DisplayText;
                    return false;
                }
            }

            statusMessage = Strings.T("已切换至 ", "Switched to ") + target.DisplayText;
            return true;
        }

        public static DpiScaleInfo GetMonitorDpiScale(string gdiDeviceName)
        {
            try
            {
                LUID adapterId;
                uint sourceId;
                if (!FindSourceIds(gdiDeviceName, out adapterId, out sourceId))
                    return null;

                var req = new DISPLAYCONFIG_GET_DPI_SCALE();
                req.header.type = NativeDisplay.DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE;
                req.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_GET_DPI_SCALE));
                req.header.adapterId = adapterId;
                req.header.id = sourceId;

                if (NativeDisplay.DisplayConfigGetDeviceInfo(ref req) != 0)
                    return null;

                int recommendedIdx = -req.minScaleRel;
                int currentIdx = recommendedIdx + req.curScaleRel;
                int maxIdx = recommendedIdx + req.maxScaleRel;

                if (recommendedIdx < 0 || recommendedIdx >= StandardDpiPercents.Length)
                    return null;
                if (currentIdx < 0 || currentIdx >= StandardDpiPercents.Length)
                    currentIdx = recommendedIdx;
                if (maxIdx >= StandardDpiPercents.Length)
                    maxIdx = StandardDpiPercents.Length - 1;

                var supported = new List<int>();
                for (int i = 0; i <= maxIdx; i++)
                    supported.Add(StandardDpiPercents[i]);

                return new DpiScaleInfo
                {
                    CurrentPercent = StandardDpiPercents[currentIdx],
                    RecommendedPercent = StandardDpiPercents[recommendedIdx],
                    SupportedPercents = supported.ToArray()
                };
            }
            catch
            {
                return null;
            }
        }

        public static bool SetMonitorDpiScale(string gdiDeviceName, int targetPercent)
        {
            try
            {
                LUID adapterId;
                uint sourceId;
                if (!FindSourceIds(gdiDeviceName, out adapterId, out sourceId))
                    return false;

                var getReq = new DISPLAYCONFIG_GET_DPI_SCALE();
                getReq.header.type = NativeDisplay.DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE;
                getReq.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_GET_DPI_SCALE));
                getReq.header.adapterId = adapterId;
                getReq.header.id = sourceId;

                if (NativeDisplay.DisplayConfigGetDeviceInfo(ref getReq) != 0)
                    return false;

                int recommendedIdx = -getReq.minScaleRel;
                int targetIdx = Array.IndexOf(StandardDpiPercents, targetPercent);
                if (targetIdx < 0) return false;

                var setReq = new DISPLAYCONFIG_SET_DPI_SCALE();
                setReq.header.type = NativeDisplay.DISPLAYCONFIG_DEVICE_INFO_SET_DPI_SCALE;
                setReq.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SET_DPI_SCALE));
                setReq.header.adapterId = adapterId;
                setReq.header.id = sourceId;
                setReq.scaleRel = targetIdx - recommendedIdx;

                return NativeDisplay.DisplayConfigSetDeviceInfo(ref setReq) == 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool FindSourceIds(string gdiDeviceName, out LUID adapterId, out uint sourceId)
        {
            adapterId = new LUID();
            sourceId = 0;

            uint pathCount, modeCount;
            if (NativeDisplay.GetDisplayConfigBufferSizes(NativeDisplay.QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount) != 0)
                return false;

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            if (NativeDisplay.QueryDisplayConfig(NativeDisplay.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                return false;

            for (int i = 0; i < pathCount; i++)
            {
                var srcName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                srcName.header.type = NativeDisplay.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                srcName.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                srcName.header.adapterId = paths[i].sourceInfo.adapterId;
                srcName.header.id = paths[i].sourceInfo.id;

                if (NativeDisplay.DisplayConfigGetDeviceInfo(ref srcName) == 0)
                {
                    if (string.Equals(srcName.viewGdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        adapterId = paths[i].sourceInfo.adapterId;
                        sourceId = paths[i].sourceInfo.id;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
