using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Point = System.Windows.Point;

namespace E.DynamicIsland;

public sealed class IslandState : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<string?>? Changed;
    private string _preset = "Apex Signature";
    private string _background = "#F0081020";
    private string _accent = "#FF8CDFFF";
    private string _text = "#FFFFFFFF";
    private string _backgroundStyle = "Apex Signature";
    private double _width = 340;
    private double _collapsedWidth = 230;
    private string _notchSize = "Medium";
    private bool _showClock = true, _showBattery = true, _showPrayer = true, _showMedia = true, _showSystemStats;
    private double _opacity = 0.96;
    private bool _startWithWindows = true;
    private bool _alwaysVisible;
    private bool _runInBackground = true;
    private bool _enableShortcuts = true;
    private bool _phoneControlEnabled;
    private string _voiceLanguage = "English";
    private string _uiLanguage = "English";
    private bool _speakAnswers = true;
    private string _robotStyle = "Classic";
    private string _callApp = "Teams";
    private string _mediaTitle = "";
    private string _mediaArtist = "";
    private bool _mediaPlaying;
    private string _notchMode = "Floating";
    private int _peekDelayMs = 200;
    private bool _rememberLastPanel;
    private bool _use12HourClock;
    private bool _autoHideCompletely = true;
    private bool _gamingMode;
    private string _batteryLabel = "";
    private string _timerLabel = "00:00";
    private bool _timerActive;
    private bool _timerRunning;
    private string _shortcutToggle = "Space";
    private string _shortcutScreenshot = "S";
    private string _shortcutRecord = "R";
    private bool _expanded;
    private bool _wakeWordEnabled;
    private bool _isRecording;
    private bool _cameraActive;
    private bool _microphoneActive;
    private string _status = "Ready";
    private string _clock = DateTime.Now.ToString("HH:mm");
    private string _dateLabel = DateTime.Now.ToString("ddd dd MMM");
    private double _cpu, _ram;
    private double _fps;
    public string Preset { get => _preset; set => Set(ref _preset, value); }
    public string HeaderGlyph => Preset switch { "Halloween Night" => "🎃", "Winter Frost" => "❄", _ => "●" };
    public string Background { get => _background; set => Set(ref _background, value); }
    public string Accent { get => _accent; set => Set(ref _accent, value); }
    public string TextColor { get => _text; set => Set(ref _text, value); }
    public string BackgroundStyle { get => _backgroundStyle; set => Set(ref _backgroundStyle, value); }
    public double IslandWidth { get => _width; set => Set(ref _width, Math.Clamp(value, 240, 650)); }
    public double CollapsedWidth { get => _collapsedWidth; set => Set(ref _collapsedWidth, Math.Clamp(value, 180, 420)); }
    public string NotchSize { get => _notchSize; set => Set(ref _notchSize, value is "Small" or "Large" ? value : "Medium"); }
    public double HeaderHeight => NotchSize switch { "Small" => 48, "Large" => 76, _ => 62 };
    public bool ShowClock { get => _showClock; set => Set(ref _showClock, value); }
    public bool ShowBattery { get => _showBattery; set => Set(ref _showBattery, value); }
    public bool ShowPrayer { get => _showPrayer; set => Set(ref _showPrayer, value); }
    public bool ShowMedia { get => _showMedia; set => Set(ref _showMedia, value); }
    public bool ShowSystemStats { get => _showSystemStats; set => Set(ref _showSystemStats, value); }
    public void ApplyNotchSize(string size)
    {
        NotchSize = size;
        (CollapsedWidth, IslandWidth) = NotchSize switch
        {
            "Small" => (190d, 280d), "Large" => (350d, 390d), _ => (260d, 340d)
        };
    }
    public double EffectiveWidth => Expanded ? IslandWidth : CollapsedWidth;
    public double IslandOpacity { get => _opacity; set => Set(ref _opacity, Math.Clamp(value, 0.35, 1)); }
    public bool StartWithWindows { get => _startWithWindows; set => Set(ref _startWithWindows, value); }
    public bool AlwaysVisible { get => _alwaysVisible; set => Set(ref _alwaysVisible, value); }
    public bool RunInBackground { get => _runInBackground; set => Set(ref _runInBackground, value); }
    public bool EnableShortcuts { get => _enableShortcuts; set => Set(ref _enableShortcuts, value); }
    public bool PhoneControlEnabled { get => _phoneControlEnabled; set => Set(ref _phoneControlEnabled, value); }
    public string VoiceLanguage { get => _voiceLanguage; set => Set(ref _voiceLanguage, value is "Arabic" or "English" ? value : "English"); }
    public string UiLanguage { get => _uiLanguage; set => Set(ref _uiLanguage, value is "Arabic" or "English" ? value : "English"); }
    public bool SpeakAnswers { get => _speakAnswers; set => Set(ref _speakAnswers, value); }
    public string RobotStyle { get => _robotStyle; set => Set(ref _robotStyle, value is "Orb" or "Pixel" or "Cat" ? value : "Classic"); }
    public string CallApp { get => _callApp; set => Set(ref _callApp, value == "Zoom" ? "Zoom" : "Teams"); }
    public string MediaTitle { get => _mediaTitle; set => Set(ref _mediaTitle, value); }
    public string MediaArtist { get => _mediaArtist; set => Set(ref _mediaArtist, value); }
    public bool MediaPlaying { get => _mediaPlaying; set => Set(ref _mediaPlaying, value); }
    public bool MediaActive => !string.IsNullOrWhiteSpace(MediaTitle);
    public string NotchMode { get => _notchMode; set => Set(ref _notchMode, value == "Attached" ? "Attached" : "Floating"); }
    public int PeekDelayMs { get => _peekDelayMs; set => Set(ref _peekDelayMs, Math.Clamp(value, 0, 500)); }
    public bool RememberLastPanel { get => _rememberLastPanel; set => Set(ref _rememberLastPanel, value); }
    public bool Use12HourClock { get => _use12HourClock; set => Set(ref _use12HourClock, value); }
    public bool AutoHideCompletely { get => _autoHideCompletely; set => Set(ref _autoHideCompletely, value); }
    public bool GamingMode { get => _gamingMode; set => Set(ref _gamingMode, value); }
    public string BatteryLabel { get => _batteryLabel; set => Set(ref _batteryLabel, value); }
    public string TimerLabel { get => _timerLabel; set => Set(ref _timerLabel, value); }
    public bool TimerActive { get => _timerActive; set => Set(ref _timerActive, value); }
    public bool TimerRunning { get => _timerRunning; set => Set(ref _timerRunning, value); }
    public string TimerButtonText => TimerRunning ? "Pause" : "Resume";
    public string ShortcutToggle { get => _shortcutToggle; set => Set(ref _shortcutToggle, value); }
    public string ShortcutScreenshot { get => _shortcutScreenshot; set => Set(ref _shortcutScreenshot, value); }
    public string ShortcutRecord { get => _shortcutRecord; set => Set(ref _shortcutRecord, value); }
    public bool Expanded { get => _expanded; set => Set(ref _expanded, value); }
    public bool WakeWordEnabled { get => _wakeWordEnabled; set => Set(ref _wakeWordEnabled, value); }
    public bool IsRecording { get => _isRecording; set => Set(ref _isRecording, value); }
    public bool CameraActive { get => _cameraActive; set => Set(ref _cameraActive, value); }
    public bool MicrophoneActive { get => _microphoneActive; set => Set(ref _microphoneActive, value); }
    public string Status { get => _status; set => Set(ref _status, value); }
    public string Clock { get => _clock; set => Set(ref _clock, value); }
    public string DateLabel { get => _dateLabel; set => Set(ref _dateLabel, value); }
    public string StatusIndicator
    {
        get
        {
            var signals = new List<string>();
            if (IsRecording) signals.Add("REC");
            if (CameraActive) signals.Add("CAM");
            if (WakeWordEnabled || MicrophoneActive) signals.Add("MIC");
            if (GamingMode) signals.Add("GAME");
            return signals.Count == 0 ? "" : "● " + string.Join(" · ", signals);
        }
    }
    public string RecordButtonText => IsRecording ? "Stop" : "Record";
    public double Cpu { get => _cpu; set => Set(ref _cpu, value); }
    public double Ram { get => _ram; set => Set(ref _ram, value); }
    public double Fps { get => _fps; set => Set(ref _fps, value); }
    public Brush BackgroundBrush => StyledBackground(Background, BackgroundStyle);
    public Brush IslandBorderBrush => Brush(BackgroundStyle is "Liquid Glass" or "Apex Signature" ? "#9958A8D0" : "#4A4054");
    public Brush AccentBrush => Brush(Accent);
    public Brush TextBrush => Brush(TextColor);
    public static string DataPath => Path.Combine(DataStore.Root, "settings.json");

    private static Brush Brush(string color)
    {
        try { var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); brush.Freeze(); return brush; }
        catch { return Brushes.White; }
    }
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (name == nameof(Preset)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderGlyph)));
        if (name is nameof(Background) or nameof(BackgroundStyle)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BackgroundBrush)));
        if (name == nameof(BackgroundStyle)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IslandBorderBrush)));
        if (name == nameof(Accent)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AccentBrush)));
        if (name == nameof(TextColor)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TextBrush)));
        if (name is nameof(IsRecording) or nameof(WakeWordEnabled) or nameof(CameraActive) or nameof(MicrophoneActive) or nameof(GamingMode)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusIndicator)));
        if (name == nameof(IsRecording)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RecordButtonText)));
        if (name is nameof(IslandWidth) or nameof(CollapsedWidth) or nameof(Expanded)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EffectiveWidth)));
        if (name == nameof(NotchSize)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderHeight)));
        if (name == nameof(MediaTitle)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MediaActive)));
        if (name == nameof(TimerRunning)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TimerButtonText)));
        Changed?.Invoke(name);
    }
    public void ApplyPreset(string name)
    {
        Preset = name;
        (Background, Accent, TextColor) = name switch
        {
            "Apex Signature" => ("#F0081020", "#FF8CDFFF", "#FFFFFFFF"),
            "Apple Inspired" => ("#F00A0A0E", "#FFA776E9", "#FFFFFFFF"),
            "Cyberpunk" => ("#F00D101A", "#FF00F5D4", "#FFFFFFFF"),
            "Futuristic Neon" => ("#F0081028", "#FF22AAFF", "#FFFFFFFF"),
            "Minimal Black" => ("#F0080808", "#FFBBBBBB", "#FFFFFFFF"),
            "Blue Glass" => ("#D01D3A5B", "#FF5DBBFF", "#FFFFFFFF"),
            "AMOLED Dark" => ("#FF000000", "#FFAF86FF", "#FFFFFFFF"),
            "Rose Gold" => ("#F01F121B", "#FFF3A6B2", "#FFFFF3F3"),
            "Emerald Glow" => ("#F0091B19", "#FF65E2B1", "#FFF2FFF8"),
            "Ocean Blue" => ("#E00B253E", "#FF7DCDFF", "#FFFFFFFF"),
            "Halloween Night" => ("#F0181022", "#FFFF9A36", "#FFFFF2DE"),
            "Winter Frost" => ("#E0102635", "#FF9DE7FF", "#FFF4FCFF"),
            "Solar Flare" => ("#F02C160D", "#FFFFB347", "#FFFFF5E9"),
            "Mint Breeze" => ("#E00C2725", "#FF8AF5D3", "#FFF2FFF9"),
            "Royal Gold" => ("#F01D1822", "#FFFFD475", "#FFFFF8E8"),
            "Sakura Pink" => ("#F0261725", "#FFFF9BCB", "#FFFFF2FA"),
            "Liquid Glass" => ("#B0283E56", "#FFB9F1FF", "#FFFFFFFF"),
            _ => ("#F016141D", "#A776E9", "#FFFFFFFF")
        };
        BackgroundStyle = name switch
        {
            "Apex Signature" => "Apex Signature",
            "Purple Galaxy" => "Galaxy", "Cyberpunk" => "Neon", "Futuristic Neon" => "Aurora",
            "Blue Glass" => "Blue Glass", "Apple Inspired" => "Solid", "Rose Gold" => "Sunset", "Emerald Glow" => "Neon", "Ocean Blue" => "Blue Glass", "Halloween Night" => "Halloween", "Winter Frost" => "Winter", "Solar Flare" => "Sunset", "Mint Breeze" => "Aurora", "Royal Gold" => "Midnight", "Sakura Pink" => "Sunset", "Liquid Glass" => "Liquid Glass", _ => "Solid"
        };
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DataPath)!);
        File.WriteAllText(DataPath, JsonSerializer.Serialize(new ThemeDto(Preset, Background, Accent, TextColor, IslandWidth, IslandOpacity, StartWithWindows, BackgroundStyle, AlwaysVisible, RunInBackground, CollapsedWidth, EnableShortcuts, ShortcutToggle, ShortcutScreenshot, ShortcutRecord, PhoneControlEnabled, VoiceLanguage, RobotStyle, CallApp, NotchMode, PeekDelayMs, RememberLastPanel, SpeakAnswers, Use12HourClock, AutoHideCompletely, GamingMode, UiLanguage, NotchSize, ShowClock, ShowBattery, ShowPrayer, ShowMedia, ShowSystemStats)));
    }
    public static IslandState Load()
    {
        var state = new IslandState();
        try
        {
            if (!File.Exists(DataPath)) return state;
            var dto = JsonSerializer.Deserialize<ThemeDto>(File.ReadAllText(DataPath));
            if (dto is null) return state;
            state.Preset = dto.Preset; state.Background = dto.Background; state.Accent = dto.Accent;
            state.TextColor = dto.TextColor; state.IslandWidth = dto.Width; state.IslandOpacity = dto.Opacity;
            state.StartWithWindows = dto.StartWithWindows;
            state.BackgroundStyle = dto.BackgroundStyle;
            state.AlwaysVisible = dto.AlwaysVisible;
            state.RunInBackground = dto.RunInBackground;
            state.CollapsedWidth = dto.CollapsedWidth;
            state.EnableShortcuts = dto.EnableShortcuts;
            state.ShortcutToggle = dto.ShortcutToggle;
            state.ShortcutScreenshot = dto.ShortcutScreenshot;
            state.ShortcutRecord = dto.ShortcutRecord;
            // LAN access requires a fresh opt-in on each launch, even when an older settings file saved it as enabled.
            state.PhoneControlEnabled = false;
            state.VoiceLanguage = dto.VoiceLanguage;
            state.UiLanguage = dto.UiLanguage;
            state.SpeakAnswers = dto.SpeakAnswers;
            state.RobotStyle = dto.RobotStyle;
            state.CallApp = dto.CallApp;
            state.NotchMode = dto.NotchMode;
            state.PeekDelayMs = dto.PeekDelayMs;
            state.RememberLastPanel = dto.RememberLastPanel;
            state.Use12HourClock = dto.Use12HourClock;
            state.AutoHideCompletely = dto.AutoHideCompletely;
            state.GamingMode = dto.GamingMode;
            state.NotchSize = dto.NotchSize;
            state.ShowClock = dto.ShowClock;
            state.ShowBattery = dto.ShowBattery;
            state.ShowPrayer = dto.ShowPrayer;
            state.ShowMedia = dto.ShowMedia;
            state.ShowSystemStats = dto.ShowSystemStats;
        }
        catch { state.Status = "Could not load settings"; }
        return state;
    }
    private static Brush StyledBackground(string color, string style)
    {
        Color baseColor;
        try { baseColor = (Color)ColorConverter.ConvertFromString(color); }
        catch { baseColor = Color.FromRgb(17, 16, 29); }
        if (style == "Solid") return Brush(color);
        (Color start, Color end) = style switch
        {
            "Apex Signature" => (Color.FromArgb(245, 14, 31, 60), Color.FromArgb(248, 10, 12, 28)),
            "Midnight" => (Color.FromRgb(31, 31, 46), Color.FromRgb(7, 9, 18)),
            "Galaxy" => (Color.FromRgb(43, 29, 59), Color.FromRgb(12, 11, 22)),
            "Aurora" => (Color.FromRgb(13, 78, 89), Color.FromRgb(47, 25, 79)),
            "Blue Glass" => (Color.FromArgb(218, 36, 84, 130), Color.FromArgb(237, 10, 24, 48)),
            "Sunset" => (Color.FromRgb(123, 50, 84), Color.FromRgb(37, 16, 44)),
            "Neon" => (Color.FromRgb(13, 48, 59), Color.FromRgb(16, 10, 31)),
            "Halloween" => (Color.FromRgb(59, 26, 56), Color.FromRgb(15, 10, 20)),
            "Winter" => (Color.FromRgb(21, 55, 75), Color.FromRgb(8, 18, 33)),
            "Liquid Glass" => (Color.FromArgb(170, 86, 129, 161), Color.FromArgb(142, 25, 42, 65)),
            _ => (baseColor, baseColor)
        };
        var brush = new LinearGradientBrush(start, end, new Point(0, 0), new Point(1, 1));
        brush.Freeze();
        return brush;
    }
}

public sealed record ThemeDto(string Preset, string Background, string Accent, string TextColor, double Width, double Opacity, bool StartWithWindows = true, string BackgroundStyle = "Solid", bool AlwaysVisible = false, bool RunInBackground = true, double CollapsedWidth = 230, bool EnableShortcuts = true, string ShortcutToggle = "Space", string ShortcutScreenshot = "S", string ShortcutRecord = "R", bool PhoneControlEnabled = false, string VoiceLanguage = "English", string RobotStyle = "Classic", string CallApp = "Teams", string NotchMode = "Floating", int PeekDelayMs = 200, bool RememberLastPanel = false, bool SpeakAnswers = true, bool Use12HourClock = false, bool AutoHideCompletely = true, bool GamingMode = false, string UiLanguage = "English", string NotchSize = "Medium", bool ShowClock = true, bool ShowBattery = true, bool ShowPrayer = true, bool ShowMedia = true, bool ShowSystemStats = false);
