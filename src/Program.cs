// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Linq;
using System.Threading;
using System.Windows;
using QuickRes.Core;
using QuickRes.UI;

namespace QuickRes
{
    public static class Program
    {
        private const string InstanceMutexName = "QuickRes_SingleInstance_Mutex_v2";
        private const string WakeEventName = "QuickRes_WakeWindow_Event_v2";

        private static TrayController _tray;
        private static MainWindow _mainWindow;
        private static bool _forceExit = false;

        [STAThread]
        public static int Main(string[] args)
        {
            NativeDisplay.EnableDpiAwareness();

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                if (ex != null) ConfigStore.LogError("UnhandledException", ex);
            };

            bool modeTray = false;
            bool modeList = false;
            bool modeInstallMenu = false;
            bool modeUninstallMenu = false;
            bool modeUninstallAll = false;
            string setSpec = null;
            int displayIndex = 1;
            int dpiPercent = 0;
            bool noConfirm = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--tray" || a == "-t") modeTray = true;
                else if (a == "--list" || a == "-l") modeList = true;
                else if (a == "--install-menu") modeInstallMenu = true;
                else if (a == "--uninstall-menu") modeUninstallMenu = true;
                else if (a == "--uninstall") modeUninstallAll = true;
                else if (a == "--no-confirm") noConfirm = true;
                else if ((a == "--set" || a == "-s") && i + 1 < args.Length) setSpec = args[++i];
                else if ((a == "--display" || a == "-d") && i + 1 < args.Length) int.TryParse(args[++i], out displayIndex);
                else if (a == "--dpi" && i + 1 < args.Length) int.TryParse(args[++i], out dpiPercent);
            }

            if (modeInstallMenu) { ShellIntegration.SetContextMenuInstalled(true); return 0; }
            if (modeUninstallMenu) { ShellIntegration.SetContextMenuInstalled(false); return 0; }
            if (modeUninstallAll)
            {
                ShellIntegration.UninstallAll();
                ConfigStore.DeleteUserData();
                return 0;
            }

            if (modeList)
            {
                NativeDisplay.AttachConsole(NativeDisplay.ATTACH_PARENT_PROCESS);
                PrintDisplayList();
                return 0;
            }

            if (!string.IsNullOrEmpty(setSpec))
            {
                NativeDisplay.AttachConsole(NativeDisplay.ATTACH_PARENT_PROCESS);
                return RunCliSet(setSpec, displayIndex, dpiPercent, noConfirm);
            }

            bool createdNew;
            using (var mutex = new Mutex(true, InstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var wake = EventWaitHandle.OpenExisting(WakeEventName))
                            wake.Set();
                    }
                    catch { }
                    return 0;
                }

                using (var wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName))
                using (var exitEvent = new ManualResetEvent(false))
                {
                    return RunGuiApplication(modeTray, wakeEvent, exitEvent);
                }
            }
        }

        private static int RunGuiApplication(bool startMinimizedInTray, EventWaitHandle wakeEvent, ManualResetEvent exitEvent)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) =>
            {
                ConfigStore.LogError("DispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };

            if (startMinimizedInTray && !ConfigStore.Current.RunInBackground)
            {
                ConfigStore.Current.RunInBackground = true;
                ConfigStore.Save();
            }

            // Zero-polling blocking wait thread (0% idle CPU wakeups)
            var waitHandles = new WaitHandle[] { wakeEvent, exitEvent };
            var listenerThread = new Thread(() =>
            {
                while (true)
                {
                    int idx = WaitHandle.WaitAny(waitHandles);
                    if (idx == 1) break; // exitEvent signaled
                    if (idx == 0 && app.Dispatcher != null)
                    {
                        app.Dispatcher.BeginInvoke(new Action(ShowOrToggleMainWindow));
                    }
                }
            });
            listenerThread.IsBackground = true;
            listenerThread.Start();

            SyncTrayState(ConfigStore.Current.RunInBackground, app);

            if (!startMinimizedInTray)
            {
                ShowOrToggleMainWindow();
            }
            else
            {
                NativeDisplay.TrimWorkingSet();
            }

            app.Exit += (s, e) =>
            {
                exitEvent.Set();
                DisposeTray();
            };

            app.Run();
            return 0;
        }

        private static void SyncTrayState(bool enableBackground, Application app)
        {
            if (enableBackground)
            {
                if (_tray == null)
                {
                    _tray = new TrayController(
                        ShowOrToggleMainWindow,
                        TriggerPresetByIndex,
                        () =>
                        {
                            _forceExit = true;
                            DisposeTray();
                            if (_mainWindow != null) _mainWindow.Close();
                            app.Shutdown();
                        });
                }
            }
            else
            {
                DisposeTray();
            }
        }

        private static void DisposeTray()
        {
            if (_tray != null)
            {
                _tray.Dispose();
                _tray = null;
            }
        }

        private static void TriggerPresetByIndex(int index)
        {
            var presets = ConfigStore.Current.Presets;
            if (presets == null || index < 0 || index >= presets.Count) return;

            var preset = presets[index];
            var monitors = DisplayService.GetMonitors();
            var mon = monitors.FirstOrDefault(m => m.Index == preset.DisplayIndex) ?? monitors.FirstOrDefault();
            if (mon == null) return;

            var mode = mon.SupportedModes.FirstOrDefault(m =>
                m.Width == preset.Width && m.Height == preset.Height && m.RefreshRate == preset.RefreshRate);
            if (mode == null) return;

            string msg;
            bool ok = DisplayService.SwitchWithConfirmation(
                mon,
                mode,
                preset.DpiPercent > 0 ? (int?)preset.DpiPercent : null,
                ConfigStore.Current.ConfirmBeforeKeep,
                (title, oldText, newText) =>
                {
                    var dlg = new ConfirmRevertWindow(title, oldText, newText);
                    dlg.ShowDialog();
                    return dlg.KeepChanges;
                },
                out msg);

            if (ok && _tray != null)
                _tray.ShowToast(msg);
            if (_mainWindow != null)
                _mainWindow.RefreshData();
        }

        private static void ShowOrToggleMainWindow()
        {
            ShowOrToggleMainWindow(null, false, null, false);
        }

        private static void ShowOrToggleMainWindow(Rect? preserveBounds, bool preserveMaximized, Rect? preserveRestoreBounds, bool openInSettings)
        {
            var app = Application.Current;
            if (app == null) return;

            if (_mainWindow != null)
            {
                if (_mainWindow.WindowState == WindowState.Minimized)
                    _mainWindow.WindowState = WindowState.Normal;
                _mainWindow.Activate();
                return;
            }

            bool recreateForTheme = false;
            Rect capturedBounds = new Rect();
            bool capturedMaximized = false;
            Rect capturedRestore = new Rect();
            bool capturedSettings = false;

            _mainWindow = new MainWindow(
                enabled => SyncTrayState(enabled, app),
                () =>
                {
                    recreateForTheme = true;
                    if (_mainWindow != null)
                    {
                        capturedBounds = new Rect(_mainWindow.Left, _mainWindow.Top, _mainWindow.Width, _mainWindow.Height);
                        capturedMaximized = _mainWindow.IsMaximizedCustom;
                        capturedRestore = _mainWindow.RestoreBoundsCopy;
                        capturedSettings = _mainWindow.IsSettingsOpen;
                        _mainWindow.Close();
                    }
                },
                () =>
                {
                    if (_tray != null) _tray.ReloadHotkeys();
                },
                () => _tray != null ? _tray.HotkeyConflictSummary : null,
                preserveBounds,
                preserveMaximized,
                preserveRestoreBounds,
                openInSettings);

            _mainWindow.Closed += (s, e) =>
            {
                _mainWindow = null;

                if (recreateForTheme)
                {
                    recreateForTheme = false;
                    ShowOrToggleMainWindow(capturedBounds, capturedMaximized, capturedRestore, capturedSettings);
                    return;
                }

                if (_forceExit || !ConfigStore.Current.RunInBackground)
                {
                    DisposeTray();
                    app.Shutdown();
                }
                else
                {
                    // Destroyed WPF visual tree -> trim working set so background idle RAM drops sharply!
                    NativeDisplay.TrimWorkingSet();
                }
            };

            _mainWindow.Show();
            _mainWindow.Activate();
        }

        private static void PrintDisplayList()
        {
            var monitors = DisplayService.GetMonitors();
            foreach (var mon in monitors)
            {
                Console.WriteLine("========================================");
                Console.WriteLine(mon.Title + " [" + mon.DeviceName + "]");
                if (mon.CurrentMode != null)
                    Console.WriteLine("Current: " + mon.CurrentMode.DisplayText);
                if (mon.DpiInfo != null)
                    Console.WriteLine("DPI Scale: " + mon.DpiInfo.CurrentPercent + "%");
                Console.WriteLine("Supported modes:");
                foreach (var grp in mon.GetResolutionGroups(true, "ALL", null))
                {
                    var hzList = string.Join(", ", grp.Modes.Select(m => m.RefreshRate + "Hz").ToArray());
                    Console.WriteLine(string.Format("  {0}x{1} ({2}): {3}", grp.Width, grp.Height, grp.AspectRatio, hzList));
                }
            }
        }

        private static int RunCliSet(string spec, int displayIndex, int dpiPercent, bool noConfirm)
        {
            int w, h, hz;
            if (!DisplayService.ParseModeSpec(spec, out w, out h, out hz))
            {
                Console.WriteLine("Invalid format. Use WIDTHxHEIGHT@HZ (e.g. 1920x1080@144).");
                return 1;
            }

            var monitors = DisplayService.GetMonitors();
            var mon = monitors.FirstOrDefault(m => m.Index == displayIndex);
            if (mon == null)
            {
                Console.WriteLine("Display not found: " + displayIndex);
                return 1;
            }

            DisplayModeInfo target = hz > 0
                ? mon.SupportedModes.FirstOrDefault(m => m.Width == w && m.Height == h && m.RefreshRate == hz)
                : mon.SupportedModes.Where(m => m.Width == w && m.Height == h).OrderByDescending(m => m.RefreshRate).FirstOrDefault();

            if (target == null)
            {
                Console.WriteLine("Unsupported mode: " + spec);
                return 1;
            }

            string msg;
            bool ok = DisplayService.SwitchWithConfirmation(
                mon,
                target,
                dpiPercent > 0 ? (int?)dpiPercent : null,
                !noConfirm && ConfigStore.Current.ConfirmBeforeKeep,
                (title, oldText, newText) =>
                {
                    var app = new Application();
                    var dlg = new ConfirmRevertWindow(title, oldText, newText);
                    dlg.ShowDialog();
                    return dlg.KeepChanges;
                },
                out msg);

            Console.WriteLine(msg);
            return ok ? 0 : 1;
        }
    }
}
