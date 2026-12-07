using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Clipboard = System.Windows.Clipboard;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace E.DynamicIsland;

public partial class ApexHubWindow : Window
{
    private readonly PrayerTimesService _prayer;
    private readonly string _path = Path.Combine(DataStore.Root, "hub.json");
    private readonly DispatcherTimer _clipboardTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly bool _arabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";
    private HubData _data = new();
    private string _lastClipboard = "";

    public ApexHubWindow(PrayerTimesService prayer)
    {
        InitializeComponent();
        _prayer = prayer;
        LoadData();
        NotesInput.Text = _data.Notes;
        PrayerCityInput.Text = _prayer.City;
        PrayerCountryInput.Text = _prayer.Country;
        foreach (System.Windows.Controls.ComboBoxItem item in PrayerMethodPicker.Items)
            if (int.TryParse(item.Tag?.ToString(), out var method) && method == _prayer.Method) { PrayerMethodPicker.SelectedItem = item; break; }
        RefreshLists();
        ShowCachedPrayer();
        _prayer.Changed += PrayerChanged;
        if (_arabic) PrayerHelp.Text = "بعد موافقة ويندوز، تُرسل إحداثيات موقعك إلى خدمة AlAdhan عبر HTTPS لحساب المواقيت. أو أدخل المدينة والدولة يدويًا. قد تختلف المواقيت عن مسجدك المحلي.";
        if (!_arabic) UseEnglish();
        _clipboardTimer.Tick += (_, _) => CaptureClipboard(false);
        Closed += (_, _) => { _clipboardTimer.Stop(); _prayer.Changed -= PrayerChanged; };
    }

    private void UseEnglish()
    {
        FlowDirection = System.Windows.FlowDirection.LeftToRight;
        Heading.Text = "Your quick space";
        Subtitle.Text = "Notes, tasks, files and prayer times in one place on this PC";
        NotesTab.Header = "Notes"; TasksTab.Header = "Tasks"; ShelfTab.Header = "File shelf"; ClipboardTab.Header = "Clipboard"; PrayerTab.Header = "Prayer times";
        NotesHelp.Text = "Write a note and save it locally on this PC."; SaveNotesButton.Content = "Save note";
        AddTaskButton.Content = "Add"; ToggleTaskButton.Content = "Done / undone"; DeleteTaskButton.Content = "Delete selected";
        ShelfHelp.Text = "Keep shortcuts to your files here. Original files stay where they are.";
        AddFileButton.Content = "Add file"; OpenFileButton.Content = "Open selected"; RemoveFileButton.Content = "Remove shortcut";
        ClipboardHelp.Text = "Saved text stays on this PC. Turn on monitoring only when you want it.";
        WatchClipboard.Content = "Watch copied text while this window is open";
        CaptureClipboardButton.Content = "Save current text"; CopyClipboardButton.Content = "Copy selected"; ClearClipboardButton.Content = "Clear history";
        PrayerHelp.Text = "With Windows permission, your coordinates are sent to AlAdhan over HTTPS to calculate prayer times. Or enter a city and country manually. Local mosque times may differ.";
        PrayerAutoButton.Content = "Use device location automatically";
        PrayerLocationSettingsButton.Content = "Windows location settings";
        PrayerCityLabel.Text = "City"; PrayerCountryLabel.Text = "Country"; PrayerMethodLabel.Text = "Calculation method";
        PrayerRefreshButton.Content = "Show today's times";
        ((System.Windows.Controls.ComboBoxItem)PrayerMethodPicker.Items[0]).Content = "Automatic for location";
        ((System.Windows.Controls.ComboBoxItem)PrayerMethodPicker.Items[1]).Content = "Muslim World League";
        ((System.Windows.Controls.ComboBoxItem)PrayerMethodPicker.Items[2]).Content = "Umm Al-Qura";
        ((System.Windows.Controls.ComboBoxItem)PrayerMethodPicker.Items[3]).Content = "Egyptian Survey Authority";
        HubStatus.Text = "Your data stays on this PC.";
    }

    private void LoadData()
    {
        try { if (File.Exists(_path)) _data = JsonSerializer.Deserialize<HubData>(File.ReadAllText(_path)) ?? new(); }
        catch (Exception ex) { HubStatus.Text = (_arabic ? "تعذر فتح البيانات: " : "Could not load data: ") + ex.Message; }
        _data.Tasks ??= []; _data.Shelf ??= []; _data.Clipboard ??= [];
    }

    private void SaveData()
    {
        try
        {
            Directory.CreateDirectory(DataStore.Root);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(_data));
            File.Move(temp, _path, true);
            HubStatus.Text = _arabic ? "تم الحفظ على جهازك." : "Saved on this PC.";
        }
        catch (Exception ex) { HubStatus.Text = (_arabic ? "تعذر الحفظ: " : "Could not save: ") + ex.Message; }
    }

    private void RefreshLists()
    {
        TaskList.ItemsSource = null; TaskList.ItemsSource = _data.Tasks;
        ShelfList.ItemsSource = null; ShelfList.ItemsSource = _data.Shelf;
        ClipboardList.ItemsSource = null; ClipboardList.ItemsSource = _data.Clipboard;
    }

    private void SaveNotes_Click(object sender, RoutedEventArgs e)
    {
        _data.Notes = NotesInput.Text.Length > 50000 ? NotesInput.Text[..50000] : NotesInput.Text;
        SaveData();
    }

    private void AddTask_Click(object sender, RoutedEventArgs e)
    {
        var title = TaskInput.Text.Trim();
        if (title.Length == 0 || _data.Tasks.Count >= 200) return;
        _data.Tasks.Insert(0, new HubTask { Title = title });
        TaskInput.Clear(); RefreshLists(); SaveData();
    }
    private void TaskInput_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) AddTask_Click(sender, e); }
    private void ToggleTask_Click(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not HubTask task) return;
        task.Done = !task.Done; RefreshLists(); SaveData();
    }
    private void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not HubTask task) return;
        _data.Tasks.Remove(task); RefreshLists(); SaveData();
    }

    private void AddFile_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Multiselect = true, Title = _arabic ? "اختر ملفات للرف" : "Choose files for the shelf" };
        if (picker.ShowDialog(this) != true) return;
        foreach (var path in picker.FileNames.Take(20))
            if (_data.Shelf.Count < 100 && !_data.Shelf.Any(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)))
                _data.Shelf.Add(new HubFile { Path = path });
        RefreshLists(); SaveData();
    }
    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        if (ShelfList.SelectedItem is not HubFile file) return;
        if (!File.Exists(file.Path)) { HubStatus.Text = _arabic ? "الملف لم يعد موجودًا في مكانه." : "The file is no longer at its original location."; return; }
        try { Process.Start(new ProcessStartInfo(file.Path) { UseShellExecute = true }); }
        catch (Exception ex) { HubStatus.Text = ex.Message; }
    }
    private void RemoveFile_Click(object sender, RoutedEventArgs e)
    {
        if (ShelfList.SelectedItem is not HubFile file) return;
        _data.Shelf.Remove(file); RefreshLists(); SaveData();
    }

    private void WatchClipboard_Changed(object sender, RoutedEventArgs e)
    {
        if (WatchClipboard.IsChecked == true) _clipboardTimer.Start(); else _clipboardTimer.Stop();
    }
    private void CaptureClipboard_Click(object sender, RoutedEventArgs e) => CaptureClipboard(true);
    private void CaptureClipboard(bool report)
    {
        try
        {
            if (!Clipboard.ContainsText()) { if (report) HubStatus.Text = _arabic ? "لا يوجد نص في الحافظة." : "No text on the clipboard."; return; }
            var value = Clipboard.GetText().Trim();
            if (value.Length is < 1 or > 10000 || value == _lastClipboard || _data.Clipboard.Contains(value)) return;
            _lastClipboard = value;
            _data.Clipboard.Insert(0, value);
            if (_data.Clipboard.Count > 40) _data.Clipboard.RemoveAt(40);
            RefreshLists(); SaveData();
        }
        catch (Exception ex) { if (report) HubStatus.Text = ex.Message; }
    }
    private void CopyClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (ClipboardList.SelectedItem is not string value) return;
        try { Clipboard.SetText(value); _lastClipboard = value; }
        catch (Exception ex) { HubStatus.Text = ex.Message; }
    }
    private void ClearClipboard_Click(object sender, RoutedEventArgs e)
    {
        _data.Clipboard.Clear(); _lastClipboard = ""; RefreshLists(); SaveData();
    }

    private void ShowCachedPrayer()
    {
        if (_prayer.Times.Count == 0)
        {
            PrayerTimesList.ItemsSource = null;
            PrayerLocation.Text = _prayer.IsConfigured ? _prayer.DisplayLocation : "";
            PrayerStatus.Text = _prayer.Error.Length > 0 ? (_arabic ? "تعذر التحديث: " : "Refresh failed: ") + _prayer.Error : _prayer.IsConfigured ? (_arabic ? "اضغط عرض مواقيت اليوم لتحديثها." : "Press Show today's times to refresh.") : _prayer.AutoLocation ? (_arabic ? "اسمح لويندوز بالوصول للموقع، أو أدخل المدينة يدويًا." : "Allow Windows location, or enter a city manually.") : (_arabic ? "حدد مدينتك ودولتك أولًا." : "Set your city and country first.");
            return;
        }
        var names = _arabic
            ? new[] { ("Fajr", "الفجر"), ("Sunrise", "الشروق"), ("Dhuhr", "الظهر"), ("Asr", "العصر"), ("Maghrib", "المغرب"), ("Isha", "العشاء") }
            : new[] { ("Fajr", "Fajr"), ("Sunrise", "Sunrise"), ("Dhuhr", "Dhuhr"), ("Asr", "Asr"), ("Maghrib", "Maghrib"), ("Isha", "Isha") };
        PrayerTimesList.ItemsSource = names.Where(x => _prayer.Times.ContainsKey(x.Item1))
            .Select(x => $"{x.Item2}   ·   {PrayerTimesService.FormatTime(_prayer.Times[x.Item1], _arabic)}").ToArray();
        PrayerLocation.Text = $"{(_prayer.AutoLocation ? (_arabic ? "موقع الجهاز" : "Device location") : _prayer.DisplayLocation)} · {_prayer.Date} · {_prayer.TimeZone}";
        PrayerStatus.Text = _prayer.Error.Length > 0
            ? (_arabic ? "تعذر التحديث: " : "Refresh failed: ") + _prayer.Error
            : (_arabic ? "المواقيت حسب المدينة وطريقة الحساب المختارتين؛ قد تختلف عن مسجدك." : "Times use your city and calculation method; local mosque times may differ.");
    }

    private void PrayerChanged() => Dispatcher.BeginInvoke((Action)ShowCachedPrayer);

    private void OpenLocationSettings_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute = true }); }
        catch (Exception ex) { PrayerStatus.Text = ex.Message; }
    }

    private async void AutoPrayer_Click(object sender, RoutedEventArgs e)
    {
        PrayerAutoButton.IsEnabled = false;
        PrayerStatus.Text = _arabic ? "جاري طلب الموقع من ويندوز وتحميل المواقيت..." : "Requesting Windows location and loading times...";
        try
        {
            var method = int.TryParse((PrayerMethodPicker.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag?.ToString(), out var selected) ? selected : 0;
            await _prayer.UseCurrentLocationAsync(method);
            ShowCachedPrayer();
        }
        catch (Exception ex) { _prayer.ReportError(ex.Message); ShowCachedPrayer(); }
        finally { PrayerAutoButton.IsEnabled = true; }
    }

    private async void RefreshPrayer_Click(object sender, RoutedEventArgs e)
    {
        var city = PrayerCityInput.Text.Trim();
        var country = PrayerCountryInput.Text.Trim();
        if (city.Length < 2 || country.Length < 2)
        {
            PrayerStatus.Text = _arabic ? "اكتب المدينة والدولة أولًا." : "Enter both city and country.";
            return;
        }
        PrayerRefreshButton.IsEnabled = false;
        PrayerStatus.Text = _arabic ? "جاري تحميل المواقيت..." : "Loading prayer times...";
        try
        {
            var method = int.TryParse((PrayerMethodPicker.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag?.ToString(), out var selected) ? selected : 0;
            await _prayer.ConfigureAsync(city, country, method);
            ShowCachedPrayer();
        }
        catch (Exception ex)
        {
            PrayerStatus.Text = (_arabic ? "تعذر جلب المواقيت: " : "Could not load prayer times: ") + ex.Message;
        }
        finally { PrayerRefreshButton.IsEnabled = true; }
    }
}

public sealed class HubData
{
    public string Notes { get; set; } = "";
    public List<HubTask> Tasks { get; set; } = [];
    public List<HubFile> Shelf { get; set; } = [];
    public List<string> Clipboard { get; set; } = [];
    public string PrayerCity { get; set; } = "";
    public string PrayerCountry { get; set; } = "";
    public int PrayerMethod { get; set; }
    public string PrayerDate { get; set; } = "";
    public Dictionary<string, string> PrayerTimes { get; set; } = [];
}
public sealed class HubTask
{
    public string Title { get; set; } = "";
    public bool Done { get; set; }
    public string Display => (Done ? "✓  " : "○  ") + Title;
}
public sealed class HubFile
{
    public string Path { get; set; } = "";
    public string Name => System.IO.Path.GetFileName(Path);
}
