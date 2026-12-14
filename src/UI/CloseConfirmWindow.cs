// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QuickRes.Core;

namespace QuickRes.UI
{
    public enum CloseChoice
    {
        Cancel,
        ExitApp,
        HideToTray
    }

    public sealed class CloseConfirmWindow : Window
    {
        public CloseChoice Choice { get; private set; }
        public bool DontAskAgain { get; private set; }

        public CloseConfirmWindow()
        {
            var p = Theme.Current;
            Choice = CloseChoice.Cancel;
            DontAskAgain = false;

            Title = Strings.T("关闭 QuickRes", "Close QuickRes");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = Theme.MainFont;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            var outer = new Border
            {
                Width = 440,
                CornerRadius = new CornerRadius(14),
                Background = Theme.Brush(p.ShellTop),
                BorderThickness = new Thickness(1),
                BorderBrush = Theme.Brush(p.CardBorder),
                Padding = new Thickness(24, 22, 24, 20)
            };

            var root = new StackPanel();

            root.Children.Add(new TextBlock
            {
                Text = Strings.T("您希望如何关闭 QuickRes？", "How would you like to close QuickRes?"),
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(p.TextPrimary)
            });

            root.Children.Add(new TextBlock
            {
                Text = Strings.T("隐藏到后台托盘可继续使用全局快捷键；直接退出则彻底释放内存。", "Hide to tray to keep global hotkeys active, or exit to free all memory."),
                FontSize = 13,
                Foreground = Theme.Brush(p.TextMuted),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 18)
            });

            // Action buttons row
            var btnGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var btnTray = new Button
            {
                Content = Strings.T("隐藏到后台托盘", "Hide to Tray"),
                Height = 38,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Style = Theme.CreatePillButtonStyle("#2563EB", "#3B82F6", "#FFFFFF", "#3B82F6", "#60A5FA", "#FFFFFF")
            };
            btnTray.Click += (s, e) => { Choice = CloseChoice.HideToTray; DialogResult = true; Close(); };

            var btnExit = new Button
            {
                Content = Strings.T("直接退出软件", "Exit App"),
                Height = 38,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Style = Theme.CreatePillButtonStyle(p.PillBg, p.PillBorder, p.TextPrimary, "#DC2626", "#EF4444", "#FFFFFF")
            };
            btnExit.Click += (s, e) => { Choice = CloseChoice.ExitApp; DialogResult = true; Close(); };

            Grid.SetColumn(btnTray, 0);
            Grid.SetColumn(btnExit, 2);
            btnGrid.Children.Add(btnTray);
            btnGrid.Children.Add(btnExit);
            root.Children.Add(btnGrid);

            // Footer row: "Don't ask again" switch + Cancel
            var foot = new Grid();
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var chkDontAsk = new CheckBox
            {
                Content = new TextBlock
                {
                    Text = Strings.T("记住选择，下次不再提示", "Remember choice, don't ask again"),
                    FontSize = 12.5,
                    Foreground = Theme.Brush(p.TextSecondary)
                },
                Template = Theme.CreateSwitchTemplate(p),
                VerticalAlignment = VerticalAlignment.Center
            };
            chkDontAsk.Checked += (s, e) => DontAskAgain = true;
            chkDontAsk.Unchecked += (s, e) => DontAskAgain = false;

            var btnCancel = new Button
            {
                Content = Strings.T("取消", "Cancel"),
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
                FontSize = 12.5,
                Style = Theme.CreatePillButtonStyle("Transparent", "Transparent", p.TextMuted, p.TagBg, p.CardBorder, p.TextPrimary)
            };
            btnCancel.Click += (s, e) => { Choice = CloseChoice.Cancel; DialogResult = false; Close(); };

            Grid.SetColumn(chkDontAsk, 0);
            Grid.SetColumn(btnCancel, 1);
            foot.Children.Add(chkDontAsk);
            foot.Children.Add(btnCancel);
            root.Children.Add(foot);

            outer.Child = root;
            Content = outer;

            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Choice = CloseChoice.Cancel;
                    DialogResult = false;
                    Close();
                }
            };
        }
    }
}
