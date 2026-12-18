using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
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
        private SoftBlurLayer? _softBlur;

        private void ReleaseSoftBlur() {
            _softBlur?.Dispose();
            _softBlur = null;
        }

        private void ApplyWindowChrome(string style) {
            if (style == _appliedPopupStyle) return;
            ReleaseSoftBlur();
            _appliedPopupStyle = style;
            IntPtr hwnd = this.GetWindowHandle();

            bool blur = style == "Blur" || style == "SoftBlur";
            if (style == "Default" || blur) {
                WindowFrameHelper.RestoreFrame(hwnd, ref _savedFrame);
                _windowHelper.IsResizable = true;
                _windowHelper.HasBorder = true;
                if (style == "SoftBlur") {
                    _windowHelper.SetSystemBackdrop(WindowHelper.BackdropType.None);
                    this.SystemBackdrop = new TransparentTintBackdrop();
                }
                else {
                    _windowHelper.SetSystemBackdrop(blur
                        ? WindowHelper.BackdropType.AcrylicThin
                        : WindowHelper.BackdropType.AcrylicBase);
                }
                int cornerPref = blur ? 2 : 0;
                int borderColor = blur ? unchecked((int)0xFFFFFFFE) : unchecked((int)0xFFFFFFFF);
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

            if (style == "Blur" || style == "SoftBlur") {
                var tint = Windows.UI.Color.FromArgb(255, r, g, b);
                if (style == "SoftBlur") {
                    if (translucent && settings.PopupBlurStrength > 0) {
                        _softBlur ??= SoftBlurLayer.TryCreate(this.GetWindowHandle());
                        _softBlur?.SetStrength(settings.PopupBlurStrength);
                        if (_softBlur == null) opacity = 1;
                    }
                    else {
                        ReleaseSoftBlur();
                    }
                    PopupChrome.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(ToAlpha(opacity), r, g, b));
                }
                else {
                    bool applied = translucent && _windowHelper.TrySetThinAcrylicTint(tint, (float)opacity);
                    PopupChrome.Background = new SolidColorBrush(applied ? Microsoft.UI.Colors.Transparent : tint);
                }
                PopupChrome.BorderBrush = null;
                PopupChrome.BorderThickness = new Thickness(0);
                PopupChrome.CornerRadius = new CornerRadius(0);
                return;
            }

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

        private void ApplyItemHoverStyle(GridView gridView) {
            string style = GetEffectiveStyle(SettingsHelper.GetCurrentSettings());
            if (style == "Default") return;

            ElementTheme theme = ResolveAppModeTheme();
            bool isDark = theme == ElementTheme.Dark ||
                (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);

            string shade = isDark ? "FFFFFF" : "000000";
            string hover = "#" + (isDark ? "22" : "18") + shade;
            string pressed = "#" + (isDark ? "38" : "2A") + shade;

            string xaml = @"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""GridViewItem"">
            <Setter Property=""Background"" Value=""Transparent""/>
            <Setter Property=""Padding"" Value=""0""/>
            <Setter Property=""Margin"" Value=""0""/>
            <Setter Property=""MinWidth"" Value=""0""/>
            <Setter Property=""MinHeight"" Value=""0""/>
            <Setter Property=""UseSystemFocusVisuals"" Value=""True""/>
            <Setter Property=""HorizontalContentAlignment"" Value=""Center""/>
            <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
            <Setter Property=""Template"">
                <Setter.Value>
                    <ControlTemplate TargetType=""GridViewItem"">
                        <Grid Background=""Transparent"">
                            <Border x:Name=""Tile"" Margin=""2"" CornerRadius=""8"" Background=""Transparent""/>
                            <ContentPresenter
                                Content=""{TemplateBinding Content}""
                                ContentTemplate=""{TemplateBinding ContentTemplate}""
                                ContentTransitions=""{TemplateBinding ContentTransitions}""
                                HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""
                                Padding=""{TemplateBinding Padding}""/>
                            <VisualStateManager.VisualStateGroups>
                                <VisualStateGroup x:Name=""CommonStates"">
                                    <VisualState x:Name=""Normal""/>
                                    <VisualState x:Name=""PointerOver"">
                                        <VisualState.Setters>
                                            <Setter Target=""Tile.Background"" Value=""__HOVER__""/>
                                        </VisualState.Setters>
                                    </VisualState>
                                    <VisualState x:Name=""Pressed"">
                                        <VisualState.Setters>
                                            <Setter Target=""Tile.Background"" Value=""__PRESSED__""/>
                                        </VisualState.Setters>
                                    </VisualState>
                                    <VisualState x:Name=""PointerOverPressed"">
                                        <VisualState.Setters>
                                            <Setter Target=""Tile.Background"" Value=""__PRESSED__""/>
                                        </VisualState.Setters>
                                    </VisualState>
                                </VisualStateGroup>
                            </VisualStateManager.VisualStateGroups>
                        </Grid>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>";

            xaml = xaml.Replace("__HOVER__", hover).Replace("__PRESSED__", pressed);
            gridView.ItemContainerStyle = (Style)XamlReader.Load(xaml);
        }
    }
}
