using System.IO;

namespace E.DynamicIsland;

public static class DataStore
{
    private static readonly Lazy<string> AppRoot = new(() =>
    {
        var parent = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var current = Path.Combine(parent, "E APEX NOTCH");
        var previous = Path.Combine(parent, "E Dynamic Island AI");
        try
        {
            if (!Directory.Exists(current) && Directory.Exists(previous))
            {
                Directory.CreateDirectory(current);
                foreach (var file in new[] { "settings.json", "themes.json" })
                {
                    var oldPath = Path.Combine(previous, file);
                    if (File.Exists(oldPath)) File.Copy(oldPath, Path.Combine(current, file), overwrite: false);
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return current;
    });
    public static string Root => Environment.GetEnvironmentVariable("E_DYNAMIC_ISLAND_DATA_DIR") is { Length: > 0 } path
        ? Path.GetFullPath(path) : AppRoot.Value;
}
