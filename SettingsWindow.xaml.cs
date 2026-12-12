using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Button = System.Windows.Controls.Button;

namespace Hitstream;

public partial class SettingsWindow : Window
{
    private SolidColorBrush _activeChipBg = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0E, 0xA5, 0xE9)));
    private SolidColorBrush _activeChipBorder = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x7D, 0xD3, 0xFC)));
    private static readonly SolidColorBrush IdleChipBg = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1E, 0x24, 0x30)));
    private static readonly SolidColorBrush IdleChipBorder = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x45, 0x94, 0xA3, 0xB8)));
    private static readonly SolidColorBrush RebindChipBg = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xB4, 0x53, 0x09)));
    private static readonly SolidColorBrush RebindChipBorder = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFB, 0xBF, 0x24)));

    private readonly MainWindow _ownerWindow;
    private readonly OverlaySettings _settings;
    private readonly List<Button> _countButtons = new();
    private readonly List<Button> _keybindButtons = new();
    private readonly List<(string Key, Button Btn)> _cardThemeButtons = new();
    private readonly List<(int Fps, Button Btn)> _waterfallFpsButtons = new();
    private int? _rebindingIndex;
    private bool _initializing = true;
    private bool _updatingColorControls;

    public SettingsWindow(MainWindow ownerWindow, OverlaySettings settings)
    {
        InitializeComponent();
        _ownerWindow = ownerWindow;
        _settings = settings;

        BuildKeyCountButtons();
        BuildKeybindButtons();
        BuildAccentPresets();
        BuildCardThemeButtons();
        BuildWaterfallFpsButtons();
        SyncControlsFromSettings();

        _initializing = false;
    }

    public void SyncControlsFromSettings()
    {
        bool prevInit = _initializing;
        _initializing = true;

        ScaleSlider.Value = _settings.UiScale;
        ScaleValueText.Text = $"{_settings.UiScale:0.00}x";
        ShowMaxCheck.IsChecked = _settings.ShowMaxKps;
        ShowTotalCheck.IsChecked = _settings.ShowTotalHits;
        ShowSessionMaxCheck.IsChecked = _settings.ShowSessionMax;
        ShowSessionTotalCheck.IsChecked = _settings.ShowSessionTotal;
        LargeTotalCheck.IsChecked = _settings.LargeTotal;
        LockCheck.IsChecked = _settings.IsLocked;
        DebugFpsCheck.IsChecked = _settings.ShowDebugFps;
        EditLayoutBtn.Content = _ownerWindow.IsEditLayout ? "Done Editing Grid" : "Edit Grid Layout";
        EditLayoutBtn.BorderBrush = _ownerWindow.IsEditLayout ? _activeChipBorder : IdleChipBorder;

        SyncAccentColorControls(_settings.AccentColorHex);
        ApplyThemeVisuals();

        WaterfallCheck.IsChecked = _settings.ShowWaterfall;
        SyncWaterfallAccentCheck.IsChecked = _settings.SyncWaterfallWithAccent;
        WaterfallHeightSlider.Value = _settings.WaterfallHeight;
        WaterfallHeightText.Text = $"{_settings.WaterfallHeight:0}px";
        WaterfallSpeedSlider.Value = _settings.WaterfallSpeed;
        WaterfallSpeedText.Text = $"{_settings.WaterfallSpeed:0} px/s";
        WaterfallWidthSlider.Value = _settings.WaterfallBarWidth;
        WaterfallWidthText.Text = $"{_settings.WaterfallBarWidth:0}px";

        DiscordRpcCheck.IsChecked = _settings.DiscordRpcEnabled;
        DiscordClientIdBox.Text = _settings.DiscordClientId;
        DiscordImageKeyBox.Text = _settings.DiscordImageKey;
        UpdateDiscordStatus(_ownerWindow.GetDiscordRpcStatus());

        UpdateKeyCountHighlight();
        BuildKeybindButtons();

        _initializing = prevInit;
    }

    public void ApplyThemeVisuals()
    {
        System.Windows.Media.Color accent;
        try
        {
            accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.AccentColorHex);
        }
        catch
        {
            accent = System.Windows.Media.Color.FromRgb(0x38, 0xBD, 0xF8);
        }

        byte lightR = (byte)Math.Min(255, accent.R + 55);
        byte lightG = (byte)Math.Min(255, accent.G + 55);
        byte lightB = (byte)Math.Min(255, accent.B + 55);
        var lightColor = System.Windows.Media.Color.FromRgb(lightR, lightG, lightB);

        var accentBrush = Freeze(new SolidColorBrush(accent));
        var accentLightBrush = Freeze(new SolidColorBrush(lightColor));

        Resources["AccentBrush"] = accentBrush;
        Resources["AccentLightBrush"] = accentLightBrush;
        _activeChipBg = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xE0, accent.R, accent.G, accent.B)));
        _activeChipBorder = accentLightBrush;

        var (cardBg, cardBorder) = MainWindow.GetCardBrushes(_settings.CardTheme, accent);
        // Keep Settings window slightly more opaque than Glass so text stays crisp
        if (_settings.CardTheme == "Glass")
        {
            cardBg = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD8, 0x11, 0x14, 0x1B)));
        }
        SettingsRootBorder.Background = cardBg;
        SettingsRootBorder.BorderBrush = cardBorder;

        EditLayoutBtn.BorderBrush = _ownerWindow.IsEditLayout ? _activeChipBorder : IdleChipBorder;
        UpdateKeyCountHighlight();
        UpdateCardThemeHighlight();
        UpdateWaterfallFpsHighlight();
    }

    public void UpdateDiscordStatus(string status)
    {
        DiscordStatusText.Text = status;
        DiscordStatusText.Foreground = status == "Connected"
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x4A, 0xDE, 0x80))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x94, 0xA3, 0xB8));
    }

    private void BuildKeyCountButtons()
    {
        KeyCountGrid.Children.Clear();
        _countButtons.Clear();

        for (int k = 1; k <= 10; k++)
        {
            int count = k;
            var btn = new Button
            {
                Content = count.ToString(),
                Height = 26,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Foreground = System.Windows.Media.Brushes.White,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = CreateRoundedButtonTemplate(5)
            };

            btn.Click += (_, _) =>
            {
                _rebindingIndex = null;
                _ownerWindow.SetKeyCount(count);
                UpdateKeyCountHighlight();
                BuildKeybindButtons();
            };

            KeyCountGrid.Children.Add(btn);
            _countButtons.Add(btn);
        }

        UpdateKeyCountHighlight();
    }

    private void UpdateKeyCountHighlight()
    {
        for (int i = 0; i < _countButtons.Count; i++)
        {
            bool selected = (i + 1) == _settings.KeyCount;
            _countButtons[i].Background = selected ? _activeChipBg : IdleChipBg;
            _countButtons[i].BorderBrush = selected ? _activeChipBorder : IdleChipBorder;
        }
    }

    private void BuildKeybindButtons()
    {
        KeybindsPanel.Children.Clear();
        _keybindButtons.Clear();

        int[] bindings = _settings.GetActiveBindings();
        for (int i = 0; i < bindings.Length; i++)
        {
            int index = i;
            var btn = new Button
            {
                Content = GlobalKeyboardHook.FormatKeyLabel(bindings[i]),
                MinWidth = 36,
                Height = 34,
                Padding = new Thickness(6, 0, 6, 0),
                Margin = new Thickness(3),
                Background = IdleChipBg,
                BorderBrush = IdleChipBorder,
                Foreground = System.Windows.Media.Brushes.White,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = CreateRoundedButtonTemplate(6)
            };

            btn.Click += (_, _) => StartRebind(index);
            KeybindsPanel.Children.Add(btn);
            _keybindButtons.Add(btn);
        }
    }

    private void BuildAccentPresets()
    {
        AccentPresetsPanel.Children.Clear();
        string[] presets = { "#38BDF8", "#34D399", "#A78BFA", "#FB7185", "#FBBF24", "#EF4444", "#F8FAFC" };
        foreach (string hex in presets)
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            var btn = new Button
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(4, 0, 0, 0),
                Background = new SolidColorBrush(color),
                BorderBrush = IdleChipBorder,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = CreateRoundedButtonTemplate(9)
            };

            string chosenHex = hex;
            btn.Click += (_, _) =>
            {
                SyncAccentColorControls(chosenHex);
                _ownerWindow.ApplyThemeOptions(chosenHex, _settings.CardTheme);
            };
            AccentPresetsPanel.Children.Add(btn);
        }
    }

    private void BuildCardThemeButtons()
    {
        CardThemeGrid.Children.Clear();
        _cardThemeButtons.Clear();

        (string Key, string Label)[] themes =
        {
            ("DarkSlate", "Slate"),
            ("PureBlack", "Black"),
            ("Midnight", "Midnight"),
            ("Glass", "Glass")
        };

        foreach (var (key, label) in themes)
        {
            var btn = new Button
            {
                Content = label,
                Height = 25,
                Margin = new Thickness(2, 0, 2, 0),
                Foreground = System.Windows.Media.Brushes.White,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = CreateRoundedButtonTemplate(5)
            };

            string chosen = key;
            btn.Click += (_, _) =>
            {
                _settings.CardTheme = chosen;
                UpdateCardThemeHighlight();
                _ownerWindow.ApplyThemeOptions(_settings.AccentColorHex, chosen);
            };
            CardThemeGrid.Children.Add(btn);
            _cardThemeButtons.Add((key, btn));
        }

        UpdateCardThemeHighlight();
    }

    private void UpdateCardThemeHighlight()
    {
        foreach (var (key, btn) in _cardThemeButtons)
        {
            bool selected = string.Equals(key, _settings.CardTheme, StringComparison.OrdinalIgnoreCase);
            btn.Background = selected ? _activeChipBg : IdleChipBg;
            btn.BorderBrush = selected ? _activeChipBorder : IdleChipBorder;
        }
    }

    private void SyncAccentColorControls(string hex)
    {
        _updatingColorControls = true;
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            AccentPreviewBox.Background = new SolidColorBrush(color);
            AccentHexBox.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            RedSlider.Value = color.R;
            GreenSlider.Value = color.G;
            BlueSlider.Value = color.B;
            RedValText.Text = color.R.ToString();
            GreenValText.Text = color.G.ToString();
            BlueValText.Text = color.B.ToString();
        }
        catch
        {
            // Ignore invalid intermediate hex strings.
        }
        finally
        {
            _updatingColorControls = false;
        }
    }

    private void RgbSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing || _updatingColorControls) return;

        byte r = (byte)RedSlider.Value;
        byte g = (byte)GreenSlider.Value;
        byte b = (byte)BlueSlider.Value;
        string hex = $"#{r:X2}{g:X2}{b:X2}";
        SyncAccentColorControls(hex);
        _ownerWindow.ApplyThemeOptions(hex, _settings.CardTheme);
    }

    private void AccentHexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing || _updatingColorControls) return;

        string text = AccentHexBox.Text.Trim();
        if (text.Length == 7 && text.StartsWith("#", StringComparison.Ordinal))
        {
            try
            {
                var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(text);
                _updatingColorControls = true;
                AccentPreviewBox.Background = new SolidColorBrush(color);
                RedSlider.Value = color.R;
                GreenSlider.Value = color.G;
                BlueSlider.Value = color.B;
                RedValText.Text = color.R.ToString();
                GreenValText.Text = color.G.ToString();
                BlueValText.Text = color.B.ToString();
                _updatingColorControls = false;

                _ownerWindow.ApplyThemeOptions(text, _settings.CardTheme);
            }
            catch
            {
                _updatingColorControls = false;
            }
        }
    }

    private void StartRebind(int index)
    {
        if (index < 0 || index >= _keybindButtons.Count) return;

        if (_rebindingIndex is int prev && prev >= 0 && prev < _keybindButtons.Count)
        {
            int[] bindings = _settings.GetActiveBindings();
            _keybindButtons[prev].Content = GlobalKeyboardHook.FormatKeyLabel(bindings[prev]);
            _keybindButtons[prev].Background = IdleChipBg;
            _keybindButtons[prev].BorderBrush = IdleChipBorder;
        }

        _rebindingIndex = index;
        _keybindButtons[index].Content = "...";
        _keybindButtons[index].Background = RebindChipBg;
        _keybindButtons[index].BorderBrush = RebindChipBorder;

        _ownerWindow.BeginSettingsRebind(vkCode =>
        {
            Dispatcher.Invoke(() =>
            {
                if (_rebindingIndex is not int idx || idx >= _keybindButtons.Count) return;

                if (vkCode != 0x1B)
                {
                    int[] bindings = _settings.GetActiveBindings();
                    bindings[idx] = vkCode;
                    _settings.Save();
                    _ownerWindow.RefreshKeyTiles();
                }

                _rebindingIndex = null;
                BuildKeybindButtons();
            });
        });
    }

    private void ResetKeybinds_Click(object sender, RoutedEventArgs e)
    {
        _rebindingIndex = null;
        _ownerWindow.CancelSettingsRebind();
        var defaults = OverlaySettings.CreateDefaultBindings();
        _settings.BindingsByCount[_settings.KeyCount] = defaults[_settings.KeyCount];
        _settings.Save();
        _ownerWindow.RefreshKeyTiles();
        BuildKeybindButtons();
    }

    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        double scale = Math.Round(e.NewValue, 2);
        ScaleValueText.Text = $"{scale:0.00}x";
        _ownerWindow.SetUiScale(scale);
    }

    private void ResetScale_Click(object sender, RoutedEventArgs e)
    {
        ScaleSlider.Value = 1.0;
    }

    private void OptionCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _ownerWindow.ApplyDisplayOptions(
            ShowMaxCheck.IsChecked == true,
            ShowTotalCheck.IsChecked == true,
            ShowSessionMaxCheck.IsChecked == true,
            ShowSessionTotalCheck.IsChecked == true,
            LargeTotalCheck.IsChecked == true,
            LockCheck.IsChecked == true,
            DebugFpsCheck.IsChecked == true);
    }

    private void WaterfallOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        PushWaterfallSettings();
    }

    private void WaterfallSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing) return;
        WaterfallHeightText.Text = $"{WaterfallHeightSlider.Value:0}px";
        WaterfallSpeedText.Text = $"{WaterfallSpeedSlider.Value:0} px/s";
        WaterfallWidthText.Text = $"{WaterfallWidthSlider.Value:0}px";
        PushWaterfallSettings();
    }

    private void BuildWaterfallFpsButtons()
    {
        WaterfallFpsGrid.Children.Clear();
        _waterfallFpsButtons.Clear();

        (int Fps, string Label)[] options =
        {
            (0, "Unl"),
            (240, "240"),
            (120, "120"),
            (60, "60"),
            (30, "30"),
            (15, "15")
        };

        foreach (var (fps, label) in options)
        {
            var btn = new Button
            {
                Content = label,
                Height = 24,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Foreground = System.Windows.Media.Brushes.White,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = CreateRoundedButtonTemplate(5)
            };

            int chosenFps = fps;
            btn.Click += (_, _) =>
            {
                _settings.WaterfallFps = chosenFps;
                UpdateWaterfallFpsHighlight();
                PushWaterfallSettings();
            };

            WaterfallFpsGrid.Children.Add(btn);
            _waterfallFpsButtons.Add((fps, btn));
        }

        UpdateWaterfallFpsHighlight();
    }

    private void UpdateWaterfallFpsHighlight()
    {
        foreach (var (fps, btn) in _waterfallFpsButtons)
        {
            bool selected = fps == _settings.WaterfallFps;
            btn.Background = selected ? _activeChipBg : IdleChipBg;
            btn.BorderBrush = selected ? _activeChipBorder : IdleChipBorder;
        }
    }

    private void PushWaterfallSettings()
    {
        _ownerWindow.ApplyWaterfallOptions(
            WaterfallCheck.IsChecked == true,
            WaterfallHeightSlider.Value,
            WaterfallSpeedSlider.Value,
            WaterfallWidthSlider.Value,
            SyncWaterfallAccentCheck.IsChecked == true,
            _settings.WaterfallColorHex,
            _settings.WaterfallFps);
    }

    private void DiscordOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _ownerWindow.ApplyDiscordRpc(
            DiscordRpcCheck.IsChecked == true,
            DiscordClientIdBox.Text,
            DiscordImageKeyBox.Text);
    }

    private void EditLayout_Click(object sender, RoutedEventArgs e)
    {
        _ownerWindow.SetEditLayout(!_ownerWindow.IsEditLayout);
    }

    private void ResetLayout_Click(object sender, RoutedEventArgs e)
    {
        _ownerWindow.ResetLayout();
    }

    private void ResetSession_Click(object sender, RoutedEventArgs e)
    {
        _ownerWindow.ResetSessionStats();
    }

    private void ResetAllTime_Click(object sender, RoutedEventArgs e)
    {
        _ownerWindow.ResetAllTimeStats();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current.Shutdown();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _ownerWindow.CancelSettingsRebind();
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _ownerWindow.CancelSettingsRebind();
        base.OnClosed(e);
    }

    private static ControlTemplate CreateRoundedButtonTemplate(double radius)
    {
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        });
        borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));

        var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        contentFactory.SetValue(HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        contentFactory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(contentFactory);

        return new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}
