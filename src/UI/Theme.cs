// SPDX-License-Identifier: MIT
// Copyright (c) 2026 QuickRes Contributors

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using QuickRes.Core;
using Drawing = System.Drawing;

namespace QuickRes.UI
{
    public sealed class ThemePalette
    {
        public bool IsLight { get; set; }
        public string OuterFrame { get; set; }
        public string ShellTop { get; set; }
        public string ShellBottom { get; set; }
        public string RimTop { get; set; }
        public string RimBottom { get; set; }
        public string CardBg { get; set; }
        public string CardActiveBg { get; set; }
        public string CardBorder { get; set; }
        public string FooterBg { get; set; }
        public string Divider { get; set; }
        public string TextPrimary { get; set; }
        public string TextSecondary { get; set; }
        public string TextMuted { get; set; }
        public string PillBg { get; set; }
        public string PillBorder { get; set; }
        public string PillHoverBg { get; set; }
        public string PillHoverBorder { get; set; }
        public string HighHzBg { get; set; }
        public string HighHzBorder { get; set; }
        public string TagBg { get; set; }
        public string InputBg { get; set; }
        public string SwitchTrackOff { get; set; }
        public string SwitchBorderOff { get; set; }
        public string ScrollThumb { get; set; }
        public string ScrollThumbHover { get; set; }
    }

    internal static class Theme
    {
        public static readonly FontFamily MainFont = new FontFamily("Segoe UI Variable, Microsoft YaHei UI, Segoe UI");

        public static bool IsLightActive()
        {
            string mode = ConfigStore.Current.ThemeMode;
            if (string.Equals(mode, "light", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(mode, "dark", StringComparison.OrdinalIgnoreCase)) return false;
            return ShellIntegration.IsSystemLightTheme();
        }

        public static ThemePalette Current
        {
            get
            {
                if (IsLightActive())
                {
                    return new ThemePalette
                    {
                        IsLight = true,
                        OuterFrame = "#CBD5E1",
                        ShellTop = "#F8FAFC",
                        ShellBottom = "#F1F5F9",
                        RimTop = "#FFFFFF",
                        RimBottom = "#E2E8F0",
                        CardBg = "#FFFFFF",
                        CardActiveBg = "#EFF6FF",
                        CardBorder = "#E2E8F0",
                        FooterBg = "#F1F5F9",
                        Divider = "#E2E8F0",
                        TextPrimary = "#0F172A",
                        TextSecondary = "#334155",
                        TextMuted = "#64748B",
                        PillBg = "#F1F5F9",
                        PillBorder = "#CBD5E1",
                        PillHoverBg = "#2563EB",
                        PillHoverBorder = "#3B82F6",
                        HighHzBg = "#EEF2FF",
                        HighHzBorder = "#C7D2FE",
                        TagBg = "#E2E8F0",
                        InputBg = "#FFFFFF",
                        SwitchTrackOff = "#CBD5E1",
                        SwitchBorderOff = "#94A3B8",
                        ScrollThumb = "#CBD5E1",
                        ScrollThumbHover = "#94A3B8"
                    };
                }

                return new ThemePalette
                {
                    IsLight = false,
                    OuterFrame = "#070A10",
                    ShellTop = "#10141F",
                    ShellBottom = "#0C1019",
                    RimTop = "#34FFFFFF",
                    RimBottom = "#14FFFFFF",
                    CardBg = "#131824",
                    CardActiveBg = "#162336",
                    CardBorder = "#1F2637",
                    FooterBg = "#0D111C",
                    Divider = "#1AFFFFFF",
                    TextPrimary = "#F8FAFC",
                    TextSecondary = "#E2E8F0",
                    TextMuted = "#94A3B8",
                    PillBg = "#1B2130",
                    PillBorder = "#283146",
                    PillHoverBg = "#2563EB",
                    PillHoverBorder = "#60A5FA",
                    HighHzBg = "#1B253A",
                    HighHzBorder = "#2E3F66",
                    TagBg = "#1E2638",
                    InputBg = "#141A27",
                    SwitchTrackOff = "#23293A",
                    SwitchBorderOff = "#343E56",
                    ScrollThumb = "#2B3347",
                    ScrollThumbHover = "#4A5878"
                };
            }
        }

        public static Brush Brush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static Color HexColor(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        /// <summary>
        /// Creates a managed Icon safely without leaking unmanaged GDI HICON handles.
        /// </summary>
        public static Drawing.Icon CreateMonitorIcon()
        {
            using (var bmp = new Drawing.Bitmap(32, 32))
            using (var g = Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Drawing.Color.Transparent);

                using (var bezel = new Drawing.SolidBrush(Drawing.Color.FromArgb(18, 24, 38)))
                using (var border = new Drawing.Pen(Drawing.Color.FromArgb(99, 102, 241), 2.2f))
                {
                    g.FillRectangle(bezel, 3, 4, 26, 18);
                    g.DrawRectangle(border, 3, 4, 26, 18);
                }
                using (var b1 = new Drawing.SolidBrush(Drawing.Color.FromArgb(56, 189, 248)))
                    g.FillRectangle(b1, 7, 8, 11, 4);
                using (var b2 = new Drawing.SolidBrush(Drawing.Color.FromArgb(16, 185, 129)))
                    g.FillRectangle(b2, 7, 14, 18, 4);
                using (var stand = new Drawing.SolidBrush(Drawing.Color.FromArgb(148, 163, 184)))
                {
                    g.FillRectangle(stand, 13, 23, 6, 3);
                    g.FillRectangle(stand, 9, 26, 14, 2);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var tempIcon = Drawing.Icon.FromHandle(hIcon))
                    {
                        return (Drawing.Icon)tempIcon.Clone();
                    }
                }
                finally
                {
                    NativeDisplay.DestroyIcon(hIcon);
                }
            }
        }

        public static ControlTemplate CreateSwitchTemplate(ThemePalette p)
        {
            string xaml = string.Format(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='CheckBox'>
    <StackPanel Orientation='Horizontal' VerticalAlignment='Center' Cursor='Hand' Background='Transparent'>
        <Border x:Name='Track' Width='34' Height='19' CornerRadius='9.5'
                Background='{0}' BorderBrush='{1}' BorderThickness='1'
                VerticalAlignment='Center'>
            <Border x:Name='Thumb' Width='13' Height='13' CornerRadius='6.5'
                    Background='#FFFFFF' HorizontalAlignment='Left' Margin='2,0,0,0'/>
        </Border>
        <ContentPresenter Margin='8,0,0,0' VerticalAlignment='Center'/>
    </StackPanel>
    <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='Track' Property='Background' Value='#3B82F6'/>
            <Setter TargetName='Track' Property='BorderBrush' Value='#60A5FA'/>
            <Setter TargetName='Thumb' Property='HorizontalAlignment' Value='Right'/>
            <Setter TargetName='Thumb' Property='Margin' Value='0,0,2,0'/>
        </Trigger>
    </ControlTemplate.Triggers>
</ControlTemplate>", p.SwitchTrackOff, p.SwitchBorderOff);
            return (ControlTemplate)XamlReader.Parse(xaml);
        }

        public static ResourceDictionary CreateSlimScrollBarResources(ThemePalette p)
        {
            string xaml = string.Format(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style x:Key='SlimThumb' TargetType='Thumb'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Thumb'>
                    <Border x:Name='ThumbBorder' Background='{0}' CornerRadius='3' Margin='1,0'/>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='ThumbBorder' Property='Background' Value='{1}'/>
                        </Trigger>
                        <Trigger Property='IsDragging' Value='True'>
                            <Setter TargetName='ThumbBorder' Property='Background' Value='#3B82F6'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='ScrollBar'>
        <Setter Property='Width' Value='6'/>
        <Setter Property='MinWidth' Value='6'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ScrollBar'>
                    <Grid Background='Transparent'>
                        <Track x:Name='PART_Track' IsDirectionReversed='True'>
                            <Track.Thumb>
                                <Thumb Style='{{StaticResource SlimThumb}}'/>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>", p.ScrollThumb, p.ScrollThumbHover);
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }

        public static Style CreateIconButtonStyle(string fgHex, string hoverBgHex, string hoverFgHex)
        {
            string xaml = string.Format(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='Button'>
    <Setter Property='Width' Value='32'/>
    <Setter Property='Height' Value='32'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Foreground' Value='{0}'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='Template'>
        <Setter.Value>
            <ControlTemplate TargetType='Button'>
                <Border x:Name='Bd' Background='{{TemplateBinding Background}}' CornerRadius='7'>
                    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='Bd' Property='Background' Value='{1}'/>
                        <Setter Property='Foreground' Value='{2}'/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>", fgHex, hoverBgHex, hoverFgHex);
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreatePillButtonStyle(string normalBg, string normalBorder, string normalFg, string hoverBg, string hoverBorder, string hoverFg)
        {
            string xaml = string.Format(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='Button'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Foreground' Value='{2}'/>
    <Setter Property='Background' Value='{0}'/>
    <Setter Property='BorderBrush' Value='{1}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Template'>
        <Setter.Value>
            <ControlTemplate TargetType='Button'>
                <Border x:Name='Bd'
                        Background='{{TemplateBinding Background}}'
                        BorderBrush='{{TemplateBinding BorderBrush}}'
                        BorderThickness='{{TemplateBinding BorderThickness}}'
                        CornerRadius='7'
                        Padding='{{TemplateBinding Padding}}'>
                    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='Bd' Property='Background' Value='{3}'/>
                        <Setter TargetName='Bd' Property='BorderBrush' Value='{4}'/>
                        <Setter Property='Foreground' Value='{5}'/>
                    </Trigger>
                    <Trigger Property='IsPressed' Value='True'>
                        <Setter TargetName='Bd' Property='Opacity' Value='0.85'/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>", normalBg, normalBorder, normalFg, hoverBg, hoverBorder, hoverFg);
            return (Style)XamlReader.Parse(xaml);
        }
    }
}
