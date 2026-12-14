// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using QuickRes.Core;

namespace QuickRes.UI
{
    public sealed class ConfirmRevertWindow : Window
    {
        private int _secondsLeft = 15;
        private readonly TextBlock _txtCountdown;
        private readonly Border _progressFill;
        private readonly Button _btnRevert;
        private readonly DispatcherTimer _timer;
        private const double BarMaxWidth = 340;

        public bool KeepChanges { get; private set; }

        public ConfirmRevertWindow(string monitorTitle, string oldMode, string newMode)
        {
            var p = Theme.Current;
            KeepChanges = false;
            Title = Strings.T("确认显示设置", "Confirm Display Settings");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.MainFont;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            var outer = new Border
            {
                Width = 384,
                CornerRadius = new CornerRadius(14),
                Background = Theme.Brush(p.ShellTop),
                BorderThickness = new Thickness(1),
                BorderBrush = Theme.Brush(p.CardBorder),
                Padding = new Thickness(20, 18, 20, 18)
            };

            var root = new StackPanel();
            root.Children.Add(new TextBlock
            {
                Text = Strings.T("保留当前的显示设置？", "Keep these display settings?"),
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(p.TextPrimary)
            });
            root.Children.Add(new TextBlock
            {
                Text = monitorTitle,
                FontSize = 11,
                Foreground = Theme.Brush(p.TextMuted),
                Margin = new Thickness(0, 2, 0, 12)
            });

            var compCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = Theme.Brush(p.CardBg),
                BorderBrush = Theme.Brush(p.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = Strings.T("切换前", "Before"), FontSize = 10, Foreground = Theme.Brush(p.TextMuted) });
            left.Children.Add(new TextBlock { Text = oldMode, FontSize = 11.5, Foreground = Theme.Brush(p.TextSecondary), Margin = new Thickness(0, 2, 0, 0) });

            var arrow = new TextBlock
            {
                Text = "→",
                FontSize = 14,
                Foreground = Theme.Brush("#3B82F6"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0)
            };

            var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
            right.Children.Add(new TextBlock { Text = Strings.T("新设置", "After"), FontSize = 10, Foreground = Theme.Brush("#10B981"), HorizontalAlignment = HorizontalAlignment.Right });
            right.Children.Add(new TextBlock { Text = newMode, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush(p.TextPrimary), Margin = new Thickness(0, 2, 0, 0) });

            Grid.SetColumn(left, 0);
            Grid.SetColumn(arrow, 1);
            Grid.SetColumn(right, 2);
            grid.Children.Add(left);
            grid.Children.Add(arrow);
            grid.Children.Add(right);
            compCard.Child = grid;
            root.Children.Add(compCard);

            _txtCountdown = new TextBlock
            {
                Text = Strings.T("画面正常请点击保留，否则 15 秒后自动恢复", "Click Keep if display looks OK, else reverting in 15s"),
                FontSize = 11.5,
                Foreground = Theme.Brush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 7)
            };
            root.Children.Add(_txtCountdown);

            var barTrack = new Border
            {
                Height = 4,
                Width = BarMaxWidth,
                CornerRadius = new CornerRadius(2),
                Background = Theme.Brush(p.TagBg),
                Margin = new Thickness(0, 0, 0, 14),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _progressFill = new Border
            {
                Height = 4,
                Width = BarMaxWidth,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Theme.Brush("#3B82F6")
            };
            barTrack.Child = _progressFill;
            root.Children.Add(barTrack);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            _btnRevert = new Button
            {
                Content = Strings.T("立即恢复 (15s)", "Revert (15s)"),
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 0),
                FontSize = 12,
                Style = Theme.CreatePillButtonStyle(p.PillBg, p.PillBorder, p.TextPrimary, p.TagBg, p.TextMuted, p.TextPrimary)
            };
            _btnRevert.Click += (s, e) => { KeepChanges = false; DialogResult = false; Close(); };

            var btnKeep = new Button
            {
                Content = Strings.T("保留更改", "Keep"),
                Height = 30,
                Padding = new Thickness(16, 0, 16, 0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Style = Theme.CreatePillButtonStyle("#2563EB", "#3B82F6", "#FFFFFF", "#3B82F6", "#60A5FA", "#FFFFFF")
            };
            btnKeep.Click += (s, e) => { KeepChanges = true; DialogResult = true; Close(); };

            btnRow.Children.Add(_btnRevert);
            btnRow.Children.Add(btnKeep);
            root.Children.Add(btnRow);

            outer.Child = root;
            Content = outer;

            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { KeepChanges = false; DialogResult = false; Close(); }
                else if (e.Key == Key.Enter) { KeepChanges = true; DialogResult = true; Close(); }
            };

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) =>
            {
                _secondsLeft--;
                if (_secondsLeft <= 0)
                {
                    _timer.Stop();
                    KeepChanges = false;
                    DialogResult = false;
                    Close();
                }
                else
                {
                    _txtCountdown.Text = string.Format(
                        Strings.T("画面正常请点击保留，否则 {0} 秒后自动恢复", "Reverting automatically in {0}s"),
                        _secondsLeft);
                    _btnRevert.Content = string.Format(Strings.T("立即恢复 ({0}s)", "Revert ({0}s)"), _secondsLeft);
                    _progressFill.Width = BarMaxWidth * (_secondsLeft / 15.0);
                }
            };
            _timer.Start();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_timer != null) _timer.Stop();
            base.OnClosed(e);
        }
    }
}
