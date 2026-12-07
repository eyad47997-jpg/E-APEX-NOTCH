using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using QRCoder;
using Button = System.Windows.Controls.Button;

namespace E.DynamicIsland;

public partial class SettingsWindow : Window
{
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); }
    private readonly IslandState _state;
    private readonly ThemeCatalog _themes;
    private readonly ControlServer _server;
    private readonly WakeWordService _voice;
    private readonly Action _showIsland;
    private readonly Func<Task> _ensureServerReady;
    private readonly Func<string, Task> _quickAction;
    private bool _sizePickerReady;
    public SettingsWindow(IslandState state, ThemeCatalog themes, ControlServer server, WakeWordService voice, Action showIsland, Func<Task> ensureServerReady, Func<string, Task> quickAction)
    {
        InitializeComponent();
        _state = state; _themes = themes; _server = server; _voice = voice; _showIsland = showIsland;
        _ensureServerReady = ensureServerReady; _quickAction = quickAction; DataContext = state;
        if (server.PhoneUrl is { } url) PhoneAddressText.Text = url;
        BackgroundPicker.ItemsSource = ThemeCatalog.BackgroundStyles;
        BackgroundPicker.SelectedItem = state.BackgroundStyle;
        VoiceLanguagePicker.ItemsSource = new[] { "English", "Arabic" };
        VoiceLanguagePicker.SelectedItem = state.VoiceLanguage;
        UiLanguagePicker.ItemsSource = new[] { "English", "Arabic" };
        UiLanguagePicker.SelectedItem = state.UiLanguage;
        foreach (ListBoxItem item in RobotStylePicker.Items)
            if (item.Tag as string == state.RobotStyle) { RobotStylePicker.SelectedItem = item; break; }
        CallAppPicker.ItemsSource = new[] { "Teams", "Zoom" };
        CallAppPicker.SelectedItem = state.CallApp;
        foreach (ListBoxItem item in NotchModePicker.Items)
            if (item.Tag as string == state.NotchMode) { NotchModePicker.SelectedItem = item; break; }
        foreach (ComboBoxItem item in NotchSizePicker.Items)
            if (item.Tag as string == state.NotchSize) { NotchSizePicker.SelectedItem = item; break; }
        _sizePickerReady = true;
        ToggleKeyPicker.ItemsSource = HotkeyService.AvailableKeys;
        ScreenshotKeyPicker.ItemsSource = HotkeyService.AvailableKeys;
        RecordKeyPicker.ItemsSource = HotkeyService.AvailableKeys;
        ToggleKeyPicker.SelectedItem = state.ShortcutToggle;
        ScreenshotKeyPicker.SelectedItem = state.ShortcutScreenshot;
        RecordKeyPicker.SelectedItem = state.ShortcutRecord;
        RefreshThemes();
        state.PropertyChanged += State_PropertyChanged;
        Closed += (_, _) => state.PropertyChanged -= State_PropertyChanged;
        UiLocalization.Apply(this);
        if (!UiLocalization.IsArabic)
        {
            var descriptor = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
            descriptor.AddValueChanged(StatusText, (_, _) =>
            {
                var translated = UiLocalization.Translate(StatusText.Text);
                if (translated != StatusText.Text) StatusText.Text = translated;
            });
        }
    }
    private void State_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IslandState.BackgroundStyle)) BackgroundPicker.SelectedItem = _state.BackgroundStyle;
        if (e.PropertyName == nameof(IslandState.RobotStyle))
            foreach (ListBoxItem item in RobotStylePicker.Items)
                if (item.Tag as string == _state.RobotStyle) { RobotStylePicker.SelectedItem = item; break; }
        if (e.PropertyName == nameof(IslandState.PhoneControlEnabled) && !_state.PhoneControlEnabled)
        {
            PhoneAddressText.Text = "التحكم من الهاتف متوقف";
            PhoneCodeText.Text = "— — — — — —";
            PhoneQrImage.Visibility = Visibility.Collapsed;
        }
    }
    private void NotchSizePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_sizePickerReady && DataContext is IslandState state && NotchSizePicker.SelectedItem is ComboBoxItem { Tag: string size })
            state.ApplyNotchSize(size);
    }
    private void ShowIsland_Click(object sender, RoutedEventArgs e)
    {
        _showIsland();
        StatusText.Text = "الجزيرة ظاهرة أعلى الشاشة.";
    }
    private void AlwaysVisible_Click(object sender, RoutedEventArgs e)
    {
        _state.AlwaysVisible = true;
        _showIsland();
        StatusText.Text = "الجزيرة ظاهرة دائمًا. يمكن إيقاف هذا الخيار من الإعدادات.";
    }
    private async void PairNow_Click(object sender, RoutedEventArgs e)
    {
        if (!_state.PhoneControlEnabled) _state.PhoneControlEnabled = true;
        if (!_server.IsRunning || _server.PhoneUrl is null) await _ensureServerReady();
        if (!_server.IsRunning || _server.PhoneUrl is not { } url)
        {
            PhoneHelpText.Text = "لم يظهر عنوان للشبكة الخاصة. تأكد من اتصال اللابتوب بشبكة Wi-Fi أو Ethernet، ثم حاول مرة أخرى.";
            StatusText.Text = _state.Status;
            return;
        }
        PhoneAddressText.Text = url;
        PhoneCodeText.Text = _server.CreatePairingCode();
        try
        {
            using var generator = new QRCodeGenerator();
            using var qrData = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
            var bytes = new PngByteQRCode(qrData).GetGraphic(8);
            using var stream = new System.IO.MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            PhoneQrImage.Source = image;
            PhoneQrImage.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { PhoneQrImage.Visibility = Visibility.Collapsed; PhoneHelpText.Text = "QR unavailable: " + ex.Message; return; }
        PhoneHelpText.Text = "افتح العنوان من هاتفك على الشبكة نفسها، واكتب الرمز خلال دقيقتين.";
        StatusText.Text = "تم إنشاء رمز ربط جديد.";
    }
    private void CopyAddress_Click(object sender, RoutedEventArgs e)
    {
        if (_server.PhoneUrl is not { } url) { StatusText.Text = "أنشئ عنوان الربط أولًا."; return; }
        System.Windows.Clipboard.SetText(url);
        StatusText.Text = "تم نسخ عنوان الهاتف.";
    }
    private async void QuickAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string action }) return;
        await _quickAction(action);
        StatusText.Text = _state.Status;
    }
    private void RefreshThemes() => ThemesList.ItemsSource = _themes.List();
    private void ThemesList_SelectionChanged(object sender, SelectionChangedEventArgs e) { }
    private void ApplyTheme_Click(object sender, RoutedEventArgs e)
    {
        if (ThemesList.SelectedItem is not ThemeProfile theme) { StatusText.Text = "اختر تصميمًا أولًا."; return; }
        _state.Preset = theme.Name; _state.Background = theme.Background; _state.Accent = theme.Accent;
        _state.TextColor = theme.TextColor; _state.BackgroundStyle = theme.BackgroundStyle;
        _state.IslandWidth = theme.Width; _state.IslandOpacity = theme.Opacity; _state.CollapsedWidth = theme.CollapsedWidth;
        StatusText.Text = "تم تطبيق «" + theme.Name + "».";
    }
    private void DeleteTheme_Click(object sender, RoutedEventArgs e)
    {
        if (ThemesList.SelectedItem is not ThemeProfile theme) { StatusText.Text = "اختر تصميمًا أولًا."; return; }
        if (theme.BuiltIn) { StatusText.Text = "التصميم الجاهز لا يمكن حذفه."; return; }
        try
        {
            if (_themes.Delete(theme.Id))
            {
                if (_state.Preset == theme.Name) _state.Preset = "Custom Designer";
                RefreshThemes(); StatusText.Text = "تم حذف التصميم.";
            }
        }
        catch (Exception ex) { StatusText.Text = "تعذر الحذف: " + ex.Message; }
    }
    private void SaveTheme_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var name = ThemeName.Text.Trim();
            var dto = new ThemeDto(_state.Preset, _state.Background, _state.Accent, _state.TextColor, _state.IslandWidth, _state.IslandOpacity, _state.StartWithWindows, _state.BackgroundStyle, _state.AlwaysVisible, _state.RunInBackground, _state.CollapsedWidth);
            _themes.Save(name, dto);
            _state.Preset = name; ThemeName.Clear(); RefreshThemes();
            StatusText.Text = "تم حفظ التصميم «" + name + "».";
        }
        catch (Exception ex) { StatusText.Text = "تعذر الحفظ: " + ex.Message; }
    }
    private void BackgroundPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BackgroundPicker.SelectedItem is string style && DataContext is IslandState state && style != state.BackgroundStyle)
        { state.BackgroundStyle = style; state.Preset = "Custom Designer"; }
    }
    private void ShortcutPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not IslandState state) return;
        if (ToggleKeyPicker.SelectedItem is string toggle) state.ShortcutToggle = toggle;
        if (ScreenshotKeyPicker.SelectedItem is string shot) state.ShortcutScreenshot = shot;
        if (RecordKeyPicker.SelectedItem is string record) state.ShortcutRecord = record;
    }
    private void VoiceLanguagePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is IslandState state && VoiceLanguagePicker.SelectedItem is string language)
            state.VoiceLanguage = language;
    }
    private void UiLanguagePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is IslandState state && UiLanguagePicker.SelectedItem is string language)
            state.UiLanguage = language;
    }
    private void TestVoice_Click(object sender, RoutedEventArgs e)
    {
        var line = _state.VoiceLanguage == "Arabic" ? "أهلاً، أنا أبيكس. جاهز أساعدك." : "Hello, I'm Apex. Ready to help.";
        StatusText.Text = _voice.SpeakText(line, _state.VoiceLanguage)
            ? "جاري تشغيل الصوت."
            : "الصوت المناسب للغة المختارة غير متوفر في ويندوز.";
    }
    private void RobotStylePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is IslandState state && RobotStylePicker.SelectedItem is ListBoxItem { Tag: string style })
            state.RobotStyle = style;
    }
    private void CallAppPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is IslandState state && CallAppPicker.SelectedItem is string app) state.CallApp = app;
    }
    private void NotchModePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is IslandState state && NotchModePicker.SelectedItem is ListBoxItem { Tag: string mode })
            state.NotchMode = mode;
    }
    private void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string property) return;
        var current = property switch { "Background" => _state.Background, "Accent" => _state.Accent, _ => _state.TextColor };
        using var picker = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.ColorTranslator.FromHtml("#" + current[^6..])
        };
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        var rgb = $"{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
        if (property == "Background") _state.Background = "#EB" + rgb;
        else if (property == "Accent") _state.Accent = "#FF" + rgb;
        else _state.TextColor = "#FF" + rgb;
        _state.Preset = "Custom Designer";
    }
}
