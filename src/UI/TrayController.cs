// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Collections.Generic;
using QuickRes.Core;
using WinForms = System.Windows.Forms;

namespace QuickRes.UI
{
    /// <summary>
    /// Lightweight background tray + customizable global hotkey host with per-slot conflict detection.
    /// </summary>
    public sealed class TrayController : IDisposable
    {
        private readonly Action _onShowWindow;
        private readonly Action<int> _onTriggerPresetIndex;
        private readonly Action _onExitApp;
        private WinForms.NotifyIcon _trayIcon;
        private HotkeyWindow _hotkeyWindow;
        private TrayMenuWindow _activeMenu;

        public bool HasOpenHotkeyConflict { get; private set; }
        public bool[] PresetHotkeyConflicts { get; private set; }
        public string HotkeyConflictSummary { get; private set; }

        public TrayController(Action onShowWindow, Action<int> onTriggerPresetIndex, Action onExitApp)
        {
            _onShowWindow = onShowWindow;
            _onTriggerPresetIndex = onTriggerPresetIndex;
            _onExitApp = onExitApp;
            PresetHotkeyConflicts = new bool[3];

            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = Theme.CreateMonitorIcon(),
                Visible = true
            };
            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    if (_onShowWindow != null) _onShowWindow();
                }
                else if (e.Button == WinForms.MouseButtons.Right)
                {
                    ShowModernTrayMenu();
                }
            };

            ReloadHotkeys();
        }

        public void ReloadHotkeys()
        {
            if (_hotkeyWindow != null)
            {
                _hotkeyWindow.Dispose();
                _hotkeyWindow = null;
            }

            ConfigStore.Current.EnsureDefaults();
            HasOpenHotkeyConflict = false;
            PresetHotkeyConflicts = new bool[3];
            HotkeyConflictSummary = null;

            string openLabel = DisplayService.FormatHotkey(
                ConfigStore.Current.OpenHotkeyModifiers,
                ConfigStore.Current.OpenHotkeyKey);

            if (ConfigStore.Current.EnableGlobalHotkeys)
            {
                _hotkeyWindow = new HotkeyWindow(
                    ConfigStore.Current.OpenHotkeyModifiers,
                    ConfigStore.Current.OpenHotkeyKey,
                    ConfigStore.Current.PresetHotkeys,
                    () => { if (_onShowWindow != null) _onShowWindow(); },
                    idx => { if (_onTriggerPresetIndex != null) _onTriggerPresetIndex(idx); });

                HasOpenHotkeyConflict = !_hotkeyWindow.OpenRegistered;
                for (int i = 0; i < 3; i++)
                    PresetHotkeyConflicts[i] = !_hotkeyWindow.PresetRegistered[i];

                if (_hotkeyWindow.FailedLabels.Count > 0)
                {
                    HotkeyConflictSummary = string.Format(
                        Strings.T("热键冲突 ({0})，请在设置中重新录制", "Hotkey conflict ({0})"),
                        string.Join(", ", _hotkeyWindow.FailedLabels.ToArray()));
                }
            }

            if (_trayIcon != null)
            {
                string tip = HasOpenHotkeyConflict
                    ? "QuickRes — " + Strings.T("热键冲突", "Hotkey Conflict")
                    : "QuickRes — " + openLabel;
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }
        }

        public void ShowToast(string message)
        {
            if (_trayIcon != null)
                _trayIcon.ShowBalloonTip(1600, "QuickRes", message, WinForms.ToolTipIcon.Info);
        }

        private void ShowModernTrayMenu()
        {
            if (_activeMenu != null)
            {
                try { _activeMenu.Close(); } catch { }
                _activeMenu = null;
            }

            _activeMenu = new TrayMenuWindow(
                _onShowWindow,
                preset =>
                {
                    int idx = ConfigStore.Current.Presets.IndexOf(preset);
                    if (idx >= 0 && _onTriggerPresetIndex != null)
                        _onTriggerPresetIndex(idx);
                },
                _onExitApp);
            _activeMenu.Closed += (s, e) => { _activeMenu = null; };
            _activeMenu.Show();
            _activeMenu.Activate();
        }

        public void Dispose()
        {
            if (_hotkeyWindow != null)
            {
                _hotkeyWindow.Dispose();
                _hotkeyWindow = null;
            }
            if (_activeMenu != null)
            {
                try { _activeMenu.Close(); } catch { }
                _activeMenu = null;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                if (_trayIcon.Icon != null) _trayIcon.Icon.Dispose();
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }

        private sealed class HotkeyWindow : WinForms.NativeWindow, IDisposable
        {
            private const int HK_OPEN = 9001;
            private const int HK_PRESET_BASE = 9002;

            private readonly Action _onOpen;
            private readonly Action<int> _onPreset;

            public bool OpenRegistered { get; private set; }
            public bool[] PresetRegistered { get; private set; }
            public List<string> FailedLabels { get; private set; }

            public HotkeyWindow(uint openModifiers, uint openVk, List<HotkeyBinding> presetBindings, Action onOpen, Action<int> onPreset)
            {
                _onOpen = onOpen;
                _onPreset = onPreset;
                PresetRegistered = new bool[] { true, true, true };
                FailedLabels = new List<string>();
                CreateHandle(new WinForms.CreateParams());

                if (openVk != 0)
                {
                    OpenRegistered = NativeDisplay.RegisterHotKey(
                        Handle, HK_OPEN, openModifiers | NativeDisplay.MOD_NOREPEAT, openVk);
                    if (!OpenRegistered)
                        FailedLabels.Add(DisplayService.FormatHotkey(openModifiers, openVk));
                }
                else
                {
                    OpenRegistered = true;
                }

                for (int i = 0; i < 3; i++)
                {
                    if (presetBindings != null && i < presetBindings.Count && presetBindings[i].VirtualKey != 0)
                    {
                        var b = presetBindings[i];
                        bool ok = NativeDisplay.RegisterHotKey(
                            Handle, HK_PRESET_BASE + i, b.Modifiers | NativeDisplay.MOD_NOREPEAT, b.VirtualKey);
                        PresetRegistered[i] = ok;
                        if (!ok) FailedLabels.Add(b.DisplayLabel);
                    }
                }
            }

            protected override void WndProc(ref WinForms.Message m)
            {
                if (m.Msg == NativeDisplay.WM_HOTKEY)
                {
                    int id = m.WParam.ToInt32();
                    if (id == HK_OPEN && _onOpen != null) _onOpen();
                    else if (id >= HK_PRESET_BASE && id < HK_PRESET_BASE + 3 && _onPreset != null)
                        _onPreset(id - HK_PRESET_BASE);
                }
                base.WndProc(ref m);
            }

            public void Dispose()
            {
                if (Handle != IntPtr.Zero)
                {
                    NativeDisplay.UnregisterHotKey(Handle, HK_OPEN);
                    for (int i = 0; i < 3; i++)
                        NativeDisplay.UnregisterHotKey(Handle, HK_PRESET_BASE + i);
                    DestroyHandle();
                }
            }
        }
    }
}
