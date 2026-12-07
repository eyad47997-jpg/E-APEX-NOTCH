using System.Runtime.InteropServices;

namespace E.DynamicIsland;

public sealed class HotkeyService(IntPtr windowHandle) : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint virtualKey);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    private readonly List<int> _registered = [];
    public static readonly string[] AvailableKeys = ["Space", .. Enumerable.Range('A', 26).Select(x => ((char)x).ToString()), .. Enumerable.Range(1, 12).Select(x => "F" + x)];
    public string Configure(bool enabled, string toggle, string screenshot, string record)
    {
        Unregister();
        if (!enabled || Environment.GetEnvironmentVariable("E_DYNAMIC_ISLAND_TEST") == "1") return "";
        var keys = new[] { toggle, screenshot, record };
        if (keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 3 || keys.Any(k => !AvailableKeys.Contains(k)))
            return "Choose three different shortcut keys.";
        var failures = new List<string>();
        for (var index = 0; index < keys.Length; index++)
        {
            var id = index + 1;
            if (RegisterHotKey(windowHandle, id, 0x4003, VirtualKey(keys[index]))) _registered.Add(id);
            else failures.Add(keys[index]);
        }
        return failures.Count == 0 ? "" : "Shortcuts unavailable: " + string.Join(", ", failures);
    }
    private static uint VirtualKey(string key) => key == "Space" ? 0x20u : key.StartsWith('F') && int.TryParse(key[1..], out var number) ? (uint)(0x70 + number - 1) : key[0];
    private void Unregister() { foreach (var id in _registered) UnregisterHotKey(windowHandle, id); _registered.Clear(); }
    public void Dispose() => Unregister();
}
