using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppGroup {
    public sealed partial class SettingsPage : Page {
        private SettingsHelper.AppSettings _settings;
        private readonly DispatcherQueue _dispatcherQueue;
        private bool _isLoading = true;
        private CancellationTokenSource? _sliderSaveCts;

        public SettingsPage() {
            this.InitializeComponent();

            // Get the dispatcher queue for UI thread operations
            _dispatcherQueue = DispatcherQueue.GetForCurrentThread();


            this.Loaded += SettingsPage_Loaded;
        }

        private async void SettingsPage_Loaded(object sender, RoutedEventArgs e) {
            try {
                await LoadCurrentSettingsAsync();
                ThemeComboBox.SelectionChanged += ThemeComboBox_SelectionChanged;
                PopupThemeComboBox.SelectionChanged += PopupThemeComboBox_SelectionChanged;
                AccentBackgroundToggle.Toggled += AccentBackgroundToggle_Toggled;
                PopupStyleComboBox.SelectionChanged += PopupStyleComboBox_SelectionChanged;
                PopupTintComboBox.SelectionChanged += PopupTintComboBox_SelectionChanged;
                PopupTintHexBox.TextChanged += PopupTintHexBox_TextChanged;
                CornerRadiusSlider.ValueChanged += PopupSlider_ValueChanged;
                OpacitySlider.ValueChanged += PopupSlider_ValueChanged;
                BlurStrengthSlider.ValueChanged += PopupSlider_ValueChanged;
                GapSlider.ValueChanged += PopupSlider_ValueChanged;
                // Wire up toggle events after loading to prevent firing during init

                SystemTrayToggle.Toggled += SystemTrayToggle_Toggled;
                StartupToggle.Toggled += StartupToggle_Toggled;
                GrayscaleIconToggle.Toggled += GrayScaleToggle_Toggled;
                WindowSlideAnimationToggle.Toggled += WindowSlideAnimationToggle_Toggled;
                ContentSlideAnimationToggle.Toggled += ContentSlideAnimationToggle_Toggled;
                LaunchAllToggle.Toggled += LaunchAllToggle_Toggled;
                LanguageComboBox.SelectionChanged += LanguageComboBox_SelectionChanged;
                Loc.LanguageChanged += OnLanguageChanged;
                this.Unloaded += (s, args) => Loc.LanguageChanged -= OnLanguageChanged;
                _isLoading = false;
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error in SettingsPage_Loaded: {ex.Message}");
                _isLoading = false;
            }
        }

        private async void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            if (_isLoading) return;
            try {
                await SaveSettingsAsync();
                var requestedTheme = _settings.AppTheme switch {
                    "Light" => ElementTheme.Light,
                    "Dark" => ElementTheme.Dark,
                    _ => ElementTheme.Default
                };
                ApplyThemeToPage(requestedTheme);
                if (App.Current is App app)
                    app.ApplyTheme(requestedTheme);
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving theme: {ex.Message}");
            }
        }
        private void ApplyThemeToPage(ElementTheme theme) {
            this.RequestedTheme = theme;
        }

        private async Task LoadCurrentSettingsAsync() {
            try {
                _settings = await SettingsHelper.LoadSettingsAsync();
                PopulateLanguages(_settings.Language);
                ThemeComboBox.SelectedIndex = _settings.AppTheme switch {
                    "Light" => 0,
                    "Dark" => 1,
                    _ => 2  // "System"
                };

                PopupThemeComboBox.SelectedIndex = _settings.PopupTheme switch {
                    "Light" => 0,
                    "Dark" => 1,
                    "AppMode" => 2,
                    _ => 3  // "WindowsMode"
                };
                AccentBackgroundToggle.IsOn = _settings.PopupAccentBackground;
                UpdateAccentBackgroundState(_settings.PopupTheme);
                SelectByTag(PopupStyleComboBox, _settings.PopupStyle);
                if (SettingsHelper.TryParseHexColor(_settings.PopupTintColor, out _, out _, out _)) {
                    SelectByTag(PopupTintComboBox, "Custom");
                    PopupTintHexBox.Text = _settings.PopupTintColor;
                }
                else {
                    SelectByTag(PopupTintComboBox, _settings.PopupTintColor);
                }
                CornerRadiusSlider.Value = _settings.PopupCornerRadius;
                OpacitySlider.Value = _settings.PopupOpacity;
                BlurStrengthSlider.Value = _settings.PopupBlurStrength;
                GapSlider.Value = _settings.PopupGap;
                UpdateSliderLabels();
                UpdateTintHexVisibility();
                RefreshStyleControlsState();
                var theme = _settings.AppTheme switch {
                    "Light" => ElementTheme.Light,
                    "Dark" => ElementTheme.Dark,
                    _ => ElementTheme.Default
                };

                ApplyThemeToPage(theme);
                // Update UI with current settings
                SystemTrayToggle.IsOn = _settings.ShowSystemTrayIcon;
                StartupToggle.IsOn = _settings.RunAtStartup;
                GrayscaleIconToggle.IsOn = _settings.UseGrayscaleIcon;
                WindowSlideAnimationToggle.IsOn = _settings.EnableWindowSlideAnimation;
                LaunchAllToggle.IsOn = _settings.EnableLaunchAll;
                ContentSlideAnimationToggle.IsOn = _settings.EnableContentSlideAnimation;
                // Verify startup setting matches registry
                bool isInRegistry = SettingsHelper.IsInStartupRegistry();
                if (_settings.RunAtStartup != isInRegistry) {
                    // Sync the setting with actual registry state
                    _settings.RunAtStartup = isInRegistry;
                    StartupToggle.IsOn = isInRegistry;
                    await SettingsHelper.SaveSettingsAsync(_settings);
                }
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error loading settings in page: {ex.Message}");
                // Fallback to defaults
                _settings = new SettingsHelper.AppSettings();
                SystemTrayToggle.IsOn = true;
                StartupToggle.IsOn = true;
                GrayscaleIconToggle.IsOn = false;
            }
        }
        // Item 0 ("Use system language") is declared in XAML; the rest come from Loc, one per Languages/*.json.
        private void PopulateLanguages(string selectedTag) {
            while (LanguageComboBox.Items.Count > 1) LanguageComboBox.Items.RemoveAt(1);
            foreach (var language in Loc.GetAvailableLanguages()) {
                string label = language.IsDraft ? language.Name + " (beta)" : language.Name;
                LanguageComboBox.Items.Add(new ComboBoxItem { Content = label, Tag = language.Tag });
            }
            var match = LanguageComboBox.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => string.Equals(i.Tag as string, selectedTag, StringComparison.OrdinalIgnoreCase));
            LanguageComboBox.SelectedItem = match ?? LanguageComboBox.Items[0];
        }

        private async void LanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            if (_isLoading) return;
            try {
                _settings.Language = (LanguageComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "System";
                await SaveSettingsAsync();
                Loc.SetLanguage(_settings.Language);   // refreshes every loc:Loc.Uid element, then raises LanguageChanged
                // Jump list labels live in Windows until rebuilt: clear the markers so a clicked group rebuilds, and rebuild now
                foreach (string f in Directory.EnumerateFiles(AppPaths.BaseDataPath, "jl_*")) File.Delete(f);
                Program.SyncGroupJumpLists();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error changing language: {ex.Message}");
            }
        }

        // A closed ComboBox can keep showing the old text of its selected item, so select it again.
        // Done after the current event finishes, with _isLoading set so the other handlers ignore it.
        private void OnLanguageChanged() {
            _dispatcherQueue.TryEnqueue(() => {
                _isLoading = true;
                try {
                    foreach (var box in new[] { LanguageComboBox, ThemeComboBox, PopupThemeComboBox, PopupStyleComboBox, PopupTintComboBox }) {
                        int index = box.SelectedIndex;
                        box.SelectedIndex = -1;
                        box.SelectedIndex = index;
                    }
                }
                finally { _isLoading = false; }
            });
        }

        private async void LaunchAllToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;
            try {
                await SaveSettingsAsync();
                ExtensionManager.NotifyGroupsChanged();   // extensions get the new LaunchAll value (Configure)
                // Let the next group click rebuild its jump list with the new setting
                foreach (string f in Directory.EnumerateFiles(AppPaths.BaseDataPath, "jl_*")) File.Delete(f);
                Program.SyncGroupJumpLists();   // update each group's jump list now
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving launch-all setting: {ex.Message}");
                _isLoading = true;
                LaunchAllToggle.IsOn = !LaunchAllToggle.IsOn;
                _isLoading = false;
            }
        }
        private async void SystemTrayToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;

            try {
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving system tray settings: {ex.Message}");
                // Revert the toggle if saving failed
                _isLoading = true;
                SystemTrayToggle.IsOn = !SystemTrayToggle.IsOn;
                _isLoading = false;
            }
        }

        private async void StartupToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;

            try {
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving startup settings: {ex.Message}");
                // Revert the toggle if saving failed
                _isLoading = true;
                StartupToggle.IsOn = !StartupToggle.IsOn;
                _isLoading = false;
            }
        }

        private async void GrayScaleToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;

            try {
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving grayscale settings: {ex.Message}");
                // Revert the toggle if saving failed
                _isLoading = true;
                GrayscaleIconToggle.IsOn = !GrayscaleIconToggle.IsOn;
                _isLoading = false;
            }
        }




        private async void PopupThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            if (_isLoading) return;
            try {
                var selected = (PopupThemeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
                UpdateAccentBackgroundState(selected);
                RefreshStyleControlsState();
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving popup theme: {ex.Message}");
            }
        }
        private void UpdateAccentBackgroundState(string popupTheme) {
            bool isWindowsMode = popupTheme == "WindowsMode";
            AccentBackgroundToggle.IsEnabled = isWindowsMode;
            AccentBackgroundInfoBar.IsOpen = !isWindowsMode;
        }
        private async void AccentBackgroundToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;
            try {
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving accent background setting: {ex.Message}");
                _isLoading = true;
                AccentBackgroundToggle.IsOn = !AccentBackgroundToggle.IsOn;
                _isLoading = false;
            }
        }
        private void UpdateSliderLabels() {
            CornerRadiusValue.Text = $"{(int)CornerRadiusSlider.Value} px";
            OpacityValue.Text = $"{(int)OpacitySlider.Value}%";
            BlurStrengthValue.Text = $"{(int)BlurStrengthSlider.Value}%";
            GapValue.Text = $"{(int)GapSlider.Value} px";
        }

        private void RefreshStyleControlsState() {
            string theme = (PopupThemeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "WindowsMode";
            string style = (PopupStyleComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Default";
            bool appMode = theme == "AppMode";

            PopupStyleComboBox.IsEnabled = appMode;
            bool softBlur = style == "SoftBlur";
            BlurStrengthCard.Visibility = appMode && softBlur ? Visibility.Visible : Visibility.Collapsed;
            CornerRadiusSlider.IsEnabled = appMode && style != "Default" && style != "Blur" && !softBlur;
            OpacitySlider.IsEnabled = appMode && (style == "Rounded" || style == "Glass" || style == "Blur" || softBlur);
            PopupTintComboBox.IsEnabled = appMode && style != "Default";
            PopupTintHexBox.IsEnabled = appMode && style != "Default";
            PopupStyleInfoBar.IsOpen = !appMode;
        }

        private static void SelectByTag(ComboBox box, string tag) {
            foreach (var item in box.Items) {
                if (item is ComboBoxItem c && string.Equals(c.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase)) {
                    box.SelectedItem = c;
                    return;
                }
            }
            box.SelectedIndex = 0;
        }

        private void UpdateTintHexVisibility() {
            string tag = (PopupTintComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
            PopupTintHexBox.Visibility = tag == "Custom" ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void PopupTintComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            UpdateTintHexVisibility();
            if (_isLoading) return;
            try {
                await SavePopupOptionsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving popup tint: {ex.Message}");
            }
        }

        private async void PopupTintHexBox_TextChanged(object sender, TextChangedEventArgs e) {
            if (_isLoading) return;
            if (!SettingsHelper.TryParseHexColor(PopupTintHexBox.Text, out _, out _, out _)) return;

            await QueuePopupSaveAsync();
        }

        private async void PopupStyleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
            if (_isLoading) return;
            try {
                RefreshStyleControlsState();
                await SavePopupOptionsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving popup style: {ex.Message}");
            }
        }

        private async void PopupSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e) {
            UpdateSliderLabels();
            if (_isLoading) return;

            await QueuePopupSaveAsync();
        }

        private async Task QueuePopupSaveAsync() {
            _sliderSaveCts?.Cancel();
            _sliderSaveCts?.Dispose();
            _sliderSaveCts = new CancellationTokenSource();
            var token = _sliderSaveCts.Token;

            try {
                await Task.Delay(250, token);
                token.ThrowIfCancellationRequested();
                await SavePopupOptionsAsync();
            }
            catch (OperationCanceledException) {
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving popup slider settings: {ex.Message}");
            }
        }

        private async Task SavePopupOptionsAsync() {
            if (_settings == null || _isLoading) return;
            _sliderSaveCts?.Cancel();
            ReadPopupOptions();
            await SettingsHelper.SaveSettingsAsync(_settings);
        }

        private void ReadPopupOptions() {
            _settings.PopupStyle = (PopupStyleComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Default";
            _settings.PopupCornerRadius = (int)CornerRadiusSlider.Value;
            _settings.PopupOpacity = (int)OpacitySlider.Value;
            _settings.PopupBlurStrength = (int)BlurStrengthSlider.Value;
            _settings.PopupGap = (int)GapSlider.Value;
            string tintTag = (PopupTintComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
            if (tintTag == "Custom") {
                if (SettingsHelper.TryParseHexColor(PopupTintHexBox.Text, out _, out _, out _))
                    _settings.PopupTintColor = SettingsHelper.NormalizeHex(PopupTintHexBox.Text);
            }
            else {
                _settings.PopupTintColor = tintTag;
            }
        }

        private async Task SaveSettingsAsync() {
            try {
                if (_settings == null) {
                    _settings = new SettingsHelper.AppSettings();
                }

                // Update settings from UI
                _settings.ShowSystemTrayIcon = SystemTrayToggle.IsOn;
                _settings.RunAtStartup = StartupToggle.IsOn;
                _settings.UseGrayscaleIcon = GrayscaleIconToggle.IsOn;
                _settings.EnableWindowSlideAnimation = WindowSlideAnimationToggle.IsOn;
                _settings.EnableContentSlideAnimation = ContentSlideAnimationToggle.IsOn;
                _settings.EnableLaunchAll = LaunchAllToggle.IsOn;
                _settings.PopupAccentBackground = AccentBackgroundToggle.IsOn;
                _settings.AppTheme = (ThemeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "System";
                _settings.PopupTheme = (PopupThemeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "WindowsMode";

                _sliderSaveCts?.Cancel();
                ReadPopupOptions();
                // Save to file
                await SettingsHelper.SaveSettingsAsync(_settings);

                // Apply settings immediately (but safely)
                await Task.Run(() => {
                    try {
                        ApplySystemTraySettings();
                        ApplyStartupSettings();
                    }
                    catch (Exception ex) {
                        Debug.WriteLine($"Error applying settings: {ex.Message}");
                    }
                });
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving settings: {ex.Message}");
                throw; // Re-throw to let the caller handle it
            }
        }
        private async void WindowSlideAnimationToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;
            try {
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving window slide animation settings: {ex.Message}");
                _isLoading = true;
                WindowSlideAnimationToggle.IsOn = !WindowSlideAnimationToggle.IsOn;
                _isLoading = false;
            }
        }

        private async void ContentSlideAnimationToggle_Toggled(object sender, RoutedEventArgs e) {
            if (_isLoading) return;
            try {
                await SaveSettingsAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error saving window slide animation settings: {ex.Message}");
                _isLoading = true;
                ContentSlideAnimationToggle.IsOn = !ContentSlideAnimationToggle.IsOn;
                _isLoading = false;
            }
        }

        private void ApplySystemTraySettings() {
            try {
                if (_settings.ShowSystemTrayIcon) {
                    // Initialize/show system tray if it's not already shown
                    if (App.Current is App app) {
                        app.ShowSystemTray();
                    }
                }
                else {
                    // Hide system tray
                    if (App.Current is App app) {
                        app.HideSystemTray();
                    }
                }
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error applying system tray settings: {ex.Message}");
            }
        }

        private void ApplyStartupSettings() {
            try {
                if (_settings.RunAtStartup) {
                    SettingsHelper.AddToStartup();
                }
                else {
                    SettingsHelper.RemoveFromStartup();
                }
            }
            catch (Exception ex) {
                Debug.WriteLine($"Error applying startup settings: {ex.Message}");
            }
        }
    }
}