using System.IO;
using System.Runtime.InteropServices;

namespace E.DynamicIsland;

public static class StartMenuService
{
    public static void EnsureShortcut()
    {
        if (Environment.GetEnvironmentVariable("E_DYNAMIC_ISLAND_TEST") == "1") return;
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path is unavailable.");
        if (Path.GetFileName(executable).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)) return;
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "E APEX NOTCH.lnk");
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows shortcut service is unavailable.");
        var shell = Activator.CreateInstance(shellType) ?? throw new InvalidOperationException("Windows shortcut service could not start.");
        try
        {
            dynamic shortcut = ((dynamic)shell).CreateShortcut(path);
            try
            {
                shortcut.TargetPath = executable;
                shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
                shortcut.IconLocation = executable + ",0";
                shortcut.Description = "E APEX NOTCH — developed by EYAD";
                shortcut.Save();
            }
            finally { Marshal.FinalReleaseComObject(shortcut); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
