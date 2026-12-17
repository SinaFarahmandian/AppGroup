using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using WinRT.Interop;
using WinUIEx;

namespace AppGroup {
    public sealed partial class PopupWindow {
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const double CHROME_PAD = 12;
        private string _appliedPopupStyle = "Default";
        private WindowFrameHelper.FrameState? _savedFrame;

        private void ApplyWindowChrome(string style) {
            if (style == _appliedPopupStyle) return;
            _appliedPopupStyle = style;
            IntPtr hwnd = this.GetWindowHandle();

            if (style == "Default") {
                WindowFrameHelper.RestoreFrame(hwnd, ref _savedFrame);
                _windowHelper.SetSystemBackdrop(WindowHelper.BackdropType.AcrylicBase);
                _windowHelper.IsResizable = true;
                _windowHelper.HasBorder = true;
                int cornerPref = 0;
                int borderColor = unchecked((int)0xFFFFFFFF);
                NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
            }
            else {
                _windowHelper.SetSystemBackdrop(WindowHelper.BackdropType.None);
                this.SystemBackdrop = new TransparentTintBackdrop();
                _windowHelper.IsResizable = false;
                _windowHelper.HasBorder = false;
                int cornerPref = 1;
                int borderColor = unchecked((int)0xFFFFFFFE);
                NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
                WindowFrameHelper.RemoveFrame(hwnd, ref _savedFrame);
            }
        }

        private static string GetEffectiveStyle(SettingsHelper.AppSettings settings) {
            return settings.PopupTheme == "AppMode" ? (settings.PopupStyle ?? "Default") : "Default";
        }

        private void ApplyChromeStyle(SettingsHelper.AppSettings settings, string style) {
            ElementTheme theme = ResolveAppModeTheme();

            if (Content is FrameworkElement root)
                root.RequestedTheme = theme;
            ApplyCardBrush(theme);
            MainGrid.Background = null;

            bool isDark = theme == ElementTheme.Dark ||
                (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);

            bool translucent = style != "Solid" && IsTransparencyEnabled();
            double opacity = translucent ? settings.PopupOpacity / 100.0 : 1.0;

            byte baseValue = style == "Glass" && translucent ? (byte)255 : (isDark ? (byte)32 : (byte)243);
            byte r = baseValue;
            byte g = baseValue;
            byte b = baseValue;

            string tintSetting = settings.PopupTintColor ?? "Auto";
            if (SettingsHelper.TryParseHexColor(tintSetting, out byte cr, out byte cg, out byte cb)) {
                r = cr;
                g = cg;
                b = cb;
            }
            else if (tintSetting == "Accent"
                && Application.Current.Resources.TryGetValue("SystemAccentColorDark2", out object accent)) {
                var c = (Windows.UI.Color)accent;
                r = c.R;
                g = c.G;
                b = c.B;
            }

            static byte ToAlpha(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

            if (style == "Glass" && translucent) {
                var fill = new LinearGradientBrush {
                    StartPoint = new Windows.Foundation.Point(0, 0),
                    EndPoint = new Windows.Foundation.Point(1, 1)
                };
                fill.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(ToAlpha(opacity * 0.9), r, g, b),
                    Offset = 0
                });
                fill.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(ToAlpha(opacity * 0.3), r, g, b),
                    Offset = 0.3
                });
                fill.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(ToAlpha(opacity * 0.3), r, g, b),
                    Offset = 0.7
                });
                fill.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(ToAlpha(opacity * 0.75), r, g, b),
                    Offset = 1
                });
                PopupChrome.Background = fill;

                var rim = new LinearGradientBrush {
                    StartPoint = new Windows.Foundation.Point(0, 0),
                    EndPoint = new Windows.Foundation.Point(1, 1)
                };
                rim.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(235, 255, 255, 255),
                    Offset = 0
                });
                rim.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(90, 255, 255, 255),
                    Offset = 0.25
                });
                rim.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(55, 255, 255, 255),
                    Offset = 0.5
                });
                rim.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(90, 255, 255, 255),
                    Offset = 0.75
                });
                rim.GradientStops.Add(new GradientStop {
                    Color = Windows.UI.Color.FromArgb(215, 255, 255, 255),
                    Offset = 1
                });
                PopupChrome.BorderBrush = rim;
                PopupChrome.BorderThickness = new Thickness(2);
            }
            else {
                PopupChrome.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(ToAlpha(opacity), r, g, b));
                PopupChrome.BorderThickness = new Thickness(1);
                PopupChrome.BorderBrush = new SolidColorBrush(isDark
                    ? Windows.UI.Color.FromArgb(40, 255, 255, 255)
                    : Windows.UI.Color.FromArgb(40, 0, 0, 0));
            }

            PopupChrome.CornerRadius = new CornerRadius(settings.PopupCornerRadius);
        }

        private bool IsTransparencyEnabled() {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("EnableTransparency");
            return value is not int flag || flag != 0;
        }
    }
}
