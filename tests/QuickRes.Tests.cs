// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Collections.Generic;
using QuickRes.Core;

namespace QuickRes.Tests
{
    public static class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;

        public static int Main()
        {
            Run("AspectRatio standard resolutions", TestAspectRatios);
            Run("ParseModeSpec valid & invalid specs", TestParseModeSpec);
            Run("DisplayModeInfo tier badges", TestTierBadges);
            Run("MonitorInfo filtering by ratio & search", TestMonitorFiltering);
            Run("DisplayPreset matching & label formatting", TestPresetModel);
            Run("Hotkey formatting (Ctrl/Alt/Shift + key)", TestHotkeyFormatting);

            Console.WriteLine("----------------------------------------");
            Console.WriteLine(string.Format("Tests Passed: {0}, Failed: {1}", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string msg)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(string.Format("{0}: expected '{1}', got '{2}'", msg, expected, actual));
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void TestAspectRatios()
        {
            AssertEqual("16:9", DisplayModeInfo.ComputeAspectRatio(1920, 1080), "1080p");
            AssertEqual("16:9", DisplayModeInfo.ComputeAspectRatio(2560, 1440), "1440p");
            AssertEqual("16:9", DisplayModeInfo.ComputeAspectRatio(1366, 768), "1366x768");
            AssertEqual("16:10", DisplayModeInfo.ComputeAspectRatio(1680, 1050), "1680x1050");
            AssertEqual("4:3", DisplayModeInfo.ComputeAspectRatio(1440, 1080), "1440x1080");
            AssertEqual("21:9", DisplayModeInfo.ComputeAspectRatio(3440, 1440), "3440x1440");
        }

        private static void TestParseModeSpec()
        {
            int w, h, hz;
            AssertTrue(DisplayService.ParseModeSpec("1920x1080@165", out w, out h, out hz), "valid full");
            AssertEqual(1920, w, "w");
            AssertEqual(1080, h, "h");
            AssertEqual(165, hz, "hz");

            AssertTrue(DisplayService.ParseModeSpec("1440×1080@144Hz", out w, out h, out hz), "unicode x & Hz");
            AssertEqual(1440, w, "w2");
            AssertEqual(1080, h, "h2");
            AssertEqual(144, hz, "hz2");

            AssertTrue(DisplayService.ParseModeSpec("2560x1440", out w, out h, out hz), "no hz");
            AssertEqual(0, hz, "hz default 0");

            AssertTrue(!DisplayService.ParseModeSpec("invalid", out w, out h, out hz), "invalid string");
            AssertTrue(!DisplayService.ParseModeSpec("0x1080@60", out w, out h, out hz), "zero width");
        }

        private static void TestTierBadges()
        {
            AssertEqual("4K", new DisplayModeInfo { Width = 3840, Height = 2160 }.TierBadge, "4K");
            AssertEqual("2K", new DisplayModeInfo { Width = 2560, Height = 1440 }.TierBadge, "2K");
            AssertEqual("FHD", new DisplayModeInfo { Width = 1920, Height = 1080 }.TierBadge, "FHD");
            AssertEqual("FHD", new DisplayModeInfo { Width = 1080, Height = 1920 }.TierBadge, "Portrait FHD");
        }

        private static void TestMonitorFiltering()
        {
            var mon = new MonitorInfo { Index = 1, FriendlyName = "Test" };
            mon.SupportedModes.Add(new DisplayModeInfo { Width = 1920, Height = 1080, RefreshRate = 165 });
            mon.SupportedModes.Add(new DisplayModeInfo { Width = 1920, Height = 1080, RefreshRate = 60 });
            mon.SupportedModes.Add(new DisplayModeInfo { Width = 1440, Height = 1080, RefreshRate = 165 });
            mon.SupportedModes.Add(new DisplayModeInfo { Width = 800, Height = 600, RefreshRate = 60 });

            var common = mon.GetResolutionGroups(false, "ALL", null);
            AssertEqual(2, common.Count, "hides 800x600 by default");

            var only43 = mon.GetResolutionGroups(false, "4:3", null);
            AssertEqual(1, only43.Count, "4:3 filter");
            AssertEqual(1440, only43[0].Width, "1440x1080 matched");

            var search = mon.GetResolutionGroups(true, "ALL", "1440");
            AssertEqual(1, search.Count, "search 1440");
        }

        private static void TestPresetModel()
        {
            var p = new DisplayPreset { DisplayIndex = 1, Width = 1440, Height = 1080, RefreshRate = 165, DpiPercent = 125 };
            AssertTrue(p.Matches(1, 1440, 1080, 165), "matches");
            AssertTrue(!p.Matches(1, 1920, 1080, 165), "mismatch");
            AssertEqual("1440×1080 @165Hz · 125%", p.Label, "label with dpi");
        }

        private static void TestHotkeyFormatting()
        {
            AssertEqual("Ctrl+Alt+Q", DisplayService.FormatHotkey(NativeDisplay.MOD_CONTROL | NativeDisplay.MOD_ALT, 0x51), "Ctrl+Alt+Q");
            AssertEqual("Ctrl+Shift+F12", DisplayService.FormatHotkey(NativeDisplay.MOD_CONTROL | NativeDisplay.MOD_SHIFT, 0x7B), "Ctrl+Shift+F12");
        }
    }
}
