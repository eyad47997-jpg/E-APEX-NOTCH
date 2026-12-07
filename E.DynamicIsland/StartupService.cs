using Microsoft.Win32;
using System.IO;

namespace E.DynamicIsland;

public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "E APEX NOTCH";
    public static void SetEnabled(bool enabled)
    {
        if (Environment.GetEnvironmentVariable("E_DYNAMIC_ISLAND_TEST") == "1") return;
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? throw new InvalidOperationException("Windows startup registry key is unavailable.");
        key.DeleteValue("E Dynamic Island AI", throwOnMissingValue: false);
        if (enabled)
        {
            var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path is unavailable.");
            if (Path.GetFileName(executable).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)) return;
            key.SetValue(ValueName, $"\"{executable}\"");
        }
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
