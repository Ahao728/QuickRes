// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace QuickRes.Core
{
    [DataContract]
    public sealed class DisplayPreset
    {
        [DataMember]
        public int DisplayIndex { get; set; }

        [DataMember]
        public int Width { get; set; }

        [DataMember]
        public int Height { get; set; }

        [DataMember]
        public int RefreshRate { get; set; }

        [DataMember]
        public int DpiPercent { get; set; }

        public string Label
        {
            get
            {
                return DpiPercent > 0
                    ? string.Format("{0}×{1} @{2}Hz · {3}%", Width, Height, RefreshRate, DpiPercent)
                    : string.Format("{0}×{1} @{2}Hz", Width, Height, RefreshRate);
            }
        }

        public bool Matches(int displayIndex, int width, int height, int hz)
        {
            return DisplayIndex == displayIndex && Width == width && Height == height && RefreshRate == hz;
        }
    }

    [DataContract]
    public sealed class HotkeyBinding
    {
        [DataMember]
        public uint Modifiers { get; set; }

        [DataMember]
        public uint VirtualKey { get; set; }

        public HotkeyBinding() { }

        public HotkeyBinding(uint modifiers, uint vk)
        {
            Modifiers = modifiers;
            VirtualKey = vk;
        }

        public string DisplayLabel
        {
            get { return VirtualKey == 0 ? Strings.T("未设置", "None") : DisplayService.FormatHotkey(Modifiers, VirtualKey); }
        }
    }

    [DataContract]
    public sealed class AppConfig
    {
        [DataMember]
        public int ConfigVersion { get; set; }

        [DataMember]
        public bool RunInBackground { get; set; }

        [DataMember]
        public bool AskOnClose { get; set; }

        [DataMember]
        public bool ConfirmBeforeKeep { get; set; }

        [DataMember]
        public bool ShowAllResolutions { get; set; }

        [DataMember]
        public bool AutoHideOnBlur { get; set; }

        [DataMember]
        public bool EnableGlobalHotkeys { get; set; }

        [DataMember]
        public uint OpenHotkeyModifiers { get; set; }

        [DataMember]
        public uint OpenHotkeyKey { get; set; }

        [DataMember]
        public List<HotkeyBinding> PresetHotkeys { get; set; }

        [DataMember]
        public string ThemeMode { get; set; } // "auto" | "dark" | "light"

        [DataMember]
        public string Language { get; set; } // "auto" | "zh" | "en"

        [DataMember]
        public List<DisplayPreset> Presets { get; set; }

        public AppConfig()
        {
            ConfigVersion = 3;
            RunInBackground = false;
            AskOnClose = true;
            ConfirmBeforeKeep = true;
            ShowAllResolutions = false;
            AutoHideOnBlur = false;
            EnableGlobalHotkeys = true;
            // Default Ctrl+Alt+Q (avoids NVIDIA/AMD Ctrl+Alt+R conflict)
            OpenHotkeyModifiers = NativeDisplay.MOD_CONTROL | NativeDisplay.MOD_ALT;
            OpenHotkeyKey = 0x51; // 'Q'
            PresetHotkeys = CreateDefaultPresetHotkeys();
            ThemeMode = "auto";
            Language = "auto";
            Presets = new List<DisplayPreset>();
        }

        public static List<HotkeyBinding> CreateDefaultPresetHotkeys()
        {
            uint mods = NativeDisplay.MOD_CONTROL | NativeDisplay.MOD_ALT;
            return new List<HotkeyBinding>
            {
                new HotkeyBinding(mods, 0x31), // Ctrl+Alt+1
                new HotkeyBinding(mods, 0x32), // Ctrl+Alt+2
                new HotkeyBinding(mods, 0x33)  // Ctrl+Alt+3
            };
        }

        public void EnsureDefaults()
        {
            if (ConfigVersion < 2)
            {
                AskOnClose = true;
            }
            if (ConfigVersion < 3)
            {
                AutoHideOnBlur = false;
                ConfigVersion = 3;
            }
            if (Presets == null) Presets = new List<DisplayPreset>();
            if (OpenHotkeyKey == 0)
            {
                OpenHotkeyModifiers = NativeDisplay.MOD_CONTROL | NativeDisplay.MOD_ALT;
                OpenHotkeyKey = 0x51;
            }
            if (PresetHotkeys == null || PresetHotkeys.Count < 3)
            {
                var defaults = CreateDefaultPresetHotkeys();
                if (PresetHotkeys == null) PresetHotkeys = new List<HotkeyBinding>();
                while (PresetHotkeys.Count < 3)
                    PresetHotkeys.Add(defaults[PresetHotkeys.Count]);
            }
            if (string.IsNullOrEmpty(ThemeMode)) ThemeMode = "auto";
            if (string.IsNullOrEmpty(Language)) Language = "auto";
        }
    }

    public static class ConfigStore
    {
        private static readonly string AppDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuickRes");

        private static readonly string ConfigPath = Path.Combine(AppDataDir, "config.json");
        private static readonly string ErrorLogPath = Path.Combine(AppDataDir, "error.log");

        private static AppConfig _cached;

        public static AppConfig Current
        {
            get
            {
                if (_cached == null)
                    _cached = Load();
                return _cached;
            }
        }

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                    return new AppConfig();

                byte[] bytes = File.ReadAllBytes(ConfigPath);
                var serializer = new DataContractJsonSerializer(typeof(AppConfig));
                using (var ms = new MemoryStream(bytes))
                {
                    var cfg = serializer.ReadObject(ms) as AppConfig;
                    if (cfg == null) return new AppConfig();
                    cfg.EnsureDefaults();
                    return cfg;
                }
            }
            catch
            {
                return new AppConfig();
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(AppDataDir);
                string tmpPath = ConfigPath + ".tmp";
                var serializer = new DataContractJsonSerializer(typeof(AppConfig));
                using (var ms = new MemoryStream())
                {
                    serializer.WriteObject(ms, Current);
                    File.WriteAllBytes(tmpPath, ms.ToArray());
                }
                if (File.Exists(ConfigPath))
                    File.Delete(ConfigPath);
                File.Move(tmpPath, ConfigPath);
            }
            catch { }
        }

        public static bool TogglePreset(int displayIndex, int width, int height, int hz, int dpiPercent)
        {
            var existing = Current.Presets.FirstOrDefault(p => p.Matches(displayIndex, width, height, hz));
            if (existing != null)
            {
                Current.Presets.Remove(existing);
                Save();
                return false;
            }

            if (Current.Presets.Count >= 6)
                Current.Presets.RemoveAt(Current.Presets.Count - 1);

            Current.Presets.Insert(0, new DisplayPreset
            {
                DisplayIndex = displayIndex,
                Width = width,
                Height = height,
                RefreshRate = hz,
                DpiPercent = dpiPercent
            });
            Save();
            return true;
        }

        public static void LogError(string context, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(AppDataDir);
                string entry = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}: {2}{3}",
                    DateTime.Now, context, ex, Environment.NewLine);
                File.AppendAllText(ErrorLogPath, entry, Encoding.UTF8);
            }
            catch { }
        }

        public static void DeleteUserData()
        {
            try
            {
                if (Directory.Exists(AppDataDir))
                    Directory.Delete(AppDataDir, true);
            }
            catch { }
        }
    }

    public static class ShellIntegration
    {
        private const string ContextMenuKeyPath = @"Software\Classes\Directory\Background\shell\QuickResolutionSwitcher";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AppRunName = "QuickResolutionSwitcher";

        public static string ExePath
        {
            get { return Process.GetCurrentProcess().MainModule.FileName; }
        }

        public static bool IsSystemLightTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath))
                {
                    if (key == null) return false;
                    object val = key.GetValue("AppsUseLightTheme", 0);
                    return Convert.ToInt32(val) == 1;
                }
            }
            catch { return false; }
        }

        public static bool IsContextMenuInstalled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(ContextMenuKeyPath))
                    return key != null;
            }
            catch { return false; }
        }

        public static void SetContextMenuInstalled(bool enable)
        {
            if (enable)
            {
                using (var key = Registry.CurrentUser.CreateSubKey(ContextMenuKeyPath))
                {
                    key.SetValue("", Strings.T("切换分辨率 / 刷新率(&R)", "Switch Resolution / Hz(&R)"));
                    key.SetValue("Icon", string.Format("\"{0}\",0", ExePath));
                    key.SetValue("Position", "Top");
                    using (var cmdKey = key.CreateSubKey("command"))
                    {
                        cmdKey.SetValue("", string.Format("\"{0}\"", ExePath));
                    }
                }
            }
            else
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(ContextMenuKeyPath, false); }
                catch { }
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                    return key != null && key.GetValue(AppRunName) != null;
            }
            catch { return false; }
        }

        public static void SetAutoStartEnabled(bool enable)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (enable)
                    key.SetValue(AppRunName, string.Format("\"{0}\" --tray", ExePath));
                else
                    key.DeleteValue(AppRunName, false);
            }
        }

        public static void UninstallAll()
        {
            SetContextMenuInstalled(false);
            SetAutoStartEnabled(false);
        }
    }
}
