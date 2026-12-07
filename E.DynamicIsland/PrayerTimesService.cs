using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Geolocation;

namespace E.DynamicIsland;

public sealed class PrayerTimesService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly string[] Names = ["Fajr", "Sunrise", "Dhuhr", "Asr", "Maghrib", "Isha"];
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _path = Path.Combine(DataStore.Root, "prayer.json");
    private PrayerData _data = new();
    private DateTimeOffset _lastAttempt;

    public event Action? Changed;
    public string City => _data.City;
    public string Country => _data.Country;
    public int Method => _data.Method;
    public string Date => _data.Date;
    public string TimeZone => _data.TimeZone;
    public bool AutoLocation => _data.AutoLocation;
    public string DisplayLocation => AutoLocation ? "Device location" : $"{City}, {Country}";
    public IReadOnlyDictionary<string, string> Times => _data.Times;
    public string Error { get; private set; } = "";
    public bool IsConfigured => AutoLocation
        ? _data.Latitude is >= -90 and <= 90 && _data.Longitude is >= -180 and <= 180 && (_data.Latitude != 0 || _data.Longitude != 0)
        : !string.IsNullOrWhiteSpace(City) && !string.IsNullOrWhiteSpace(Country);
    public void ReportError(string message) { Error = message; Changed?.Invoke(); }

    public PrayerTimesService()
    {
        try
        {
            if (File.Exists(_path)) _data = JsonSerializer.Deserialize<PrayerData>(File.ReadAllText(_path)) ?? new();
            else { MigrateHubLocation(); if (!IsConfigured) _data.AutoLocation = true; }
        }
        catch { Error = "Could not read saved prayer settings."; }
        _data.Times ??= [];
    }

    private void MigrateHubLocation()
    {
        var hubPath = Path.Combine(DataStore.Root, "hub.json");
        if (!File.Exists(hubPath)) return;
        using var document = JsonDocument.Parse(File.ReadAllText(hubPath));
        var root = document.RootElement;
        if (root.TryGetProperty("PrayerCity", out var city)) _data.City = city.GetString()?.Trim() ?? "";
        if (root.TryGetProperty("PrayerCountry", out var country)) _data.Country = country.GetString()?.Trim() ?? "";
        if (root.TryGetProperty("PrayerMethod", out var method) && method.TryGetInt32(out var number)) _data.Method = number;
        if (root.TryGetProperty("PrayerDate", out var date)) _data.Date = date.GetString() ?? "";
        if (root.TryGetProperty("PrayerTimes", out var times) && times.ValueKind == JsonValueKind.Object)
            foreach (var item in times.EnumerateObject()) _data.Times[item.Name] = item.Value.GetString() ?? "";
        if (IsConfigured) Save();
    }

    public async Task ConfigureAsync(string city, string country, int method)
    {
        city = city.Trim(); country = country.Trim();
        if (city.Length is < 2 or > 80 || country.Length is < 2 or > 80)
            throw new ArgumentException("Enter a city and a country.");
        if (method is not (0 or 3 or 4 or 5)) throw new ArgumentException("Invalid calculation method.");
        var changed = _data.AutoLocation || !string.Equals(_data.City, city, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(_data.Country, country, StringComparison.OrdinalIgnoreCase) || _data.Method != method;
        _data.AutoLocation = false; _data.City = city; _data.Country = country; _data.Method = method;
        if (changed) { _data.Date = ""; _data.Times.Clear(); _data.TimeZone = ""; }
        Save(); Changed?.Invoke();
        await RefreshAsync(true);
    }

    public async Task UseCurrentLocationAsync(int? method = null)
    {
        // Windows owns the consent prompt; this method must be called on the foreground UI thread.
        var access = await Geolocator.RequestAccessAsync();
        if (access != GeolocationAccessStatus.Allowed)
            throw new InvalidOperationException("Allow location for this app in Windows Settings, or enter a city manually.");
        var locator = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
        var position = await locator.GetGeopositionAsync(TimeSpan.FromMinutes(15), TimeSpan.FromSeconds(15));
        var latitude = Math.Round(position.Coordinate.Point.Position.Latitude, 3);
        var longitude = Math.Round(position.Coordinate.Point.Position.Longitude, 3);
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180 || latitude == 0 && longitude == 0)
            throw new InvalidDataException("Windows did not provide a usable location.");
        var changed = !_data.AutoLocation || Math.Abs(_data.Latitude - latitude) > 0.02 || Math.Abs(_data.Longitude - longitude) > 0.02 || method is not null && _data.Method != method;
        _data.AutoLocation = true;
        _data.Latitude = latitude;
        _data.Longitude = longitude;
        if (method is { } selected) _data.Method = selected;
        if (changed) { _data.Date = ""; _data.Times.Clear(); _data.TimeZone = ""; }
        Error = "";
        Save(); Changed?.Invoke();
        await RefreshAsync(changed);
    }

    public async Task RefreshAsync(bool force = false)
    {
        if (!IsConfigured) return;
        if (!await _gate.WaitAsync(0)) return;
        try
        {
            var today = CityNow().ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            if (!force && _data.Date == today && _data.Times.Count == Names.Length) return;
            if (!force && DateTimeOffset.UtcNow - _lastAttempt < TimeSpan.FromMinutes(15)) return;
            _lastAttempt = DateTimeOffset.UtcNow;
            var url = AutoLocation
                ? $"https://api.aladhan.com/v1/timings/{today}?latitude={_data.Latitude.ToString(CultureInfo.InvariantCulture)}&longitude={_data.Longitude.ToString(CultureInfo.InvariantCulture)}"
                : $"https://api.aladhan.com/v1/timingsByCity/{today}?city={Uri.EscapeDataString(City)}&country={Uri.EscapeDataString(Country)}";
            if (Method != 0) url += $"&method={Method}";
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            if (root.GetProperty("code").GetInt32() != 200) throw new InvalidDataException("Prayer service rejected this location.");
            var data = root.GetProperty("data");
            var timings = data.GetProperty("timings");
            var parsed = new Dictionary<string, string>();
            foreach (var name in Names)
            {
                var value = timings.GetProperty(name).GetString() ?? "";
                if (value.Length < 5 || !TimeOnly.TryParseExact(value[..5], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new InvalidDataException("Invalid prayer time: " + name);
                parsed[name] = value[..5];
            }
            _data.Times = parsed;
            _data.Date = today;
            _data.TimeZone = data.GetProperty("meta").GetProperty("timezone").GetString() ?? "";
            Error = "";
            Save(); Changed?.Invoke();
        }
        catch (Exception ex) { Error = ex.Message; Changed?.Invoke(); }
        finally { _gate.Release(); }
    }

    public DateTime CityNow()
    {
        try { return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(TimeZone)).DateTime; }
        catch { return DateTime.Now; }
    }

    public (string Name, string Time)? NextPrayer()
    {
        if (_data.Times.Count == 0 || _data.Date != CityNow().ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)) return null;
        var now = TimeOnly.FromDateTime(CityNow());
        foreach (var name in new[] { "Fajr", "Dhuhr", "Asr", "Maghrib", "Isha" })
            if (_data.Times.TryGetValue(name, out var time) && TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) && parsed > now)
                return (name, time);
        return null;
    }

    public static string FormatTime(string? value, bool arabic)
    {
        if (value is null || !TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return "—";
        var hour = time.Hour % 12;
        if (hour == 0) hour = 12;
        return $"{hour:00}:{time.Minute:00} {(arabic ? (time.Hour < 12 ? "ص" : "م") : (time.Hour < 12 ? "AM" : "PM"))}";
    }

    private void Save()
    {
        Directory.CreateDirectory(DataStore.Root);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data));
        File.Move(temp, _path, true);
    }

    private sealed class PrayerData
    {
        public string City { get; set; } = "";
        public string Country { get; set; } = "";
        public bool AutoLocation { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public int Method { get; set; }
        public string Date { get; set; } = "";
        public string TimeZone { get; set; } = "";
        public Dictionary<string, string> Times { get; set; } = [];
    }
}
