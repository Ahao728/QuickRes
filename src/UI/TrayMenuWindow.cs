// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QuickRes.Core;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace QuickRes.UI
{
    /// <summary>
    /// Modern theme-matched WPF tray popup menu (replaces legacy WinForms gray ContextMenuStrip).
    /// </summary>
    public sealed class TrayMenuWindow : Window
    {
        public TrayMenuWindow(Action onOpenPanel, Action<DisplayPreset> onApplyPreset, Action onExitApp)
        {
            var p = Theme.Current;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            FontFamily = Theme.MainFont;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            var itemStyle = Theme.CreatePillButtonStyle("Transparent", "Transparent", p.TextPrimary, p.PillHoverBg, p.PillHoverBorder, "#FFFFFF");

            var border = new Border
            {
                Width = 236,
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush(p.ShellTop),
                BorderBrush = Theme.Brush(p.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6)
            };

            var stack = new StackPanel();

            var btnOpen = CreateMenuButton(Strings.T("⚡ 打开 QuickRes 面板", "⚡ Open QuickRes"), itemStyle, true);
            btnOpen.Click += (s, e) => { Close(); if (onOpenPanel != null) onOpenPanel(); };
            stack.Children.Add(btnOpen);

            var presets = ConfigStore.Current.Presets;
            if (presets != null && presets.Count > 0)
            {
                stack.Children.Add(CreateSeparator(p.Divider));
                stack.Children.Add(new TextBlock
                {
                    Text = Strings.T("常用预设 (一键切换)", "Pinned Presets"),
                    FontSize = 10,
                    Foreground = Theme.Brush(p.TextMuted),
                    Margin = new Thickness(10, 2, 0, 4)
                });

                for (int i = 0; i < presets.Count; i++)
                {
                    DisplayPreset preset = presets[i];
                    string hk = "";
                    if (i < 3 && ConfigStore.Current.PresetHotkeys != null && i < ConfigStore.Current.PresetHotkeys.Count && ConfigStore.Current.PresetHotkeys[i].VirtualKey != 0)
                        hk = "  [" + ConfigStore.Current.PresetHotkeys[i].DisplayLabel + "]";
                    var btnPreset = CreateMenuButton("★ " + preset.Label + hk, itemStyle, false);
                    btnPreset.Click += (s, e) => { Close(); if (onApplyPreset != null) onApplyPreset(preset); };
                    stack.Children.Add(btnPreset);
                }
            }

            stack.Children.Add(CreateSeparator(p.Divider));

            var btnExit = CreateMenuButton(Strings.T("彻底退出 QuickRes", "Exit QuickRes"), itemStyle, false);
            btnExit.Click += (s, e) => { Close(); if (onExitApp != null) onExitApp(); };
            stack.Children.Add(btnExit);

            border.Child = stack;
            Content = border;

            bool isClosing = false;
            Closing += (s, e) => { isClosing = true; };
            SourceInitialized += (s, e) => PositionNearCursor();
            Deactivated += (s, e) => { if (!isClosing) { try { Close(); } catch { } } };
        }

        private static Button CreateMenuButton(string text, Style style, bool bold)
        {
            return new Button
            {
                Content = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Left
                },
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Height = 30,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 1, 0, 1),
                Style = style
            };
        }

        private static Border CreateSeparator(string hex)
        {
            return new Border
            {
                Height = 1,
                Background = Theme.Brush(hex),
                Margin = new Thickness(6, 5, 6, 5)
            };
        }

        private void PositionNearCursor()
        {
            UpdateLayout();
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

            double w = ActualWidth > 0 ? ActualWidth : 236;
            double h = ActualHeight > 0 ? ActualHeight : 140;
            double x = cursor.X / scaleX - w + 16;
            double y = cursor.Y / scaleY - h - 8;

            double waLeft = wa.Left / scaleX;
            double waTop = wa.Top / scaleY;
            double waRight = wa.Right / scaleX;
            double waBottom = wa.Bottom / scaleY;

            if (x < waLeft + 6) x = waLeft + 6;
            if (x + w > waRight - 6) x = waRight - w - 6;
            if (y < waTop + 6) y = cursor.Y / scaleY + 8;
            if (y + h > waBottom - 6) y = waBottom - h - 6;

            Left = x;
            Top = y;
        }
    }
}
