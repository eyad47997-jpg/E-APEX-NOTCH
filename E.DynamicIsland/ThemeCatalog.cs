using System.IO;
using System.Text.Json;

namespace E.DynamicIsland;

public sealed record ThemeProfile(string Id, string Name, string Background, string Accent, string TextColor, double Width, double Opacity, bool BuiltIn, string BackgroundStyle = "Solid", double CollapsedWidth = 230);

public sealed class ThemeCatalog
{
    private static readonly string[] Presets = ["Apex Signature", "Purple Galaxy", "Apple Inspired", "Cyberpunk", "Futuristic Neon", "Minimal Black", "Blue Glass", "AMOLED Dark", "Rose Gold", "Emerald Glow", "Ocean Blue", "Halloween Night", "Winter Frost", "Solar Flare", "Mint Breeze", "Royal Gold", "Sakura Pink", "Liquid Glass"];
    private static string FilePath => Path.Combine(DataStore.Root, "themes.json");
    private readonly object _gate = new();
    private readonly List<ThemeProfile> _custom;

    public ThemeCatalog()
    {
        try { _custom = JsonSerializer.Deserialize<List<ThemeProfile>>(File.ReadAllText(FilePath)) ?? []; }
        catch { _custom = []; }
        _custom.RemoveAll(t => t.BuiltIn || !Valid(t) || string.IsNullOrWhiteSpace(t.Id));
    }

    public IReadOnlyList<ThemeProfile> List()
    {
        lock (_gate)
        {
            var builtIns = Presets.Select(name =>
            {
                var state = new IslandState();
                state.ApplyPreset(name);
                return new ThemeProfile("builtin:" + name, name, state.Background, state.Accent, state.TextColor, state.IslandWidth, state.IslandOpacity, true, state.BackgroundStyle, state.CollapsedWidth);
            });
            return builtIns.Concat(_custom).ToArray();
        }
    }

    public ThemeProfile? Find(string id) => List().FirstOrDefault(t => t.Id == id);

    public ThemeProfile Save(string name, ThemeDto dto)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 40 || name.Any(char.IsControl)) throw new ArgumentException("Name must be 1–40 characters.");
        var profile = new ThemeProfile(Guid.NewGuid().ToString("N"), name, dto.Background, dto.Accent, dto.TextColor, dto.Width, dto.Opacity, false, dto.BackgroundStyle, dto.CollapsedWidth);
        if (!Valid(profile)) throw new ArgumentException("Invalid colors or dimensions.");
        lock (_gate)
        {
            if (_custom.Count >= 32) throw new InvalidOperationException("Maximum of 32 saved designs reached.");
            if (Presets.Contains(name, StringComparer.OrdinalIgnoreCase) || _custom.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Design name already exists.");
            _custom.Add(profile);
            try { Persist(); }
            catch { _custom.Remove(profile); throw; }
        }
        return profile;
    }

    public bool Delete(string id)
    {
        lock (_gate)
        {
            var removed = _custom.RemoveAll(t => t.Id == id) > 0;
            if (removed) Persist();
            return removed;
        }
    }

    private void Persist()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_custom));
        File.Move(temp, FilePath, true);
    }

    public static bool ValidColor(string? value) => value is { Length: 7 or 9 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
    public static readonly string[] BackgroundStyles = ["Apex Signature", "Solid", "Midnight", "Galaxy", "Aurora", "Blue Glass", "Sunset", "Neon", "Halloween", "Winter", "Liquid Glass"];
    private static bool Valid(ThemeProfile t) => ValidColor(t.Background) && ValidColor(t.Accent) && ValidColor(t.TextColor) && BackgroundStyles.Contains(t.BackgroundStyle) &&
        double.IsFinite(t.CollapsedWidth) && t.CollapsedWidth is >= 180 and <= 420 &&
        double.IsFinite(t.Width) && t.Width is >= 240 and <= 650 && double.IsFinite(t.Opacity) && t.Opacity is >= 0.35 and <= 1;
}
