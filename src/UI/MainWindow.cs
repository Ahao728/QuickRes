// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using QuickRes.Core;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace QuickRes.UI
{
    public sealed class MainWindow : Window
    {
        private readonly Action<bool> _onBackgroundModeChanged;
        private readonly Action _onThemeOrLangChanged;
        private readonly Action _onHotkeyChanged;
        private readonly Func<string> _getHotkeyConflict;

        private List<MonitorInfo> _monitors;
        private int _selectedMonitorIndex = 0;
        private string _ratioFilter = "ALL";
        private bool _isModalOpen = false;
        private bool _isClosing = false;
        private bool _isSettingsOpen = false;
        private bool _isMaximizedCustom = false;
        private Rect _restoreBounds;
        private readonly Rect? _initialBounds;
        private readonly bool _startInSettings;

        public bool IsSettingsOpen { get { return _isSettingsOpen; } }
        public bool IsMaximizedCustom { get { return _isMaximizedCustom; } }
        public Rect RestoreBoundsCopy { get { return _restoreBounds; } }

        // Hotkey recording state: -1 = none, 0 = Open, 1..3 = Preset #1..#3
        private int _recordingSlot = -1;

        private ThemePalette _p;
        private Border _shell;
        private Border _splashOverlay;
        private Grid _mainView;
        private ScrollViewer _settingsView;
        private StackPanel _settingsContainer;
        private Button _btnSettings;
        private Button _btnMaximize;

        private StackPanel _monitorPillBar;
        private TextBlock _txtMonitorName;
        private TextBlock _txtCurrentRes;
        private TextBlock _txtCurrentHz;
        private TextBlock _txtCurrentRatio;
        private StackPanel _dpiBar;
        private StackPanel _orientBar;
        private StackPanel _presetsSection;
        private WrapPanel _presetsWrap;
        private TextBox _txtSearch;
        private StackPanel _ratioFilterBar;
        private CheckBox _chkShowAll;
        private StackPanel _listContainer;
        private TextBlock _txtStatus;
        private Border _statusDot;

        private Style _hzNormalStyle;
        private Style _hzHighStyle;
        private Style _hzActiveStyle;
        private ControlTemplate _switchTemplate;
        private DisplayModeInfo _firstMatchedMode;
        private MonitorInfo _firstMatchedMonitor;
        private bool _suppressEvents = false;

        public MainWindow(
            Action<bool> onBackgroundModeChanged,
            Action onThemeOrLangChanged,
            Action onHotkeyChanged,
            Func<string> getHotkeyConflict,
            Rect? initialBounds,
            bool startMaximized,
            Rect? savedRestoreBounds,
            bool startInSettings)
        {
            _onBackgroundModeChanged = onBackgroundModeChanged;
            _onThemeOrLangChanged = onThemeOrLangChanged;
            _onHotkeyChanged = onHotkeyChanged;
            _getHotkeyConflict = getHotkeyConflict;
            _initialBounds = initialBounds;
            _startInSettings = startInSettings;
            _isMaximizedCustom = startMaximized;
            if (savedRestoreBounds.HasValue) _restoreBounds = savedRestoreBounds.Value;
            _p = Theme.Current;

            Title = "QuickRes";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanMinimize;
            Topmost = false;
            ShowInTaskbar = true;
            Width = 600;
            Height = 680;
            MinWidth = 540;
            MinHeight = 520;
            FontFamily = Theme.MainFont;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            _switchTemplate = Theme.CreateSwitchTemplate(_p);
            _hzNormalStyle = Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextPrimary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF");
            _hzHighStyle = Theme.CreatePillButtonStyle(_p.HighHzBg, _p.HighHzBorder, _p.TextPrimary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF");
            _hzActiveStyle = Theme.CreatePillButtonStyle("#059669", "#34D399", "#FFFFFF", "#10B981", "#6EE7B7", "#FFFFFF");

            Resources.MergedDictionaries.Add(Theme.CreateSlimScrollBarResources(_p));

            KeyDown += OnWindowKeyDown;
            SourceInitialized += (s, e) =>
            {
                if (_initialBounds.HasValue)
                {
                    Left = _initialBounds.Value.Left;
                    Top = _initialBounds.Value.Top;
                    Width = _initialBounds.Value.Width;
                    Height = _initialBounds.Value.Height;
                }
                else
                {
                    PositionCenterScreen();
                }
            };
            Loaded += (s, e) =>
            {
                if (!_initialBounds.HasValue)
                {
                    PlaySplashAnimation();
                }
                else if (_startInSettings)
                {
                    ToggleSettingsView();
                }
                else
                {
                    FocusSearchBox();
                }
            };
            Closing += (s, e) => { _isClosing = true; };
            Deactivated += (s, e) =>
            {
                if (!_isClosing && !_isModalOpen && !_isSettingsOpen && _recordingSlot < 0 && ConfigStore.Current.AutoHideOnBlur)
                {
                    // Never terminate the app on focus loss (e.g., pressing Windows key / Alt+Tab).
                    if (ConfigStore.Current.RunInBackground)
                        Close();
                    else
                        WindowState = WindowState.Minimized;
                }
            };

            BuildUi();
            RefreshData();
        }

        private void FocusSearchBox()
        {
            if (!_isSettingsOpen && _txtSearch != null)
            {
                _txtSearch.Focus();
                Keyboard.Focus(_txtSearch);
            }
        }

        private void ToggleMaximize()
        {
            Drawing.Point pt = new Drawing.Point((int)(Left + Width / 2), (int)(Top + Height / 2));
            WinForms.Screen scr = WinForms.Screen.FromPoint(pt);
            Drawing.Rectangle wa = scr.WorkingArea;

            double scaleX = 1.0, scaleY = 1.0;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                scaleX = src.CompositionTarget.TransformToDevice.M11;
                scaleY = src.CompositionTarget.TransformToDevice.M22;
            }

            if (!_isMaximizedCustom)
            {
                _restoreBounds = new Rect(Left, Top, Width, Height);
                Left = wa.Left / scaleX;
                Top = wa.Top / scaleY;
                Width = wa.Width / scaleX;
                Height = wa.Height / scaleY;
                _isMaximizedCustom = true;
                UpdateMaximizeButtonIcon();
            }
            else
            {
                Left = _restoreBounds.Left;
                Top = _restoreBounds.Top;
                Width = _restoreBounds.Width;
                Height = _restoreBounds.Height;
                _isMaximizedCustom = false;
                UpdateMaximizeButtonIcon();
            }
        }

        private void UpdateMaximizeButtonIcon()
        {
            if (_btnMaximize == null) return;
            _btnMaximize.Content = new TextBlock
            {
                Text = _isMaximizedCustom ? "❐" : "□",
                FontSize = _isMaximizedCustom ? 11.5 : 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            _btnMaximize.ToolTip = _isMaximizedCustom
                ? Strings.T("向下还原", "Restore")
                : Strings.T("最大化", "Maximize");
        }

        private void ToggleSettingsView()
        {
            _recordingSlot = -1;
            _isSettingsOpen = !_isSettingsOpen;
            _mainView.Visibility = _isSettingsOpen ? Visibility.Collapsed : Visibility.Visible;
            _settingsView.Visibility = _isSettingsOpen ? Visibility.Visible : Visibility.Collapsed;

            _btnSettings.Background = _isSettingsOpen ? Theme.Brush("#2563EB") : Brushes.Transparent;
            _btnSettings.Foreground = _isSettingsOpen ? Brushes.White : Theme.Brush(_p.TextMuted);

            if (_isSettingsOpen)
            {
                RenderSettingsView();
            }
            else
            {
                RefreshData();
                FocusSearchBox();
            }
        }

        private void RequestUserClose()
        {
            if (ConfigStore.Current.AskOnClose)
            {
                _isModalOpen = true;
                try
                {
                    var dlg = new CloseConfirmWindow();
                    dlg.Owner = this;
                    dlg.ShowDialog();

                    if (dlg.Choice == CloseChoice.Cancel)
                        return;

                    bool hideToTray = (dlg.Choice == CloseChoice.HideToTray);
                    ConfigStore.Current.RunInBackground = hideToTray;
                    if (dlg.DontAskAgain)
                        ConfigStore.Current.AskOnClose = false;
                    ConfigStore.Save();

                    if (_onBackgroundModeChanged != null)
                        _onBackgroundModeChanged(hideToTray);
                }
                finally
                {
                    _isModalOpen = false;
                }
            }

            Close();
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (_recordingSlot >= 0)
            {
                HandleHotkeyRecording(e);
                return;
            }

            if (e.Key == Key.Escape)
            {
                if (_isSettingsOpen)
                {
                    ToggleSettingsView();
                    e.Handled = true;
                }
                else if (_txtSearch != null && !string.IsNullOrEmpty(_txtSearch.Text))
                {
                    _txtSearch.Text = "";
                    e.Handled = true;
                }
                else
                {
                    RequestUserClose();
                }
            }
            else if (!_isSettingsOpen && e.Key == Key.Enter && _firstMatchedMonitor != null && _firstMatchedMode != null)
            {
                SwitchToMode(_firstMatchedMonitor, _firstMatchedMode, null);
                e.Handled = true;
            }
        }

        private void HandleHotkeyRecording(KeyEventArgs e)
        {
            e.Handled = true;
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                _recordingSlot = -1;
                RenderSettingsView();
                SetStatus(Strings.T("已取消热键录制", "Hotkey recording cancelled"), "#94A3B8");
                return;
            }

            if (key == Key.Back || key == Key.Delete)
            {
                if (_recordingSlot == 0)
                {
                    ConfigStore.Current.OpenHotkeyModifiers = 0;
                    ConfigStore.Current.OpenHotkeyKey = 0;
                }
                else if (_recordingSlot >= 1 && _recordingSlot <= 3)
                {
                    ConfigStore.Current.EnsureDefaults();
                    ConfigStore.Current.PresetHotkeys[_recordingSlot - 1] = new HotkeyBinding(0, 0);
                }
                ConfigStore.Save();
                _recordingSlot = -1;
                if (_onHotkeyChanged != null) _onHotkeyChanged();
                RenderSettingsView();
                SetStatus(Strings.T("已清除该快捷键", "Hotkey cleared"), "#94A3B8");
                return;
            }

            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
            {
                return;
            }

            uint mods = 0;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= NativeDisplay.MOD_CONTROL;
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= NativeDisplay.MOD_ALT;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= NativeDisplay.MOD_SHIFT;

            if (mods == 0)
            {
                SetStatus(Strings.T("请至少配合 Ctrl / Alt / Shift 之一按键", "Hold Ctrl, Alt, or Shift + key"), "#F59E0B");
                return;
            }

            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            bool validVk = (vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A) || (vk >= 0x70 && vk <= 0x7B);
            if (!validVk)
            {
                SetStatus(Strings.T("支持字母 A-Z、数字 0-9 或 F1-F12", "Use A-Z, 0-9, or F1-F12"), "#F59E0B");
                return;
            }

            ConfigStore.Current.EnsureDefaults();
            if (_recordingSlot == 0)
            {
                ConfigStore.Current.OpenHotkeyModifiers = mods;
                ConfigStore.Current.OpenHotkeyKey = vk;
            }
            else if (_recordingSlot >= 1 && _recordingSlot <= 3)
            {
                ConfigStore.Current.PresetHotkeys[_recordingSlot - 1] = new HotkeyBinding(mods, vk);
            }
            ConfigStore.Save();
            _recordingSlot = -1;

            if (_onHotkeyChanged != null) _onHotkeyChanged();
            RenderSettingsView();

            string conflict = (ConfigStore.Current.RunInBackground && _getHotkeyConflict != null) ? _getHotkeyConflict() : null;
            if (!string.IsNullOrEmpty(conflict))
                SetStatus("⚠ " + conflict, "#F59E0B");
            else
                SetStatus(Strings.T("快捷键已更新: ", "Hotkey updated: ") + DisplayService.FormatHotkey(mods, vk), "#10B981");
        }

        public void PlayOpenAnimation()
        {
            if (_shell == null) return;
            _shell.Opacity = 0;
            var anim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            _shell.BeginAnimation(UIElement.OpacityProperty, anim);
        }

        public void PositionCenterScreen()
        {
            Drawing.Point cursor = WinForms.Cursor.Position;
            WinForms.Screen scr = WinForms.Screen.FromPoint(cursor);
            Drawing.Rectangle wa = scr.WorkingArea;

            double scaleX = 1.0, scaleY = 1.0;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                scaleX = src.CompositionTarget.TransformToDevice.M11;
                scaleY = src.CompositionTarget.TransformToDevice.M22;
            }

            double waLeft = wa.Left / scaleX;
            double waTop = wa.Top / scaleY;
            double waWidth = wa.Width / scaleX;
            double waHeight = wa.Height / scaleY;

            if (waHeight > 420)
                Height = Math.Min(680, waHeight - 40);

            Left = waLeft + (waWidth - Width) / 2.0;
            Top = waTop + (waHeight - Height) / 2.0;
        }

        private void PlaySplashAnimation()
        {
            if (_splashOverlay == null)
            {
                FocusSearchBox();
                return;
            }

            _splashOverlay.Visibility = Visibility.Visible;
            _splashOverlay.Opacity = 1;

            var contentGrid = _splashOverlay.Child as Grid;
            if (contentGrid == null) return;

            var centerStack = contentGrid.Tag as StackPanel;
            if (centerStack == null || centerStack.Children.Count < 3) return;

            var logoBadge = centerStack.Children[0] as FrameworkElement;
            var tagline = centerStack.Children[1] as FrameworkElement;
            var author = centerStack.Children[2] as FrameworkElement;

            var logoScale = new ScaleTransform(0.76, 0.76);
            logoBadge.RenderTransformOrigin = new Point(0.5, 0.5);
            logoBadge.RenderTransform = logoScale;
            logoBadge.Opacity = 0;

            var tagSlide = new TranslateTransform(0, 14);
            tagline.RenderTransform = tagSlide;
            tagline.Opacity = 0;

            var authorSlide = new TranslateTransform(0, 12);
            author.RenderTransform = authorSlide;
            author.Opacity = 0;

            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
            var springEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };

            // 1. Logo pop-in (0 -> 360ms)
            logoBadge.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = easeOut });
            logoScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.76, 1.0, TimeSpan.FromMilliseconds(380)) { EasingFunction = springEase });
            logoScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.76, 1.0, TimeSpan.FromMilliseconds(380)) { EasingFunction = springEase });

            // 2. Tagline slide-up & fade-in (120ms -> 440ms)
            tagline.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320))
            {
                BeginTime = TimeSpan.FromMilliseconds(120),
                EasingFunction = easeOut
            });
            tagSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(340))
            {
                BeginTime = TimeSpan.FromMilliseconds(120),
                EasingFunction = easeOut
            });

            // 3. Author credit slide-up & fade-in (220ms -> 540ms)
            author.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320))
            {
                BeginTime = TimeSpan.FromMilliseconds(220),
                EasingFunction = easeOut
            });
            authorSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(340))
            {
                BeginTime = TimeSpan.FromMilliseconds(220),
                EasingFunction = easeOut
            });

            // 4. Cross-fade splash out to reveal Main UI (960ms -> 1240ms)
            var overlayScale = new ScaleTransform(1.0, 1.0);
            _splashOverlay.RenderTransformOrigin = new Point(0.5, 0.5);
            _splashOverlay.RenderTransform = overlayScale;

            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(280))
            {
                BeginTime = TimeSpan.FromMilliseconds(960),
                EasingFunction = easeOut
            };
            var zoomOut = new DoubleAnimation(1.0, 1.03, TimeSpan.FromMilliseconds(280))
            {
                BeginTime = TimeSpan.FromMilliseconds(960),
                EasingFunction = easeOut
            };
            fadeOut.Completed += (s, e) =>
            {
                _splashOverlay.Visibility = Visibility.Collapsed;
                _splashOverlay.IsHitTestVisible = false;
                FocusSearchBox();
            };

            _splashOverlay.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            overlayScale.BeginAnimation(ScaleTransform.ScaleXProperty, zoomOut);
            overlayScale.BeginAnimation(ScaleTransform.ScaleYProperty, zoomOut);
        }

        private Border BuildSplashOverlay()
        {
            var splashGrid = new Grid { ClipToBounds = true };

            // Top-left emerald ambient glow (inspired by LightC reference)
            splashGrid.Children.Add(new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush
                {
                    GradientOrigin = new Point(0.12, 0.14),
                    Center = new Point(0.12, 0.14),
                    RadiusX = 0.65,
                    RadiusY = 0.65,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Theme.HexColor("#4D10B981"), 0.0),
                        new GradientStop(Theme.HexColor("#1C059669"), 0.45),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                }
            });

            // Bottom-right sapphire-blue ambient glow
            splashGrid.Children.Add(new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush
                {
                    GradientOrigin = new Point(0.88, 0.86),
                    Center = new Point(0.88, 0.86),
                    RadiusX = 0.68,
                    RadiusY = 0.68,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Theme.HexColor("#483B82F6"), 0.0),
                        new GradientStop(Theme.HexColor("#1A1D4ED8"), 0.48),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                }
            });

            var centerStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Exclusive QuickRes Squircle Logo (Display + Refresh Pulse)
            var logoBadge = new Border
            {
                Width = 84,
                Height = 84,
                CornerRadius = new CornerRadius(22),
                HorizontalAlignment = HorizontalAlignment.Center,
                BorderThickness = new Thickness(1),
                BorderBrush = Theme.Brush("#44FFFFFF"),
                Background = new LinearGradientBrush(
                    Theme.HexColor("#10B981"),
                    Theme.HexColor("#0284C7"),
                    45)
            };

            var logoCanvas = new Grid { Width = 48, Height = 48 };
            // Monitor bezel + stand
            logoCanvas.Children.Add(new Path
            {
                Data = Geometry.Parse("M4,7 A3,3 0 0,1 7,4 H41 A3,3 0 0,1 44,7 V31 A3,3 0 0,1 41,34 H7 A3,3 0 0,1 4,31 Z M17,42 H31 M24,34 V42"),
                Stroke = Brushes.White,
                StrokeThickness = 3.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            // Dynamic Hz pulse wave inside monitor
            logoCanvas.Children.Add(new Path
            {
                Data = Geometry.Parse("M12,20 H18 L21,13 L26,25 L29,18 H36"),
                Stroke = Brushes.White,
                StrokeThickness = 2.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            logoBadge.Child = logoCanvas;

            var tagline = new TextBlock
            {
                Text = Strings.T("QuickRes，让分辨率切换更简单", "QuickRes, effortless display control"),
                FontSize = 17.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush("#F8FAFC"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 22, 0, 0)
            };

            var author = new TextBlock
            {
                Text = "GitHub · @Ahao728",
                FontSize = 13,
                Foreground = Theme.Brush("#94A3B8"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0)
            };

            centerStack.Children.Add(logoBadge);
            centerStack.Children.Add(tagline);
            centerStack.Children.Add(author);

            splashGrid.Children.Add(centerStack);
            splashGrid.Tag = centerStack;

            return new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = Theme.Brush("#0B1016"),
                Visibility = Visibility.Collapsed,
                Child = splashGrid
            };
        }

        private void BuildUi()
        {
            var outerFrame = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Theme.Brush(_p.OuterFrame),
                Padding = new Thickness(1)
            };

            _shell = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = new LinearGradientBrush(Theme.HexColor(_p.ShellTop), Theme.HexColor(_p.ShellBottom), 90),
                BorderThickness = new Thickness(1),
                BorderBrush = new LinearGradientBrush(Theme.HexColor(_p.RimTop), Theme.HexColor(_p.RimBottom), 90)
            };

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body (Main or Settings)
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Slim Status Bar

            // ===== Title Bar =====
            var header = new Grid { Margin = new Thickness(18, 12, 12, 10), Background = Brushes.Transparent };
            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                {
                    ToggleMaximize();
                }
                else if (e.ButtonState == MouseButtonState.Pressed)
                {
                    if (_isMaximizedCustom) ToggleMaximize();
                    DragMove();
                }
            };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new LinearGradientBrush(Theme.HexColor("#3B82F6"), Theme.HexColor("#6366F1"), 45),
                Child = new Path
                {
                    Data = Geometry.Parse("M3,5 A2,2 0 0,1 5,3 H19 A2,2 0 0,1 21,5 V14 A2,2 0 0,1 19,16 H5 A2,2 0 0,1 3,14 Z M8,20 H16 M12,16 V20"),
                    Stroke = Brushes.White,
                    StrokeThickness = 1.9,
                    Width = 14,
                    Height = 14,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            brand.Children.Add(new TextBlock
            {
                Text = "QuickRes",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(_p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });
            brand.Children.Add(new TextBlock
            {
                Text = "v1.0",
                FontSize = 12,
                Foreground = Theme.Brush(_p.TextMuted),
                Margin = new Thickness(8, 2, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // Settings button
            _btnSettings = new Button
            {
                ToolTip = Strings.T("设置 (开机自启 / 快捷键 / 关闭行为)", "Settings"),
                Style = Theme.CreateIconButtonStyle(_p.TextMuted, _p.TagBg, _p.TextPrimary),
                Margin = new Thickness(0, 0, 6, 0),
                Content = new TextBlock { Text = "⚙", FontSize = 15.5, VerticalAlignment = VerticalAlignment.Center }
            };
            _btnSettings.Click += (s, e) => ToggleSettingsView();

            // Subtle vertical divider between Settings and Window controls
            var sep = new Border
            {
                Width = 1,
                Height = 16,
                Background = Theme.Brush(_p.Divider),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            // Minimize button
            var btnMin = new Button
            {
                ToolTip = Strings.T("最小化", "Minimize"),
                Style = Theme.CreateIconButtonStyle(_p.TextMuted, _p.TagBg, _p.TextPrimary),
                Margin = new Thickness(0, 0, 2, 0),
                Content = new TextBlock { Text = "─", FontSize = 13, VerticalAlignment = VerticalAlignment.Center }
            };
            btnMin.Click += (s, e) => { WindowState = WindowState.Minimized; };

            // Maximize / Restore button
            _btnMaximize = new Button
            {
                Style = Theme.CreateIconButtonStyle(_p.TextMuted, _p.TagBg, _p.TextPrimary),
                Margin = new Thickness(0, 0, 2, 0)
            };
            UpdateMaximizeButtonIcon();
            _btnMaximize.Click += (s, e) => ToggleMaximize();

            // Close button
            var btnClose = new Button
            {
                ToolTip = Strings.T("关闭", "Close"),
                Style = Theme.CreateIconButtonStyle(_p.TextMuted, "#DC2626", "#FFFFFF"),
                Content = new Path
                {
                    Data = Geometry.Parse("M6,6 L18,18 M18,6 L6,18"),
                    Stroke = Theme.Brush(_p.TextMuted),
                    StrokeThickness = 1.9,
                    StrokeStartLineCap = PenLineCap.Round,
                    Width = 12,
                    Height = 12,
                    Stretch = Stretch.Uniform
                }
            };
            btnClose.Click += (s, e) => RequestUserClose();

            actions.Children.Add(_btnSettings);
            actions.Children.Add(sep);
            actions.Children.Add(btnMin);
            actions.Children.Add(_btnMaximize);
            actions.Children.Add(btnClose);

            Grid.SetColumn(brand, 0);
            Grid.SetColumn(actions, 1);
            header.Children.Add(brand);
            header.Children.Add(actions);
            Grid.SetRow(header, 0);
            rootGrid.Children.Add(header);

            // ===== Body Container (Main View + Settings View) =====
            var bodyHost = new Grid();
            BuildMainView();
            BuildSettingsHost();
            bodyHost.Children.Add(_mainView);
            bodyHost.Children.Add(_settingsView);
            Grid.SetRow(bodyHost, 1);
            rootGrid.Children.Add(bodyHost);

            // ===== Slim 1-line Status Bar =====
            var footer = new Border
            {
                CornerRadius = new CornerRadius(0, 0, 13, 13),
                Background = Theme.Brush(_p.FooterBg),
                BorderBrush = Theme.Brush(_p.Divider),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 9, 18, 9)
            };

            var statusRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Brush("#3B82F6"), Margin = new Thickness(0, 0, 8, 0) };
            _txtStatus = new TextBlock { FontSize = 12, Foreground = Theme.Brush(_p.TextMuted), TextTrimming = TextTrimming.CharacterEllipsis };
            statusRow.Children.Add(_statusDot);
            statusRow.Children.Add(_txtStatus);
            footer.Child = statusRow;

            Grid.SetRow(footer, 2);
            rootGrid.Children.Add(footer);

            // Splash overlay spanning entire rounded window on initial launch
            _splashOverlay = BuildSplashOverlay();
            Grid.SetRow(_splashOverlay, 0);
            Grid.SetRowSpan(_splashOverlay, 3);
            rootGrid.Children.Add(_splashOverlay);

            _shell.Child = rootGrid;
            outerFrame.Child = _shell;
            Content = outerFrame;
        }

        private void BuildMainView()
        {
            _mainView = new Grid();
            _mainView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hero
            _mainView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Starred Presets
            _mainView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search + Ratio
            _mainView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List

            // Hero Card
            var heroCard = new Border
            {
                Margin = new Thickness(16, 0, 16, 10),
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush(_p.CardBg),
                BorderBrush = Theme.Brush(_p.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 13, 16, 13)
            };
            var heroStack = new StackPanel();
            _monitorPillBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 9), Visibility = Visibility.Collapsed };
            heroStack.Children.Add(_monitorPillBar);

            var heroTop = new Grid();
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var heroLeft = new StackPanel();
            var liveRow = new StackPanel { Orientation = Orientation.Horizontal };
            liveRow.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Theme.Brush("#10B981"), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            _txtMonitorName = new TextBlock { FontSize = 12.5, Foreground = Theme.Brush(_p.TextMuted), TextTrimming = TextTrimming.CharacterEllipsis };
            liveRow.Children.Add(_txtMonitorName);
            heroLeft.Children.Add(liveRow);

            var resRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _txtCurrentRes = new TextBlock { FontSize = 23, FontWeight = FontWeights.Bold, Foreground = Theme.Brush(_p.TextPrimary) };
            _txtCurrentRatio = new TextBlock { FontSize = 13, Foreground = Theme.Brush(_p.TextMuted), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 0, 3) };
            resRow.Children.Add(_txtCurrentRes);
            resRow.Children.Add(_txtCurrentRatio);
            heroLeft.Children.Add(resRow);

            var heroRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var hzBadge = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Theme.Brush("#1E10B981"),
                BorderBrush = Theme.Brush("#4D10B981"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 0)
            };
            _txtCurrentHz = new TextBlock { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Theme.Brush("#10B981") };
            hzBadge.Child = _txtCurrentHz;

            var btnPinPreset = new Button
            {
                Content = "★",
                ToolTip = Strings.T("将当前分辨率/刷新率/缩放收藏为星标预设", "Star current mode as preset"),
                Height = 33,
                Padding = new Thickness(11, 0, 11, 0),
                FontSize = 14,
                Style = Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, "#F59E0B", "#F59E0B", "#FBBF24", "#FFFFFF")
            };
            btnPinPreset.Click += OnPinCurrentPreset;

            heroRight.Children.Add(hzBadge);
            heroRight.Children.Add(btnPinPreset);

            Grid.SetColumn(heroLeft, 0);
            Grid.SetColumn(heroRight, 1);
            heroTop.Children.Add(heroLeft);
            heroTop.Children.Add(heroRight);
            heroStack.Children.Add(heroTop);

            var subControls = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            subControls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            subControls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _dpiBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _orientBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_dpiBar, 0);
            Grid.SetColumn(_orientBar, 1);
            subControls.Children.Add(_dpiBar);
            subControls.Children.Add(_orientBar);
            heroStack.Children.Add(subControls);

            heroCard.Child = heroStack;
            Grid.SetRow(heroCard, 0);
            _mainView.Children.Add(heroCard);

            // Starred Presets Bar
            _presetsSection = new StackPanel { Margin = new Thickness(16, 0, 16, 9), Visibility = Visibility.Collapsed };
            _presetsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            _presetsSection.Children.Add(_presetsWrap);
            Grid.SetRow(_presetsSection, 1);
            _mainView.Children.Add(_presetsSection);

            // Search + Aspect Filter
            var filterStack = new StackPanel { Margin = new Thickness(16, 0, 16, 9) };
            var searchBorder = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = Theme.Brush(_p.InputBg),
                BorderBrush = Theme.Brush(_p.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 9)
            };
            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.Children.Add(new TextBlock { Text = "🔍", FontSize = 13, Foreground = Theme.Brush(_p.TextMuted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });

            _txtSearch = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Theme.Brush(_p.TextPrimary),
                CaretBrush = Theme.Brush("#3B82F6"),
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            var placeholder = new TextBlock
            {
                Text = Strings.T("输入分辨率或刷新率快速过滤 (回车直切)...", "Filter resolution or Hz (Enter to apply)..."),
                FontSize = 13,
                Foreground = Theme.Brush(_p.TextMuted),
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center
            };
            _txtSearch.TextChanged += (s, e) =>
            {
                placeholder.Visibility = string.IsNullOrEmpty(_txtSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
                RenderResolutionCards();
            };

            var inputOverlay = new Grid();
            inputOverlay.Children.Add(placeholder);
            inputOverlay.Children.Add(_txtSearch);
            Grid.SetColumn(inputOverlay, 1);
            searchGrid.Children.Add(inputOverlay);
            searchBorder.Child = searchGrid;
            filterStack.Children.Add(searchBorder);

            var filterRow = new Grid();
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _ratioFilterBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _chkShowAll = new CheckBox
            {
                Content = new TextBlock { Text = Strings.T("全部模式", "All"), FontSize = 12.5, Foreground = Theme.Brush(_p.TextSecondary) },
                Template = _switchTemplate,
                VerticalAlignment = VerticalAlignment.Center
            };
            _chkShowAll.Checked += (s, e) => OnShowAllToggled(true);
            _chkShowAll.Unchecked += (s, e) => OnShowAllToggled(false);

            Grid.SetColumn(_ratioFilterBar, 0);
            Grid.SetColumn(_chkShowAll, 1);
            filterRow.Children.Add(_ratioFilterBar);
            filterRow.Children.Add(_chkShowAll);
            filterStack.Children.Add(filterRow);

            Grid.SetRow(filterStack, 2);
            _mainView.Children.Add(filterStack);

            // Scrollable Resolution List
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(9, 0, 7, 6),
                Padding = new Thickness(4, 0, 5, 2)
            };
            _listContainer = new StackPanel();
            scroll.Content = _listContainer;
            Grid.SetRow(scroll, 3);
            _mainView.Children.Add(scroll);
        }

        private void BuildSettingsHost()
        {
            _settingsView = new ScrollViewer
            {
                Visibility = Visibility.Collapsed,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(11, 0, 9, 6),
                Padding = new Thickness(2, 0, 6, 8)
            };
            _settingsContainer = new StackPanel();
            _settingsView.Content = _settingsContainer;
        }

        private void RenderSettingsView()
        {
            _settingsContainer.Children.Clear();
            ConfigStore.Current.EnsureDefaults();

            // Back header row
            var topBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var btnBack = new Button
            {
                Content = Strings.T("← 返回主页", "← Back"),
                Height = 32,
                Padding = new Thickness(12, 0, 12, 0),
                FontSize = 13,
                Style = Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextPrimary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF")
            };
            btnBack.Click += (s, e) => ToggleSettingsView();

            var lblTitle = new TextBlock
            {
                Text = Strings.T("应用设置", "Settings"),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(_p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(btnBack, 0);
            Grid.SetColumn(lblTitle, 1);
            topBar.Children.Add(btnBack);
            topBar.Children.Add(lblTitle);
            _settingsContainer.Children.Add(topBar);

            // ===== Section 1: Close Behavior & Startup =====
            var secGeneral = CreateSettingsCard(Strings.T("关闭行为与启动", "Close Behavior & Startup"));

            // Close button behavior selector
            secGeneral.Children.Add(new TextBlock
            {
                Text = Strings.T("点击关闭按钮 (✕) 时的默认操作：", "Default action when clicking Close (✕):"),
                FontSize = 13,
                Foreground = Theme.Brush(_p.TextSecondary),
                Margin = new Thickness(0, 0, 0, 8)
            });

            var closeRow = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 14) };
            bool isBg = ConfigStore.Current.RunInBackground;

            var btnExitMode = new Button
            {
                Content = Strings.T("直接退出软件 (0 占用)", "Exit Completely (0 MB)"),
                Height = 36,
                Margin = new Thickness(0, 0, 8, 0),
                FontSize = 13,
                FontWeight = !isBg ? FontWeights.SemiBold : FontWeights.Normal,
                Style = !isBg
                    ? Theme.CreatePillButtonStyle("#2563EB", "#60A5FA", "#FFFFFF", "#3B82F6", "#93C5FD", "#FFFFFF")
                    : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.TagBg, _p.TextMuted, _p.TextPrimary)
            };
            btnExitMode.Click += (s, e) =>
            {
                ConfigStore.Current.RunInBackground = false;
                ConfigStore.Save();
                if (_onBackgroundModeChanged != null) _onBackgroundModeChanged(false);
                RenderSettingsView();
                SetStatus(Strings.T("关闭按钮已设为：直接退出软件 (0 后台占用)", "Close action: Exit completely"), "#60A5FA");
            };

            var btnTrayMode = new Button
            {
                Content = Strings.T("隐藏到后台托盘", "Hide to System Tray"),
                Height = 36,
                Margin = new Thickness(0, 0, 0, 0),
                FontSize = 13,
                FontWeight = isBg ? FontWeights.SemiBold : FontWeights.Normal,
                Style = isBg
                    ? Theme.CreatePillButtonStyle("#2563EB", "#60A5FA", "#FFFFFF", "#3B82F6", "#93C5FD", "#FFFFFF")
                    : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.TagBg, _p.TextMuted, _p.TextPrimary)
            };
            btnTrayMode.Click += (s, e) =>
            {
                ConfigStore.Current.RunInBackground = true;
                ConfigStore.Save();
                if (_onBackgroundModeChanged != null) _onBackgroundModeChanged(true);
                RenderSettingsView();
                string conflict = _getHotkeyConflict != null ? _getHotkeyConflict() : null;
                if (!string.IsNullOrEmpty(conflict))
                    SetStatus("⚠ " + conflict, "#F59E0B");
                else
                    SetStatus(Strings.T("关闭按钮已设为：隐藏到后台托盘 (全局快捷键生效)", "Close action: Hide to tray"), "#10B981");
            };

            closeRow.Children.Add(btnExitMode);
            closeRow.Children.Add(btnTrayMode);
            secGeneral.Children.Add(closeRow);

            secGeneral.Children.Add(CreateSettingSwitchRow(
                Strings.T("关闭窗口时每次询问", "Ask Every Time on Close"),
                Strings.T("点击关闭按钮时弹窗选择直接退出还是隐藏到后台", "Prompt to exit or hide to tray when closing"),
                ConfigStore.Current.AskOnClose,
                enabled =>
                {
                    ConfigStore.Current.AskOnClose = enabled;
                    ConfigStore.Save();
                    SetStatus(enabled ? Strings.T("已开启关闭时询问提示", "Close prompt ON") : Strings.T("已关闭退出询问提示", "Close prompt OFF"), "#60A5FA");
                }));

            secGeneral.Children.Add(CreateSettingSwitchRow(
                Strings.T("开机自启动", "Run at Windows Startup"),
                Strings.T("登录系统后自动静默启动到后台托盘", "Start silently in tray on login"),
                ShellIntegration.IsAutoStartEnabled(),
                enabled =>
                {
                    try
                    {
                        ShellIntegration.SetAutoStartEnabled(enabled);
                        if (enabled && !ConfigStore.Current.RunInBackground)
                        {
                            ConfigStore.Current.RunInBackground = true;
                            ConfigStore.Save();
                            if (_onBackgroundModeChanged != null) _onBackgroundModeChanged(true);
                            RenderSettingsView();
                        }
                        SetStatus(enabled ? Strings.T("已开启开机自启动", "Auto-start ON") : Strings.T("已关闭开机自启动", "Auto-start OFF"), enabled ? "#10B981" : "#94A3B8");
                    }
                    catch (Exception ex) { SetStatus(ex.Message, "#F87171"); }
                }));

            secGeneral.Children.Add(CreateSettingSwitchRow(
                Strings.T("添加到桌面右键菜单", "Desktop Right-Click Menu"),
                Strings.T("在桌面空白处右键快捷呼出 QuickRes (免管理员)", "Show QuickRes in desktop context menu"),
                ShellIntegration.IsContextMenuInstalled(),
                enabled =>
                {
                    try
                    {
                        ShellIntegration.SetContextMenuInstalled(enabled);
                        SetStatus(enabled ? Strings.T("已添加到桌面右键菜单", "Added to desktop menu") : Strings.T("已移除桌面右键菜单", "Removed desktop menu"), enabled ? "#10B981" : "#94A3B8");
                    }
                    catch (Exception ex) { SetStatus(ex.Message, "#F87171"); }
                }));

            secGeneral.Children.Add(CreateSettingSwitchRow(
                Strings.T("15 秒防黑屏 / 防误触安全确认", "15s Revert Safety Dialog"),
                Strings.T("切换分辨率、DPI 缩放或旋转后需确认，超时自动恢复", "Auto-revert display changes if not confirmed"),
                ConfigStore.Current.ConfirmBeforeKeep,
                enabled =>
                {
                    ConfigStore.Current.ConfirmBeforeKeep = enabled;
                    ConfigStore.Save();
                    SetStatus(enabled ? Strings.T("已开启 15 秒安全确认", "15s safety ON") : Strings.T("已切换为一键直切模式", "Instant switch ON"), "#60A5FA");
                }));

            secGeneral.Children.Add(CreateSettingSwitchRow(
                Strings.T("点击窗口外部自动收起", "Auto-hide on Focus Loss"),
                Strings.T("后台模式隐藏至托盘，普通模式最小化至任务栏（不会退出软件）", "Hide to tray in background mode, or minimize to taskbar"),
                ConfigStore.Current.AutoHideOnBlur,
                enabled =>
                {
                    ConfigStore.Current.AutoHideOnBlur = enabled;
                    ConfigStore.Save();
                    SetStatus(enabled ? Strings.T("已开启失焦自动收起", "Auto-hide on blur ON") : Strings.T("已关闭失焦自动收起", "Auto-hide on blur OFF"), "#60A5FA");
                }));

            // ===== Section 2: Custom Hotkeys for Open & Starred Presets =====
            var secHotkeys = CreateSettingsCard(Strings.T("自定义快捷键 (后台托盘模式生效)", "Custom Global Hotkeys (Background Mode)"));

            secHotkeys.Children.Add(CreateSettingSwitchRow(
                Strings.T("启用全局快捷键", "Enable Global Hotkeys"),
                Strings.T("支持随时呼出面板以及一键切换星标收藏的分辨率", "Trigger panel & starred presets anywhere"),
                ConfigStore.Current.EnableGlobalHotkeys,
                enabled =>
                {
                    ConfigStore.Current.EnableGlobalHotkeys = enabled;
                    ConfigStore.Save();
                    if (_onHotkeyChanged != null) _onHotkeyChanged();
                    RenderSettingsView();
                }));

            string openHk = ConfigStore.Current.OpenHotkeyKey == 0
                ? Strings.T("未设置", "None")
                : DisplayService.FormatHotkey(ConfigStore.Current.OpenHotkeyModifiers, ConfigStore.Current.OpenHotkeyKey);
            secHotkeys.Children.Add(CreateHotkeyRow(
                0,
                Strings.T("呼出主面板", "Open QuickRes Panel"),
                Strings.T("全局显示或激活窗口", "Show or activate window"),
                openHk));

            for (int i = 0; i < 3; i++)
            {
                string presetDesc = (ConfigStore.Current.Presets != null && i < ConfigStore.Current.Presets.Count)
                    ? "★ " + ConfigStore.Current.Presets[i].Label
                    : Strings.T("尚未收藏星标预设 (可在主页点 ★ 收藏)", "No starred preset yet (click ★ on home)");

                string hkLabel = ConfigStore.Current.PresetHotkeys[i].DisplayLabel;
                secHotkeys.Children.Add(CreateHotkeyRow(
                    i + 1,
                    string.Format(Strings.T("切换星标分辨率 #{0}", "Starred Preset #{0}"), i + 1),
                    presetDesc,
                    hkLabel));
            }

            var btnResetHk = new Button
            {
                Content = Strings.T("恢复默认快捷键", "Reset Default Hotkeys"),
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Right,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 8, 0, 0),
                FontSize = 12.5,
                Style = Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF")
            };
            btnResetHk.Click += (s, e) =>
            {
                ConfigStore.Current.OpenHotkeyModifiers = NativeDisplay.MOD_CONTROL | NativeDisplay.MOD_ALT;
                ConfigStore.Current.OpenHotkeyKey = 0x51; // Ctrl+Alt+Q
                ConfigStore.Current.PresetHotkeys = AppConfig.CreateDefaultPresetHotkeys();
                ConfigStore.Save();
                if (_onHotkeyChanged != null) _onHotkeyChanged();
                RenderSettingsView();
                SetStatus(Strings.T("已恢复默认快捷键 (Ctrl+Alt+Q / 1 / 2 / 3)", "Hotkeys reset to defaults"), "#10B981");
            };
            secHotkeys.Children.Add(btnResetHk);

            // ===== Section 3: Appearance & Language =====
            var secLook = CreateSettingsCard(Strings.T("外观与语言", "Appearance & Language"));

            secLook.Children.Add(CreateSegmentedRow(
                Strings.T("界面主题", "Theme"),
                new[]
                {
                    Tuple.Create("auto", Strings.T("跟随系统", "Auto")),
                    Tuple.Create("dark", Strings.T("暗色", "Dark")),
                    Tuple.Create("light", Strings.T("浅色", "Light"))
                },
                ConfigStore.Current.ThemeMode,
                val =>
                {
                    ConfigStore.Current.ThemeMode = val;
                    ConfigStore.Save();
                    if (_onThemeOrLangChanged != null) _onThemeOrLangChanged();
                }));

            secLook.Children.Add(CreateSegmentedRow(
                Strings.T("显示语言", "Language"),
                new[]
                {
                    Tuple.Create("auto", Strings.T("自动", "Auto")),
                    Tuple.Create("zh", "中文"),
                    Tuple.Create("en", "English")
                },
                ConfigStore.Current.Language,
                val =>
                {
                    ConfigStore.Current.Language = val;
                    ConfigStore.Save();
                    if (_onThemeOrLangChanged != null) _onThemeOrLangChanged();
                }));
        }

        private StackPanel CreateSettingsCard(string title)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush(_p.CardBg),
                BorderBrush = Theme.Brush(_p.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(_p.TextPrimary),
                Margin = new Thickness(0, 0, 0, 11)
            });
            card.Child = stack;
            _settingsContainer.Children.Add(card);
            return stack;
        }

        private Grid CreateSettingSwitchRow(string title, string subtitle, bool initialValue, Action<bool> onChanged)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            left.Children.Add(new TextBlock { Text = title, FontSize = 13.5, Foreground = Theme.Brush(_p.TextPrimary) });
            left.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = Theme.Brush(_p.TextMuted), Margin = new Thickness(0, 2, 0, 0) });

            var chk = new CheckBox
            {
                IsChecked = initialValue,
                Template = _switchTemplate,
                VerticalAlignment = VerticalAlignment.Center
            };
            chk.Checked += (s, e) => { if (onChanged != null) onChanged(true); };
            chk.Unchecked += (s, e) => { if (onChanged != null) onChanged(false); };

            Grid.SetColumn(left, 0);
            Grid.SetColumn(chk, 1);
            row.Children.Add(left);
            row.Children.Add(chk);
            return row;
        }

        private Grid CreateHotkeyRow(int slot, string title, string subtitle, string currentLabel)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            left.Children.Add(new TextBlock { Text = title, FontSize = 13.5, Foreground = Theme.Brush(_p.TextPrimary) });
            left.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = Theme.Brush(_p.TextMuted), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });

            bool isRec = (_recordingSlot == slot);
            var btn = new Button
            {
                Content = isRec ? Strings.T("⌨ 请按键...", "⌨ Press key...") : "⌨ " + currentLabel,
                Height = 32,
                MinWidth = 122,
                Padding = new Thickness(12, 0, 12, 0),
                FontSize = 12.5,
                ToolTip = Strings.T("点击后按下组合键录制，按 Backspace 清除，Esc 取消", "Click to record, Backspace to clear, Esc to cancel"),
                Style = isRec
                    ? Theme.CreatePillButtonStyle("#2563EB", "#60A5FA", "#FFFFFF", "#3B82F6", "#93C5FD", "#FFFFFF")
                    : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextPrimary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF")
            };
            btn.Click += (s, e) =>
            {
                _recordingSlot = isRec ? -1 : slot;
                RenderSettingsView();
                if (_recordingSlot >= 0)
                    SetStatus(Strings.T("请按下新的组合键 (如 Ctrl+Alt+1)，Backspace 清除，Esc 取消", "Press new key combo, Backspace to clear, Esc to cancel"), "#3B82F6");
            };

            Grid.SetColumn(left, 0);
            Grid.SetColumn(btn, 1);
            row.Children.Add(left);
            row.Children.Add(btn);
            return row;
        }

        private Grid CreateSegmentedRow(string label, Tuple<string, string>[] options, string currentVal, Action<string> onSelect)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13.5,
                Foreground = Theme.Brush(_p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });

            var pills = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var opt in options)
            {
                string val = opt.Item1;
                bool active = string.Equals(val, currentVal, StringComparison.OrdinalIgnoreCase);
                var btn = new Button
                {
                    Content = opt.Item2,
                    Height = 30,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(6, 0, 0, 0),
                    FontSize = 12.5,
                    Style = active
                        ? Theme.CreatePillButtonStyle("#2563EB", "#60A5FA", "#FFFFFF", "#3B82F6", "#93C5FD", "#FFFFFF")
                        : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.TagBg, _p.TextMuted, _p.TextPrimary)
                };
                btn.Click += (s, e) => { if (onSelect != null) onSelect(val); };
                pills.Children.Add(btn);
            }

            Grid.SetColumn(pills, 1);
            row.Children.Add(pills);
            return row;
        }

        private void OnPinCurrentPreset(object sender, RoutedEventArgs e)
        {
            if (_monitors == null || _selectedMonitorIndex >= _monitors.Count) return;
            var mon = _monitors[_selectedMonitorIndex];
            if (mon.CurrentMode == null) return;

            int dpi = mon.DpiInfo != null ? mon.DpiInfo.CurrentPercent : 0;
            bool added = ConfigStore.TogglePreset(mon.Index, mon.CurrentMode.Width, mon.CurrentMode.Height, mon.CurrentMode.RefreshRate, dpi);
            RenderPresetsBar();
            SetStatus(added ? Strings.T("已收藏为星标预设 (可在 ⚙ 设置中自定义快捷键)", "Starred! Customize hotkey in ⚙ Settings") : Strings.T("已取消该预设收藏", "Unstarred preset"), "#F59E0B");
        }

        private void OnShowAllToggled(bool enabled)
        {
            if (_suppressEvents) return;
            ConfigStore.Current.ShowAllResolutions = enabled;
            ConfigStore.Save();
            RenderResolutionCards();
        }

        public void RefreshData()
        {
            _monitors = DisplayService.GetMonitors();
            if (_selectedMonitorIndex >= _monitors.Count) _selectedMonitorIndex = 0;

            _suppressEvents = true;
            _chkShowAll.IsChecked = ConfigStore.Current.ShowAllResolutions;
            _suppressEvents = false;

            string conflict = (ConfigStore.Current.RunInBackground && _getHotkeyConflict != null) ? _getHotkeyConflict() : null;
            if (!string.IsNullOrEmpty(conflict))
            {
                SetStatus("⚠ " + conflict, "#F59E0B");
            }
            else
            {
                string hk = ConfigStore.Current.OpenHotkeyKey == 0
                    ? ""
                    : " · " + DisplayService.FormatHotkey(ConfigStore.Current.OpenHotkeyModifiers, ConfigStore.Current.OpenHotkeyKey);
                _txtStatus.Text = ConfigStore.Current.RunInBackground
                    ? Strings.T("后台托盘模式已开启", "Background tray mode ON") + hk + Strings.T(" · 点击右上角 ⚙ 设置", " · ⚙ Settings")
                    : Strings.T("按需模式：关闭窗口即彻底退出 · 点击右上角 ⚙ 设置可切换后台与快捷键", "On-demand mode · Click ⚙ for Settings");
            }

            BuildMonitorPills();
            RenderDpiAndOrientation();
            RenderPresetsBar();
            BuildRatioFilterPills();
            RenderResolutionCards();
        }

        private void BuildMonitorPills()
        {
            _monitorPillBar.Children.Clear();
            if (_monitors.Count <= 1) { _monitorPillBar.Visibility = Visibility.Collapsed; return; }
            _monitorPillBar.Visibility = Visibility.Visible;

            for (int i = 0; i < _monitors.Count; i++)
            {
                int idx = i;
                bool active = (idx == _selectedMonitorIndex);
                var btn = new Button
                {
                    Content = _monitors[i].ShortTitle,
                    Height = 23,
                    Padding = new Thickness(9, 0, 9, 0),
                    Margin = new Thickness(0, 0, 5, 0),
                    FontSize = 10.5,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Style = active
                        ? Theme.CreatePillButtonStyle("#2563EB", "#60A5FA", "#FFFFFF", "#3B82F6", "#93C5FD", "#FFFFFF")
                        : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.TagBg, _p.TextMuted, _p.TextPrimary)
                };
                btn.Click += (s, e) => { _selectedMonitorIndex = idx; RefreshData(); };
                _monitorPillBar.Children.Add(btn);
            }
        }

        private void RenderDpiAndOrientation()
        {
            _dpiBar.Children.Clear();
            _orientBar.Children.Clear();
            if (_monitors == null || _selectedMonitorIndex >= _monitors.Count) return;

            var mon = _monitors[_selectedMonitorIndex];

            if (mon.DpiInfo != null && mon.DpiInfo.SupportedPercents.Length > 0)
            {
                _dpiBar.Children.Add(new TextBlock
                {
                    Text = Strings.T("缩放", "DPI"),
                    FontSize = 12,
                    Foreground = Theme.Brush(_p.TextMuted),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                });

                foreach (int pct in mon.DpiInfo.SupportedPercents.Take(5))
                {
                    int capturedPct = pct;
                    bool isCur = (pct == mon.DpiInfo.CurrentPercent);
                    var btn = new Button
                    {
                        Content = pct + "%",
                        Height = 28,
                        Padding = new Thickness(9, 0, 9, 0),
                        Margin = new Thickness(0, 0, 5, 0),
                        FontSize = 12,
                        FontWeight = isCur ? FontWeights.Bold : FontWeights.Normal,
                        Style = isCur
                            ? Theme.CreatePillButtonStyle("#2563EB", "#60A5FA", "#FFFFFF", "#3B82F6", "#93C5FD", "#FFFFFF")
                            : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF")
                    };
                    btn.Click += (s, e) =>
                    {
                        string msg;
                        _isModalOpen = true;
                        try
                        {
                            bool ok = DisplayService.SwitchDpiWithConfirmation(mon, capturedPct, ConfigStore.Current.ConfirmBeforeKeep, ShowConfirmDialog, out msg);
                            RefreshData();
                            SetStatus(msg, ok ? "#10B981" : "#60A5FA");
                        }
                        finally { _isModalOpen = false; }
                    };
                    _dpiBar.Children.Add(btn);
                }
            }

            int curOrient = mon.CurrentMode != null ? mon.CurrentMode.Orientation : 0;
            var orients = new[]
            {
                Tuple.Create(0, Strings.T("横屏", "0°")),
                Tuple.Create(1, Strings.T("竖屏", "90°"))
            };
            foreach (var o in orients)
            {
                int orientVal = o.Item1;
                bool active = (curOrient == orientVal || (orientVal == 1 && curOrient == 3));
                var btn = new Button
                {
                    Content = o.Item2,
                    Height = 28,
                    Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(5, 0, 0, 0),
                    FontSize = 12,
                    Style = active
                        ? Theme.CreatePillButtonStyle("#1E3A8A", "#3B82F6", "#FFFFFF", "#2563EB", "#60A5FA", "#FFFFFF")
                        : Theme.CreatePillButtonStyle(_p.PillBg, _p.PillBorder, _p.TextSecondary, _p.PillHoverBg, _p.PillHoverBorder, "#FFFFFF")
                };
                btn.Click += (s, e) =>
                {
                    string msg;
                    _isModalOpen = true;
                    try
                    {
                        bool ok = DisplayService.SwitchOrientationWithConfirmation(mon, orientVal, ConfigStore.Current.ConfirmBeforeKeep, ShowConfirmDialog, out msg);
                        RefreshData();
                        SetStatus(msg, ok ? "#10B981" : "#60A5FA");
                    }
                    finally { _isModalOpen = false; }
                };
                _orientBar.Children.Add(btn);
            }
        }

        private void RenderPresetsBar()
        {
            _presetsWrap.Children.Clear();
            var presets = ConfigStore.Current.Presets;
            if (presets == null || presets.Count == 0)
            {
                _presetsSection.Visibility = Visibility.Collapsed;
                return;
            }

            ConfigStore.Current.EnsureDefaults();
            _presetsSection.Visibility = Visibility.Visible;
            for (int i = 0; i < presets.Count; i++)
            {
                DisplayPreset preset = presets[i];
                string hkTag = "";
                if (ConfigStore.Current.RunInBackground && i < 3 && ConfigStore.Current.PresetHotkeys[i].VirtualKey != 0)
                    hkTag = "  [" + ConfigStore.Current.PresetHotkeys[i].DisplayLabel + "]";

                var btn = new Button
                {
                    Content = "★ " + preset.Label + hkTag,
                    ToolTip = Strings.T("左键一键切换 · 右键移除此预设", "Left-click to apply · Right-click to remove"),
                    Height = 30,
                    Padding = new Thickness(11, 0, 11, 0),
                    Margin = new Thickness(0, 0, 6, 6),
                    FontSize = 12.5,
                    Style = Theme.CreatePillButtonStyle(_p.HighHzBg, "#3B82F6", _p.TextPrimary, "#2563EB", "#60A5FA", "#FFFFFF")
                };
                btn.Click += (s, e) => ApplyPreset(preset);
                btn.MouseRightButtonUp += (s, e) =>
                {
                    ConfigStore.TogglePreset(preset.DisplayIndex, preset.Width, preset.Height, preset.RefreshRate, preset.DpiPercent);
                    RenderPresetsBar();
                    SetStatus(Strings.T("已移除星标预设", "Preset removed"), "#94A3B8");
                };
                _presetsWrap.Children.Add(btn);
            }
        }

        private void ApplyPreset(DisplayPreset preset)
        {
            var mon = _monitors.FirstOrDefault(m => m.Index == preset.DisplayIndex) ?? _monitors.FirstOrDefault();
            if (mon == null) return;
            var mode = mon.SupportedModes.FirstOrDefault(m => m.Width == preset.Width && m.Height == preset.Height && m.RefreshRate == preset.RefreshRate);
            if (mode == null)
            {
                SetStatus(Strings.T("当前显示器不支持该预设模式", "Preset not supported"), "#F87171");
                return;
            }
            SwitchToMode(mon, mode, preset.DpiPercent > 0 ? (int?)preset.DpiPercent : null);
        }

        private void BuildRatioFilterPills()
        {
            _ratioFilterBar.Children.Clear();
            var filters = new List<Tuple<string, string>>
            {
                Tuple.Create("ALL", Strings.T("全部", "All")),
                Tuple.Create("16:9", "16:9"),
                Tuple.Create("16:10", "16:10"),
                Tuple.Create("4:3", "4:3")
            };

            if (_monitors != null && _selectedMonitorIndex < _monitors.Count)
            {
                var allGroups = _monitors[_selectedMonitorIndex].GetResolutionGroups(true, "ALL", null);
                if (allGroups.Any(g => g.AspectRatio == "21:9"))
                    filters.Add(Tuple.Create("21:9", "21:9"));
            }

            foreach (var f in filters)
            {
                string key = f.Item1;
                bool active = (_ratioFilter == key);
                var btn = new Button
                {
                    Content = f.Item2,
                    Height = 28,
                    Padding = new Thickness(11, 0, 11, 0),
                    Margin = new Thickness(0, 0, 6, 0),
                    FontSize = 12.5,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Style = active
                        ? Theme.CreatePillButtonStyle("#1E3A8A", "#3B82F6", "#FFFFFF", "#2563EB", "#60A5FA", "#FFFFFF")
                        : Theme.CreatePillButtonStyle(_p.CardBg, _p.CardBorder, _p.TextSecondary, _p.TagBg, _p.TextMuted, _p.TextPrimary)
                };
                btn.Click += (s, e) => { _ratioFilter = key; BuildRatioFilterPills(); RenderResolutionCards(); };
                _ratioFilterBar.Children.Add(btn);
            }
        }

        private void RenderResolutionCards()
        {
            _listContainer.Children.Clear();
            _firstMatchedMode = null;
            _firstMatchedMonitor = null;

            if (_monitors == null || _monitors.Count == 0 || _selectedMonitorIndex >= _monitors.Count)
            {
                _txtMonitorName.Text = Strings.T("未检测到活动显示器", "No active display");
                _txtCurrentRes.Text = "-- × --";
                _txtCurrentHz.Text = "-- Hz";
                _txtCurrentRatio.Text = "";
                return;
            }

            var mon = _monitors[_selectedMonitorIndex];
            _txtMonitorName.Text = mon.Title;
            if (mon.CurrentMode != null)
            {
                _txtCurrentRes.Text = mon.CurrentMode.ResolutionLabel;
                _txtCurrentHz.Text = string.Format("{0} Hz", mon.CurrentMode.RefreshRate);
                _txtCurrentRatio.Text = mon.CurrentMode.AspectRatio;
            }

            string query = _txtSearch != null ? _txtSearch.Text : null;
            var groups = mon.GetResolutionGroups(ConfigStore.Current.ShowAllResolutions, _ratioFilter, query);

            if (groups.Count == 0)
            {
                _listContainer.Children.Add(new TextBlock
                {
                    Text = Strings.T("没有匹配的分辨率或刷新率", "No matching display modes"),
                    FontSize = 11.5,
                    Foreground = Theme.Brush(_p.TextMuted),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 28, 0, 0)
                });
                return;
            }

            foreach (var grp in groups)
            {
                bool isCurrentRes = mon.CurrentMode != null &&
                                    mon.CurrentMode.Width == grp.Width &&
                                    mon.CurrentMode.Height == grp.Height;

                var card = new Border
                {
                    CornerRadius = new CornerRadius(11),
                    Margin = new Thickness(0, 0, 0, 8),
                    Padding = new Thickness(14, 11, 14, 9),
                    Background = Theme.Brush(isCurrentRes ? _p.CardActiveBg : _p.CardBg),
                    BorderBrush = Theme.Brush(isCurrentRes ? "#3B82F6" : _p.CardBorder),
                    BorderThickness = new Thickness(1)
                };

                var stack = new StackPanel();
                var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                topRow.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} × {1}", grp.Width, grp.Height),
                    FontSize = 15,
                    FontWeight = isCurrentRes ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = Theme.Brush(_p.TextPrimary),
                    VerticalAlignment = VerticalAlignment.Center
                });

                topRow.Children.Add(CreateTag(grp.AspectRatio, _p.TagBg, _p.TextMuted));
                if (!string.IsNullOrEmpty(grp.TierBadge))
                    topRow.Children.Add(CreateTag(grp.TierBadge, "#1F3B82F6", "#3B82F6"));
                if (isCurrentRes)
                    topRow.Children.Add(CreateTag(Strings.T("当前", "Active"), "#1F10B981", "#10B981"));

                stack.Children.Add(topRow);

                var hzWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                foreach (var mode in grp.Modes)
                {
                    if (_firstMatchedMode == null)
                    {
                        _firstMatchedMonitor = mon;
                        _firstMatchedMode = mode;
                    }

                    bool isExact = isCurrentRes &&
                                   mon.CurrentMode != null &&
                                   mon.CurrentMode.RefreshRate == mode.RefreshRate;

                    var content = new StackPanel { Orientation = Orientation.Horizontal };
                    if (isExact)
                    {
                        content.Children.Add(new Path
                        {
                            Data = Geometry.Parse("M4,12 L9,17 L20,6"),
                            Stroke = Brushes.White,
                            StrokeThickness = 2.1,
                            Width = 9.5,
                            Height = 9.5,
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(0, 0, 4, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        });
                    }
                    else if (mode.RefreshRate >= 120)
                    {
                        content.Children.Add(new Ellipse
                        {
                            Width = 4.5,
                            Height = 4.5,
                            Fill = Theme.Brush("#38BDF8"),
                            Margin = new Thickness(0, 0, 4, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        });
                    }

                    content.Children.Add(new TextBlock
                    {
                        Text = string.Format("{0} Hz", mode.RefreshRate),
                        FontSize = 13,
                        FontWeight = isExact ? FontWeights.Bold : FontWeights.Medium,
                        VerticalAlignment = VerticalAlignment.Center
                    });

                    var btn = new Button
                    {
                        Content = content,
                        ToolTip = Strings.T("左键切换 · 右键收藏为星标预设", "Click to switch · Right-click to star preset"),
                        Height = 32,
                        MinWidth = 74,
                        Padding = new Thickness(11, 0, 11, 0),
                        Margin = new Thickness(0, 0, 7, 6),
                        Style = isExact ? _hzActiveStyle : (mode.RefreshRate >= 120 ? _hzHighStyle : _hzNormalStyle)
                    };

                    MonitorInfo capturedMon = mon;
                    DisplayModeInfo capturedMode = mode;
                    btn.Click += (s, e) => SwitchToMode(capturedMon, capturedMode, null);
                    btn.MouseRightButtonUp += (s, e) =>
                    {
                        int dpi = capturedMon.DpiInfo != null ? capturedMon.DpiInfo.CurrentPercent : 0;
                        bool added = ConfigStore.TogglePreset(capturedMon.Index, capturedMode.Width, capturedMode.Height, capturedMode.RefreshRate, dpi);
                        RenderPresetsBar();
                        SetStatus(added ? Strings.T("已收藏星标预设: ", "Starred: ") + capturedMode.DisplayText : Strings.T("已取消星标收藏", "Unstarred"), "#F59E0B");
                    };
                    hzWrap.Children.Add(btn);
                }

                stack.Children.Add(hzWrap);
                card.Child = stack;
                _listContainer.Children.Add(card);
            }
        }

        private static Border CreateTag(string text, string bgHex, string fgHex)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = Theme.Brush(bgHex),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush(fgHex) }
            };
        }

        private bool ShowConfirmDialog(string title, string oldText, string newText)
        {
            var dlg = new ConfirmRevertWindow(title, oldText, newText);
            dlg.Owner = this;
            dlg.ShowDialog();
            return dlg.KeepChanges;
        }

        private void SwitchToMode(MonitorInfo mon, DisplayModeInfo target, int? targetDpi)
        {
            string msg;
            _isModalOpen = true;
            try
            {
                bool ok = DisplayService.SwitchWithConfirmation(
                    mon,
                    target,
                    targetDpi,
                    ConfigStore.Current.ConfirmBeforeKeep,
                    ShowConfirmDialog,
                    out msg);

                RefreshData();
                SetStatus(msg, ok ? "#10B981" : "#60A5FA");
            }
            finally
            {
                _isModalOpen = false;
            }
        }

        private void SetStatus(string text, string dotHex)
        {
            _txtStatus.Text = text;
            _txtStatus.Foreground = Theme.Brush(_p.TextSecondary);
            _statusDot.Background = Theme.Brush(dotHex);
        }
    }
}
