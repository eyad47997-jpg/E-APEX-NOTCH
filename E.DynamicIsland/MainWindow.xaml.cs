using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace E.DynamicIsland;

public partial class MainWindow : Window
{
    private readonly IslandState _state = IslandState.Load();
    private readonly ThemeCatalog _themes = new();
    private readonly PrayerTimesService _prayer = new();
    private readonly ScreenCaptureService _capture = new();
    private readonly WakeWordService _wake = new();
    private readonly MediaSessionService _media = new();
    private readonly Assistant _assistant;
    private readonly TimerService _timer;
    private readonly ControlServer _server;
    private readonly SemaphoreSlim _serverGate = new(1, 1);
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _metrics = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly DispatcherTimer _peek = new();
    private readonly DispatcherTimer _deviceTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly DispatcherTimer _robotTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly DispatcherTimer _mediaTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _startupPreview = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly DispatcherTimer _hoverMonitor = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly DispatcherTimer _messageTimer = new() { Interval = TimeSpan.FromSeconds(7) };
    private readonly DispatcherTimer _prayerTimer = new() { Interval = TimeSpan.FromMinutes(30) };
    private TrayService? _tray;
    private HotkeyService? _hotkeys;
    private SettingsWindow? _studio;
    private ApexHubWindow? _hub;
    private bool _closingReady;
    private bool _deviceScanRunning;
    private bool _mediaScanRunning;
    private bool _volumeSyncing;
    private bool _robotShowing;
    private bool _rememberExpanded;
    private bool _rememberProductivity;
    private bool _rememberSettings;
    private readonly Stopwatch _frameClock = new();
    private int _frames;
    private bool _renderSubscribed;
    [StructLayout(LayoutKind.Sequential)] private struct CursorPoint { public int X; public int Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out CursorPoint point);

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _state;
        _prayer.Changed += () => Dispatcher.BeginInvoke((Action)UpdatePrayerUi);
        UpdateHotZone();
        UpdateRobotStyle();
        UpdateNotchStyle();
        _assistant = new Assistant(_state);
        _timer = new TimerService(_state);
        _timer.Completed += () =>
        {
            _state.Status = _state.VoiceLanguage == "Arabic" ? "المؤقت خلص!" : "Timer finished!";
            ShowMessage("E APEX NOTCH", _state.Status);
            _state.Expanded = true;
            ExpandedPanel.Visibility = Visibility.Visible;
            _tray?.Notify("E APEX NOTCH", _state.Status);
            if (_state.SpeakAnswers) _wake.SpeakText(_state.Status, _state.VoiceLanguage);
        };
        _server = new ControlServer(_state, _assistant, Dispatcher, _themes, _timer, OpenHub, ShowMessage);
        foreach (ComboBoxItem item in PresetPicker.Items)
            if (item.Content.ToString() == _state.Preset) { PresetPicker.SelectedItem = item; break; }
        foreach (ComboBoxItem item in BackgroundPicker.Items)
            if (item.Content.ToString() == _state.BackgroundStyle) { BackgroundPicker.SelectedItem = item; break; }
        foreach (ComboBoxItem item in IslandLanguagePicker.Items)
            if (item.Tag?.ToString() == _state.UiLanguage) { IslandLanguagePicker.SelectedItem = item; break; }
        _state.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(IslandState.BackgroundStyle))
                foreach (ComboBoxItem item in BackgroundPicker.Items)
                    if (item.Content.ToString() == _state.BackgroundStyle) { BackgroundPicker.SelectedItem = item; break; }
            if (args.PropertyName == nameof(IslandState.Preset))
                foreach (ComboBoxItem item in PresetPicker.Items)
                    if (item.Content.ToString() == _state.Preset) { PresetPicker.SelectedItem = item; break; }
        };
        _state.Changed += OnIslandStateChanged;
        _clock.Tick += (_, _) => { UpdateClock(); _state.DateLabel = DateTime.Now.ToString("ddd dd MMM"); _timer.Tick(); if (DateTime.Now.Second < 2) UpdatePrayerUi(); };
        _prayerTimer.Tick += async (_, _) =>
        {
            if (_prayer.AutoLocation && IsActive) await RefreshPrayerLocationAsync();
            else await _prayer.RefreshAsync();
        };
        _startupPreview.Tick += (_, _) => { _startupPreview.Stop(); if (!_state.AlwaysVisible && !_state.Expanded && !CursorOverOpenSurface()) HideIsland(); };
        _metrics.Tick += (_, _) => { var usage = WindowsControl.GetUsage(); _state.Cpu = usage.Cpu; _state.Ram = usage.Ram; _state.BatteryLabel = WindowsControl.BatteryLabel(); UpdateHeaderContent(); };
        _hide.Tick += (_, _) => { _hide.Stop(); if (!CursorOverOpenSurface()) HideIsland(); };
        _hoverMonitor.Tick += (_, _) => MonitorPointer();
        _messageTimer.Tick += (_, _) => { _messageTimer.Stop(); MessageBanner.Visibility = Visibility.Collapsed; if (!CursorOverOpenSurface() && !_state.AlwaysVisible) _hide.Start(); };
        _peek.Tick += (_, _) => { _peek.Stop(); ShowIsland(); };
        _deviceTimer.Tick += async (_, _) =>
        {
            if (_deviceScanRunning) return;
            _deviceScanRunning = true;
            try
            {
                var activity = await Task.Run(() => (Camera: DeviceActivityService.CameraActive(), Mic: DeviceActivityService.MicrophoneActive()));
                _state.CameraActive = activity.Camera; _state.MicrophoneActive = activity.Mic;
            }
            finally { _deviceScanRunning = false; }
        };
        _robotTimer.Tick += (_, _) =>
        {
            _robotTimer.Stop(); RobotShift.BeginAnimation(TranslateTransform.YProperty, null);
            _robotShowing = false; UpdateHeaderContent();
        };
        _mediaTimer.Tick += async (_, _) => await RefreshMediaAsync();
        _capture.RecordingEnded += (path, error) =>
        {
            try { Dispatcher.BeginInvoke((Action)(() => { _state.IsRecording = false; _state.Status = error is null ? "Recording saved: " + path : "Recording failed: " + error.Message; })); }
            catch { }
        };
        _wake.WakeDetected += () => Dispatcher.BeginInvoke((Action)(() =>
        {
            ShowIsland(); _state.Expanded = true; ExpandedPanel.Visibility = Visibility.Visible; ShowRobot();
            _state.Status = _state.VoiceLanguage == "Arabic" ? "أنا معاك، قول لي عايز إيه." : "I'm listening."; _wake.SpeakAcknowledgement();
        }));
        _wake.CommandDetected += command => Dispatcher.BeginInvoke((Action)(() => { _ = HandleVoiceCommandAsync(command); }));
        _clock.Start(); _metrics.Start(); _deviceTimer.Start(); _mediaTimer.Start(); _hoverMonitor.Start(); _prayerTimer.Start();
        ApplyIslandLanguage(); UpdatePrayerUi();
        ConfigureGamingMode();
        var firstUsage = WindowsControl.GetUsage(); _state.Cpu = firstUsage.Cpu; _state.Ram = firstUsage.Ram;
        _state.BatteryLabel = WindowsControl.BatteryLabel();
        SourceInitialized += (_, _) =>
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(PowerMessage);
            if (source is not null) { _hotkeys = new HotkeyService(source.Handle); ConfigureHotkeys(); }
        };
        Loaded += Window_Loaded;
        Closing += Window_Closing;
        Closed += (_, _) => { if (_renderSubscribed) CompositionTarget.Rendering -= CountFrame; _clock.Stop(); _metrics.Stop(); _hide.Stop(); _peek.Stop(); _startupPreview.Stop(); _hoverMonitor.Stop(); _messageTimer.Stop(); _prayerTimer.Stop(); _deviceTimer.Stop(); _robotTimer.Stop(); _mediaTimer.Stop(); _hotkeys?.Dispose(); _capture.Dispose(); _wake.Dispose(); _tray?.Dispose(); };
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - Width) / 2;
        Top = SystemParameters.WorkArea.Top;
        ShowInTaskbar = !_state.RunInBackground;
        UpdateClock();
        ShowIsland();
        _ = RefreshPrayerLocationAsync();
        if (!_state.AlwaysVisible) _startupPreview.Start();
        try { StartupService.SetEnabled(_state.StartWithWindows); StartMenuService.EnsureShortcut(); }
        catch (Exception ex) { _state.Status = "Windows registration: " + ex.Message; }
        try
        {
            _tray = new TrayService(
                () => Dispatcher.BeginInvoke((Action)ShowIsland),
                () => Dispatcher.BeginInvoke((Action)OpenStudio),
                () => Dispatcher.BeginInvoke((Action)(() => _state.AlwaysVisible = !_state.AlwaysVisible)),
                () => Dispatcher.BeginInvoke((Action)Close));
        }
        catch (Exception ex) { _state.Status = "Tray unavailable: " + ex.Message; }
        await RestartServerAsync();
        await RefreshMediaAsync();
    }

    private async Task RefreshMediaAsync()
    {
        if (_state.GamingMode) return;
        if (_mediaScanRunning) return;
        _mediaScanRunning = true;
        try
        {
            var media = await _media.ReadAsync();
            var hadMedia = _state.MediaActive;
            var previousTitle = _state.MediaTitle;
            _state.MediaTitle = media?.Title ?? "";
            _state.MediaArtist = media?.Artist ?? "";
            _state.MediaPlaying = media?.Playing ?? false;
            if (media?.Artwork is { Length: > 0 } bytes)
            {
                try
                {
                    using var stream = new MemoryStream(bytes);
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    MediaArtwork.Source = bitmap;
                    MediaArtwork.Visibility = Visibility.Visible;
                    ArtworkFallback.Visibility = Visibility.Collapsed;
                }
                catch
                {
                    MediaArtwork.Source = null;
                    MediaArtwork.Visibility = Visibility.Collapsed;
                    ArtworkFallback.Visibility = Visibility.Visible;
                }
            }
            else
            {
                MediaArtwork.Source = null;
                MediaArtwork.Visibility = Visibility.Collapsed;
                ArtworkFallback.Visibility = Visibility.Visible;
            }
            MediaTrackTitle.Visibility = _state.MediaActive ? Visibility.Visible : Visibility.Collapsed;
            MediaEmptyText.Visibility = _state.MediaActive ? Visibility.Collapsed : Visibility.Visible;
            if (!MediaVolumeSlider.IsMouseCaptureWithin)
            {
                try
                {
                    _volumeSyncing = true;
                    MediaVolumeSlider.Value = WindowsControl.GetVolumePercent();
                    MediaVolumeLabel.Text = $"{MediaVolumeSlider.Value:F0}%";
                }
                catch { MediaVolumeLabel.Text = "—"; }
                finally { _volumeSyncing = false; }
            }
            UpdateHeaderContent();
            if (_state.MediaPlaying && (!hadMedia || previousTitle != _state.MediaTitle)) ShowIsland();
            else if (hadMedia && !_state.MediaActive && !Island.IsMouseOver) HideIsland();
        }
        catch (Exception ex) { _state.Status = "Media refresh unavailable: " + ex.Message; }
        finally { _mediaScanRunning = false; }
    }

    private async Task RestartServerAsync()
    {
        await _serverGate.WaitAsync();
        try
        {
            await _server.StopAsync();
            await _server.StartAsync();
            if (_state.PhoneControlEnabled)
                _state.Status = _server.PhoneUrl is { } url ? "Phone control ready: " + url : "No private Wi-Fi or Ethernet address found. Phone control is unavailable.";
        }
        catch (Exception ex) { _state.Status = "Phone control unavailable: " + ex.Message; }
        finally { _serverGate.Release(); }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_closingReady) return;
        e.Cancel = true;
        try { await _capture.StopRecordingAsync(); _wake.Disable(); await _serverGate.WaitAsync(); try { await _server.StopAsync(); } finally { _serverGate.Release(); } }
        catch (Exception ex) { _state.Status = "Shutdown warning: " + ex.Message; }
        finally { _closingReady = true; Close(); }
    }

    private void OnIslandStateChanged(string? name)
    {
        if (name is nameof(IslandState.Preset) or nameof(IslandState.Background) or nameof(IslandState.Accent) or nameof(IslandState.TextColor) or nameof(IslandState.BackgroundStyle) or nameof(IslandState.IslandWidth) or nameof(IslandState.CollapsedWidth) or nameof(IslandState.IslandOpacity) or nameof(IslandState.StartWithWindows) or nameof(IslandState.AlwaysVisible) or nameof(IslandState.RunInBackground) or nameof(IslandState.EnableShortcuts) or nameof(IslandState.ShortcutToggle) or nameof(IslandState.ShortcutScreenshot) or nameof(IslandState.ShortcutRecord) or nameof(IslandState.PhoneControlEnabled) or nameof(IslandState.VoiceLanguage) or nameof(IslandState.UiLanguage) or nameof(IslandState.RobotStyle) or nameof(IslandState.CallApp) or nameof(IslandState.NotchMode) or nameof(IslandState.PeekDelayMs) or nameof(IslandState.RememberLastPanel) or nameof(IslandState.SpeakAnswers) or nameof(IslandState.Use12HourClock) or nameof(IslandState.AutoHideCompletely) or nameof(IslandState.GamingMode) or nameof(IslandState.NotchSize) or nameof(IslandState.ShowClock) or nameof(IslandState.ShowBattery) or nameof(IslandState.ShowPrayer) or nameof(IslandState.ShowMedia) or nameof(IslandState.ShowSystemStats))
        {
            try
            {
                _state.Save();
                if (name == nameof(IslandState.StartWithWindows)) StartupService.SetEnabled(_state.StartWithWindows);
                if (name == nameof(IslandState.RunInBackground)) ShowInTaskbar = !_state.RunInBackground;
                if (name is nameof(IslandState.EnableShortcuts) or nameof(IslandState.ShortcutToggle) or nameof(IslandState.ShortcutScreenshot) or nameof(IslandState.ShortcutRecord)) ConfigureHotkeys();
            }
            catch (Exception ex) { _state.Status = "Could not save setting: " + ex.Message; }
        }
        if (name == nameof(IslandState.PhoneControlEnabled)) _ = RestartServerAsync();
        if (name == nameof(IslandState.RobotStyle)) UpdateRobotStyle();
        if (name == nameof(IslandState.Use12HourClock)) UpdateClock();
        if (name == nameof(IslandState.UiLanguage)) { ApplyIslandLanguage(); UpdatePrayerUi(); }
        if (name == nameof(IslandState.ShowPrayer)) UpdatePrayerUi();
        if (name is nameof(IslandState.ShowClock) or nameof(IslandState.ShowBattery) or nameof(IslandState.ShowMedia) or nameof(IslandState.ShowSystemStats)) UpdateHeaderContent();
        if (name is nameof(IslandState.AutoHideCompletely) or nameof(IslandState.CollapsedWidth)) UpdateHotZone();
        if (name == nameof(IslandState.GamingMode)) ConfigureGamingMode();
        if (name == nameof(IslandState.NotchMode)) UpdateNotchStyle();
        if (name == nameof(IslandState.VoiceLanguage) && _state.WakeWordEnabled)
        {
            _wake.Disable();
            try { _wake.Enable(_state.VoiceLanguage); _state.Status = _wake.CanSpeakSelectedLanguage ? "Voice language: " + _state.VoiceLanguage : "Recognition ready; speaking voice not installed for " + _state.VoiceLanguage; }
            catch (Exception ex) { _state.WakeWordEnabled = false; _state.Status = ex.Message; }
        }
        if (name == nameof(IslandState.WakeWordEnabled))
        {
            if (_state.WakeWordEnabled)
            {
                try { _wake.Enable(_state.VoiceLanguage); _state.Status = _wake.CanSpeakSelectedLanguage ? "Microphone active. Say HEY APEX." : "Recognition ready; matching speaking voice is not installed."; }
                catch (Exception ex) { _state.WakeWordEnabled = false; _state.Status = "Voice control unavailable: " + ex.Message; }
            }
            else _wake.Disable();
        }
        if (name is nameof(IslandState.AlwaysVisible) or nameof(IslandState.IsRecording) or nameof(IslandState.WakeWordEnabled))
        {
            if (_state.AlwaysVisible || _state.IsRecording || _state.WakeWordEnabled) ShowIsland();
            else if (!Island.IsMouseOver) HideIsland();
        }
        _server.Publish();
    }

    private void ShowIsland()
    {
        _peek.Stop(); _hide.Stop();
        if (!_renderSubscribed) { _frames = 0; _frameClock.Restart(); CompositionTarget.Rendering += CountFrame; _renderSubscribed = true; }
        var opening = Island.Visibility == Visibility.Collapsed;
        Height = Math.Clamp(SystemParameters.WorkArea.Height - Top, 80, 700);
        Island.Visibility = Visibility.Visible; HotZone.Visibility = Visibility.Collapsed;
        if (opening)
            IslandScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(180))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        if (opening && _state.RememberLastPanel)
        {
            _state.Expanded = _rememberExpanded;
            ExpandedPanel.Visibility = _rememberExpanded && !_rememberProductivity ? Visibility.Visible : Visibility.Collapsed;
            ProductivityPanel.Visibility = _rememberProductivity ? Visibility.Visible : Visibility.Collapsed;
            SettingsPanel.Visibility = _rememberSettings ? Visibility.Visible : Visibility.Collapsed;
        }
    }
    private void CountFrame(object? sender, EventArgs e)
    {
        _frames++;
        if (_frameClock.Elapsed.TotalSeconds < 1) return;
        _state.Fps = Math.Round(_frames / _frameClock.Elapsed.TotalSeconds);
        _frames = 0;
        _frameClock.Restart();
    }
    private void UpdateClock() => _state.Clock = DateTime.Now.ToString(_state.Use12HourClock ? "hh:mm tt" : "HH:mm");
    private void ConfigureGamingMode()
    {
        _metrics.Interval = _state.GamingMode ? TimeSpan.FromSeconds(10) : TimeSpan.FromSeconds(5);
        _deviceTimer.Interval = _state.GamingMode ? TimeSpan.FromSeconds(15) : TimeSpan.FromSeconds(5);
        _hoverMonitor.Interval = _state.GamingMode ? TimeSpan.FromMilliseconds(150) : TimeSpan.FromMilliseconds(80);
        if (_state.GamingMode)
        {
            _mediaTimer.Stop();
            _robotTimer.Stop();
            RobotShift.BeginAnimation(TranslateTransform.YProperty, null);
            _robotShowing = false;
            _state.MediaTitle = "";
            _state.MediaArtist = "";
            _state.MediaPlaying = false;
            MediaTrackTitle.Visibility = Visibility.Collapsed;
            MediaEmptyText.Visibility = Visibility.Visible;
            UpdateHeaderContent();
        }
        else { _mediaTimer.Start(); _ = RefreshMediaAsync(); }
    }
    private void UpdateHotZone()
    {
        HotZone.Width = _state.AutoHideCompletely ? Width : _state.CollapsedWidth;
        HotZone.Height = _state.AutoHideCompletely ? 7 : 20;
        HotZone.Opacity = _state.AutoHideCompletely ? 0 : 1;
        if (Island.Visibility == Visibility.Collapsed) Height = _state.AutoHideCompletely ? 7 : 20;
    }
    private void UpdateNotchStyle()
    {
        Island.Margin = _state.NotchMode == "Attached" ? new Thickness(0) : new Thickness(0, 7, 0, 0);
        Island.CornerRadius = _state.NotchMode == "Attached" ? new CornerRadius(0, 0, 24, 24) : new CornerRadius(26);
    }
    private void UpdateRobotStyle()
    {
        RobotClassic.Visibility = _state.RobotStyle == "Classic" ? Visibility.Visible : Visibility.Collapsed;
        RobotOrb.Visibility = _state.RobotStyle == "Orb" ? Visibility.Visible : Visibility.Collapsed;
        RobotPixel.Visibility = _state.RobotStyle == "Pixel" ? Visibility.Visible : Visibility.Collapsed;
        RobotCat.Visibility = _state.RobotStyle == "Cat" ? Visibility.Visible : Visibility.Collapsed;
    }
    private void UpdateHeaderContent()
    {
        RobotBadge.Visibility = _robotShowing ? Visibility.Visible : Visibility.Collapsed;
        var showMedia = !_robotShowing && _state.ShowMedia && _state.MediaActive;
        MediaTitleText.Visibility = showMedia ? Visibility.Visible : Visibility.Collapsed;
        BrandStack.Visibility = !_robotShowing && !showMedia ? Visibility.Visible : Visibility.Collapsed;
        HeaderClockText.Visibility = _state.ShowClock ? Visibility.Visible : Visibility.Collapsed;
        HotZoneClockText.Visibility = HeaderClockText.Visibility;
        HeaderBatteryText.Visibility = _state.ShowBattery ? Visibility.Visible : Visibility.Collapsed;
        CompactHintText.Visibility = _state.ShowSystemStats ? Visibility.Collapsed : Visibility.Visible;
        HeaderStatsText.Visibility = _state.ShowSystemStats ? Visibility.Visible : Visibility.Collapsed;
        HeaderStatsText.Text = $"CPU {_state.Cpu:F0}%  ·  RAM {_state.Ram:F0}%";
    }
    private void ApplyIslandLanguage()
    {
        IslandLocalization.Apply(this, _state.UiLanguage);
        UpdatePrayerUi();
    }
    private void UpdatePrayerUi()
    {
        if (PrayerNextName is null) return;
        var arabic = _state.UiLanguage == "Arabic";
        var configured = _prayer.IsConfigured;
        var fresh = configured && _prayer.Date == _prayer.CityNow().ToString("dd-MM-yyyy", System.Globalization.CultureInfo.InvariantCulture);
        PrayerCityText.Text = configured ? $"{(_prayer.AutoLocation ? (arabic ? "موقع الجهاز" : "Device location") : _prayer.DisplayLocation)} · {_prayer.TimeZone}" : _prayer.AutoLocation ? (arabic ? "فعّل موقع ويندوز أو اختر مدينة" : "Enable Windows location or choose a city") : (arabic ? "اختر مدينتك من Apex Hub" : "Choose a city in Apex Hub");
        var next = fresh ? _prayer.NextPrayer() : null;
        PrayerNextName.Text = next is { } upcoming ? PrayerName(upcoming.Name, arabic)
            : !configured ? (arabic ? "حدد مدينتك" : "Set your city")
            : !fresh ? (arabic ? "بانتظار التحديث" : "Waiting for update")
            : (arabic ? "انتهت صلوات اليوم" : "Today's prayers complete");
        PrayerNextTime.Text = PrayerTimesService.FormatTime(next?.Time, arabic);
        PrayerCompactText.Text = _state.ShowPrayer && next is { } compact
            ? $"{PrayerName(compact.Name, arabic)}  {PrayerTimesService.FormatTime(compact.Time, arabic)}"
            : (arabic ? "مساحتك الذكية" : "YOUR SPACE");
        CompactHintText.Text = configured ? (arabic ? "اضغط للمواقيت" : "Tap for prayer times") : (arabic ? "اضغط للفتح" : "Tap to open");
        PrayerErrorText.Text = _prayer.Error.Length > 0 ? (arabic ? "تعذر التحديث: " : "Refresh failed: ") + _prayer.Error : "";
        SetPrayerTime(PrayerFajrTime, "Fajr", fresh);
        SetPrayerTime(PrayerSunriseTime, "Sunrise", fresh);
        SetPrayerTime(PrayerDhuhrTime, "Dhuhr", fresh);
        SetPrayerTime(PrayerAsrTime, "Asr", fresh);
        SetPrayerTime(PrayerMaghribTime, "Maghrib", fresh);
        SetPrayerTime(PrayerIshaTime, "Isha", fresh);
        UpdateHeaderContent();
    }
    private async Task RefreshPrayerLocationAsync()
    {
        if (!_prayer.AutoLocation) { await _prayer.RefreshAsync(); return; }
        try { await _prayer.UseCurrentLocationAsync(); }
        catch (Exception ex) { _prayer.ReportError(ex.Message); }
    }
    private void SetPrayerTime(TextBlock label, string name, bool fresh) =>
        label.Text = fresh && _prayer.Times.TryGetValue(name, out var time) ? PrayerTimesService.FormatTime(time, _state.UiLanguage == "Arabic") : "—";
    private static string PrayerName(string name, bool arabic) => !arabic ? name : name switch
    {
        "Fajr" => "الفجر", "Sunrise" => "الشروق", "Dhuhr" => "الظهر", "Asr" => "العصر", "Maghrib" => "المغرب", "Isha" => "العشاء", _ => name
    };
    private async void PrayerRefresh_Click(object sender, RoutedEventArgs e)
    {
        if (!_prayer.IsConfigured) { OpenPrayerSettings_Click(sender, e); return; }
        PrayerErrorText.Text = _state.UiLanguage == "Arabic" ? "جاري تحديث المواقيت..." : "Updating prayer times...";
        await _prayer.RefreshAsync(true);
        UpdatePrayerUi();
    }
    private void OpenPrayerSettings_Click(object sender, RoutedEventArgs e)
    {
        OpenHub();
        if (_hub is not null) _hub.HubTabs.SelectedIndex = 4;
    }
    private void IslandLanguagePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IslandLanguagePicker.SelectedItem is ComboBoxItem item && DataContext is IslandState state)
            state.UiLanguage = item.Tag?.ToString() ?? "English";
    }
    private void ShowRobot()
    {
        if (_state.GamingMode) return;
        _robotShowing = true; UpdateHeaderContent();
        RobotShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-3, 3, TimeSpan.FromMilliseconds(420)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        _robotTimer.Stop(); _robotTimer.Start();
    }
    private void ConfigureHotkeys()
    {
        var problem = _hotkeys?.Configure(_state.EnableShortcuts, _state.ShortcutToggle, _state.ShortcutScreenshot, _state.ShortcutRecord);
        if (!string.IsNullOrEmpty(problem)) _state.Status = problem;
    }
    private void HideIsland(bool force = false)
    {
        if (!force && (_state.AlwaysVisible || _messageTimer.IsEnabled || (!_state.AutoHideCompletely && (_state.IsRecording || _state.WakeWordEnabled || _state.MediaPlaying)))) return;
        _rememberExpanded = _state.Expanded; _rememberProductivity = ProductivityPanel.Visibility == Visibility.Visible; _rememberSettings = SettingsPanel.Visibility == Visibility.Visible;
        SettingsPanel.Visibility = Visibility.Collapsed; ProductivityPanel.Visibility = Visibility.Collapsed; _state.Expanded = false; ExpandedPanel.Visibility = Visibility.Collapsed;
        Island.Visibility = Visibility.Collapsed; HotZone.Visibility = Visibility.Visible;
        if (_renderSubscribed) { CompositionTarget.Rendering -= CountFrame; _renderSubscribed = false; _frameClock.Stop(); _state.Fps = 0; }
        UpdateHotZone();
    }
    private void StartPeek()
    {
        if (Island.Visibility == Visibility.Visible) return;
        _peek.Stop();
        if (_state.PeekDelayMs == 0) ShowIsland();
        else { _peek.Interval = TimeSpan.FromMilliseconds(_state.PeekDelayMs); _peek.Start(); }
    }
    private System.Windows.Point? CursorLocal()
    {
        if (!GetCursorPos(out var cursor)) return null;
        try { return PointFromScreen(new System.Windows.Point(cursor.X, cursor.Y)); }
        catch { return null; }
    }
    private bool CursorAtTopTrigger(System.Windows.Point point) => point.X >= -80 && point.X <= Width + 80 && point.Y >= -3 && point.Y <= 18;
    private bool CursorOverOpenSurface()
    {
        var point = CursorLocal();
        if (point is null) return false;
        return CursorOver(Island, point.Value) || CursorOver(SettingsPanel, point.Value) || CursorOver(ProductivityPanel, point.Value);
    }
    private bool CursorOver(FrameworkElement element, System.Windows.Point point)
    {
        if (element.Visibility != Visibility.Visible || element.ActualWidth <= 0 || element.ActualHeight <= 0) return false;
        try
        {
            var origin = element.TranslatePoint(new System.Windows.Point(0, 0), this);
            var bounds = new System.Windows.Rect(origin.X, origin.Y, element.ActualWidth, element.ActualHeight);
            bounds.Inflate(8, 10);
            return bounds.Contains(point);
        }
        catch { return false; }
    }
    private void MonitorPointer()
    {
        if (!IsLoaded) return;
        var point = CursorLocal();
        if (point is null) return;
        if (Island.Visibility != Visibility.Visible)
        {
            if (CursorAtTopTrigger(point.Value)) { if (!_peek.IsEnabled) StartPeek(); }
            else _peek.Stop();
            return;
        }
        if (_state.AlwaysVisible || _startupPreview.IsEnabled || _messageTimer.IsEnabled || CursorAtTopTrigger(point.Value) || CursorOverOpenSurface()) _hide.Stop();
        else if (!_hide.IsEnabled) _hide.Start();
    }
    private void Window_MouseEnter(object sender, MouseEventArgs e) => StartPeek();
    private void Window_MouseLeave(object sender, MouseEventArgs e) => _peek.Stop();
    private void HotZone_MouseEnter(object sender, MouseEventArgs e) => StartPeek();
    private void HotZone_Click(object sender, MouseButtonEventArgs e) { ShowIsland(); _state.Expanded = true; ExpandedPanel.Visibility = Visibility.Visible; }
    private void Island_MouseEnter(object sender, MouseEventArgs e) => _hide.Stop();
    private void Island_MouseLeave(object sender, MouseEventArgs e) { _hide.Stop(); _hide.Start(); }
    private void SettingsPanel_MouseEnter(object sender, MouseEventArgs e) => _hide.Stop();
    private void SettingsPanel_MouseLeave(object sender, MouseEventArgs e) { _hide.Stop(); _hide.Start(); }
    private void ProductivityPanel_MouseEnter(object sender, MouseEventArgs e) => _hide.Stop();
    private void ProductivityPanel_MouseLeave(object sender, MouseEventArgs e) { _hide.Stop(); _hide.Start(); }
    private void Window_Deactivated(object sender, EventArgs e) { _hide.Stop(); _hide.Start(); }
    private void Island_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { DragMove(); return; }
        if (ProductivityPanel.Visibility == Visibility.Visible) { ProductivityPanel.Visibility = Visibility.Collapsed; _state.Expanded = true; ExpandedPanel.Visibility = Visibility.Visible; return; }
        _state.Expanded = !_state.Expanded;
        ExpandedPanel.Visibility = _state.Expanded ? Visibility.Visible : Visibility.Collapsed;
    }
    private IntPtr PowerMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == 0x0312)
        {
            handled = true;
            switch (wParam.ToInt32())
            {
                case 1: ShowIsland(); _state.Expanded = !_state.Expanded; ExpandedPanel.Visibility = _state.Expanded ? Visibility.Visible : Visibility.Collapsed; break;
                case 2: _ = CaptureScreenshotAsync(); break;
                case 3: _ = ToggleRecordingAsync(); break;
            }
            return IntPtr.Zero;
        }
        if (message != 0x0218) return IntPtr.Zero;
        if (wParam.ToInt64() == 0x0004) { _ = _capture.StopRecordingAsync(); HideIsland(true); }
        if ((wParam.ToInt64() is 0x0007 or 0x0012) && (_state.AlwaysVisible || _state.WakeWordEnabled)) ShowIsland();
        return IntPtr.Zero;
    }
    private void Send_Click(object sender, RoutedEventArgs e) => Send();
    private void CommandInput_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Send(); }
    private void Send()
    {
        var question = CommandInput.Text.Trim();
        if (question.Length == 0) return;
        CommandInput.Clear();
        var reply = _assistant.Handle(question);
        _state.Status = reply;
        ShowRobot();
        if (_state.SpeakAnswers && !_wake.SpeakText(reply, _state.VoiceLanguage))
            _state.Status += _state.VoiceLanguage == "Arabic"
                ? "\nللنطق العربي، ثبّت صوتًا عربيًا من إعدادات لغة ويندوز."
                : "\nInstall an English voice in Windows for spoken answers.";
    }
    private void Settings_Click(object sender, RoutedEventArgs e) { ProductivityPanel.Visibility = Visibility.Collapsed; SettingsPanel.Visibility = Visibility.Visible; }
    private void FullStudio_Click(object sender, RoutedEventArgs e) { SettingsPanel.Visibility = Visibility.Collapsed; OpenStudio(); }
    private void OpenStudio()
    {
        if (_studio is { IsVisible: true }) { _studio.Activate(); return; }
        _studio = new SettingsWindow(_state, _themes, _server, _wake, ShowIslandFromStudio, RestartServerAsync, ExecuteStudioActionAsync) { Owner = this };
        _studio.Closed += (_, _) => _studio = null;
        _studio.Show();
    }
    private void OpenHub_Click(object sender, RoutedEventArgs e) => OpenHub();
    private void OpenHub()
    {
        if (_hub is { IsVisible: true }) { _hub.Activate(); return; }
        Topmost = false;
        _hub = new ApexHubWindow(_prayer);
        _hub.Closed += (_, _) => { _hub = null; Topmost = true; };
        _hub.Show();
        _hub.Activate();
    }
    private void ShowMessage(string source, string message)
    {
        MessageSourceLabel.Text = source switch { "PHONE" => "PHONE · الهاتف", "PC" => "WINDOWS · الكمبيوتر", _ => "WINDOWS · " + source };
        MessageBodyText.Text = message;
        MessageBanner.Visibility = Visibility.Visible;
        ShowIsland();
        _hide.Stop();
        _messageTimer.Stop(); _messageTimer.Start();
    }
    private void DismissMessage_Click(object sender, RoutedEventArgs e)
    {
        _messageTimer.Stop(); MessageBanner.Visibility = Visibility.Collapsed;
        if (!CursorOverOpenSurface() && !_state.AlwaysVisible) _hide.Start();
    }
    private void SendMessage_Click(object sender, RoutedEventArgs e)
    {
        var message = MessageInput.Text.Trim();
        if (message.Length == 0) return;
        if (!_state.PhoneControlEnabled || !_server.IsRunning || !_server.HasPairedClient)
        { _state.Status = _state.VoiceLanguage == "Arabic" ? "فعّل التحكم من الهاتف واربطه أولًا." : "Enable phone control and pair your phone first."; return; }
        _server.PostComputerMessage(message);
        MessageInput.Clear();
        ShowMessage("PC", message);
        _state.Status = _state.VoiceLanguage == "Arabic" ? "تم إرسال الرسالة للهاتف المرتبط." : "Message sent to the paired phone.";
    }
    private void ShowIslandFromStudio()
    {
        ShowIsland();
        _state.Expanded = true;
        ExpandedPanel.Visibility = Visibility.Visible;
        Activate();
    }
    private async Task ExecuteStudioActionAsync(string action)
    {
        switch (action)
        {
            case "volume.down": WindowsControl.VolumeDown(); _state.Status = "تم خفض الصوت."; break;
            case "volume.up": WindowsControl.VolumeUp(); _state.Status = "تم رفع الصوت."; break;
            case "volume.mute": WindowsControl.Mute(); _state.Status = "تم تبديل كتم الصوت."; break;
            case "media.previous": await SendMediaAsync("previous"); break;
            case "media.playpause": await SendMediaAsync("playpause"); break;
            case "media.next": await SendMediaAsync("next"); break;
            case "screenshot": await CaptureScreenshotAsync(); break;
            case "record": await ToggleRecordingAsync(); break;
            case "app.settings": _state.Status = WindowsControl.Open("settings"); break;
            case "app.explorer": _state.Status = WindowsControl.Open("explorer"); break;
            case "app.calculator": _state.Status = WindowsControl.Open("calculator"); break;
            case "hub": OpenHub(); _state.Status = "Apex Hub opened."; break;
            case "system.lock": _state.Status = WindowsControl.LockScreen(); break;
            case "call.mic": _state.Status = CallControlService.Toggle(_state.CallApp, false); break;
            case "call.camera": _state.Status = CallControlService.Toggle(_state.CallApp, true); break;
            case "game.toggle": _state.GamingMode = !_state.GamingMode; _state.Status = _state.GamingMode ? "وضع اللعب مفعّل." : "وضع اللعب متوقف."; break;
        }
    }
    private void CloseSettings_Click(object sender, RoutedEventArgs e) => SettingsPanel.Visibility = Visibility.Collapsed;
    private void PresetPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PresetPicker.SelectedItem is ComboBoxItem item && DataContext is IslandState state && item.Content.ToString() != state.Preset) state.ApplyPreset(item.Content.ToString()!);
    }
    private void BackgroundPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BackgroundPicker.SelectedItem is ComboBoxItem item && DataContext is IslandState state && item.Content.ToString() != state.BackgroundStyle) state.BackgroundStyle = item.Content.ToString()!;
    }
    private void VolumeDown_Click(object sender, RoutedEventArgs e) { WindowsControl.VolumeDown(); _state.Status = "Volume down command sent."; }
    private void VolumeUp_Click(object sender, RoutedEventArgs e) { WindowsControl.VolumeUp(); _state.Status = "Volume up command sent."; }
    private void MediaVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (MediaVolumeLabel is null || _volumeSyncing) return;
        MediaVolumeLabel.Text = $"{e.NewValue:F0}%";
        try { WindowsControl.SetVolumePercent(e.NewValue); }
        catch (Exception ex) { _state.Status = "Volume unavailable: " + ex.Message; }
    }
    private async void MediaPrevious_Click(object sender, RoutedEventArgs e) => await SendMediaAsync("previous");
    private async void MediaPlayPause_Click(object sender, RoutedEventArgs e) => await SendMediaAsync("playpause");
    private async void MediaNext_Click(object sender, RoutedEventArgs e) => await SendMediaAsync("next");
    private async Task SendMediaAsync(string action)
    {
        bool handled;
        try { handled = await _media.ControlAsync(action); }
        catch { handled = false; }
        if (!handled)
        {
            if (action == "previous") WindowsControl.MediaPrevious();
            else if (action == "next") WindowsControl.MediaNext();
            else WindowsControl.MediaPlayPause();
        }
        _state.Status = handled
            ? (action == "next" ? "انتقلت للوسيط التالي." : "تم إرسال أمر الوسائط.")
            : "تم إرسال زر الوسائط لويندوز. الانتقال للتالي يحتاج دعمًا من تطبيق الفيديو أو قائمة تشغيل.";
        await RefreshMediaAsync();
    }
    private void CallMic_Click(object sender, RoutedEventArgs e) => _state.Status = CallControlService.Toggle(_state.CallApp, false);
    private void CallCamera_Click(object sender, RoutedEventArgs e) => _state.Status = CallControlService.Toggle(_state.CallApp, true);
    private void QuickFiles_Click(object sender, RoutedEventArgs e) => _state.Status = WindowsControl.Open("explorer");
    private void QuickSettings_Click(object sender, RoutedEventArgs e) => _state.Status = WindowsControl.Open("settings");
    private void QuickNotes_Click(object sender, RoutedEventArgs e) { OpenHub(); if (_hub is not null) _hub.HubTabs.SelectedIndex = 0; }
    private void QuickCalc_Click(object sender, RoutedEventArgs e) => _state.Status = WindowsControl.Open("calculator");
    private void CalendarTimer_Click(object sender, RoutedEventArgs e)
    {
        ShowIsland(); _state.Expanded = true;
        ExpandedPanel.Visibility = Visibility.Collapsed; SettingsPanel.Visibility = Visibility.Collapsed;
        ProductivityPanel.Visibility = Visibility.Visible;
    }
    private void CloseProductivity_Click(object sender, RoutedEventArgs e)
    { ProductivityPanel.Visibility = Visibility.Collapsed; ExpandedPanel.Visibility = Visibility.Visible; }
    private void Timer5_Click(object sender, RoutedEventArgs e) => _timer.Start(5);
    private void Timer15_Click(object sender, RoutedEventArgs e) => _timer.Start(15);
    private void Timer25_Click(object sender, RoutedEventArgs e) => _timer.Start(25);
    private void TimerCustom_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TimerMinutesInput.Text, out var minutes) || minutes is < 1 or > 120)
        { _state.Status = "اختار وقتًا من 1 إلى 120 دقيقة."; return; }
        _timer.Start(minutes);
        _state.Status = $"بدأ مؤقت {minutes} دقيقة.";
    }
    private void TimerPause_Click(object sender, RoutedEventArgs e) => _timer.PauseOrResume();
    private void TimerReset_Click(object sender, RoutedEventArgs e) => _timer.Reset();
    private void Lock_Click(object sender, RoutedEventArgs e) => _state.Status = WindowsControl.LockScreen();
    private async void Screenshot_Click(object sender, RoutedEventArgs e) => await CaptureScreenshotAsync();
    private async Task CaptureScreenshotAsync()
    {
        try { _state.Status = "Capturing screen…"; _state.Status = "Screenshot saved: " + await _capture.ScreenshotAsync(); }
        catch (Exception ex) { _state.Status = "Screenshot failed: " + ex.Message; }
    }
    private async void Record_Click(object sender, RoutedEventArgs e) => await ToggleRecordingAsync();
    private async Task ToggleRecordingAsync()
    {
        try
        {
            if (_capture.IsRecording) await _capture.StopRecordingAsync();
            else { var path = _capture.StartRecording(); _state.IsRecording = true; _state.Status = "Recording screen to " + path; }
        }
        catch (Exception ex) { _state.IsRecording = false; _state.Status = "Recording failed: " + ex.Message; }
    }
    private async Task HandleVoiceCommandAsync(string command)
    {
        ShowIsland(); _state.Expanded = true; ExpandedPanel.Visibility = Visibility.Visible;
        string reply;
        var english = _state.VoiceLanguage == "English";
        if (command.Contains("screenshot") || command.Contains("لقطة شاشة"))
        { await CaptureScreenshotAsync(); reply = _state.Status.StartsWith("Screenshot saved") ? (english ? "Screenshot saved." : "تم حفظ لقطة الشاشة.") : _state.Status; }
        else if (command.Contains("start recording") || command.Contains("ابدأ تسجيل"))
        { if (!_capture.IsRecording) await ToggleRecordingAsync(); reply = _capture.IsRecording ? (english ? "Screen recording started." : "بدأت تسجيل الشاشة.") : _state.Status; }
        else if (command.Contains("stop recording") || command.Contains("أوقف تسجيل"))
        { if (_capture.IsRecording) await ToggleRecordingAsync(); reply = english ? "Screen recording stopped." : "أوقفت تسجيل الشاشة."; }
        else if (command.Contains("lock screen") || command.Contains("اقفل الشاشة")) { var result = WindowsControl.LockScreen(); reply = result == "Screen locked." && !english ? "تم قفل الشاشة." : result; }
        else if (command.Contains("time") || command.Contains("الساعة كام")) reply = english ? "The time is " + _state.Clock : "الساعة دلوقتي " + _state.Clock;
        else reply = _assistant.Handle(command);
        _state.Status = reply;
        if (_state.SpeakAnswers) _wake.SpeakText(reply, _state.VoiceLanguage);
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    { try { _state.Save(); _state.Status = "Theme saved."; } catch (Exception ex) { _state.Status = "Save failed: " + ex.Message; } }
    private void Pair_Click(object sender, RoutedEventArgs e)
    {
        if (!_server.IsRunning) { _state.Status = "Browser control is unavailable. Check the server status in Design Studio."; return; }
        if (_state.PhoneControlEnabled && _server.PhoneUrl is null) { _state.Status = "Phone control is unavailable. Check the Wi-Fi connection and tap Pair again."; return; }
        var code = _server.CreatePairingCode();
        _state.Status = $"Open {(_state.PhoneControlEnabled ? _server.PhoneUrl : "http://127.0.0.1:8765")} and enter code {code} within 2 minutes.";
    }
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
