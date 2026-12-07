using System.Diagnostics;
using System.Runtime.InteropServices;

namespace E.DynamicIsland;

public static class CallControlService
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    public static string Toggle(string app, bool camera)
    {
        if (app is not ("Teams" or "Zoom")) return "Choose Teams or Zoom in Design Studio first.";
        var names = app == "Teams" ? new[] { "ms-teams", "Teams" } : new[] { "Zoom" };
        using var target = Process.GetProcesses()
            .FirstOrDefault(p => names.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase) && p.MainWindowHandle != IntPtr.Zero);
        if (target is null) return app + " is not open. Start a call first.";
        var window = target.MainWindowHandle;
        if (!SetForegroundWindow(window) || GetForegroundWindow() != window)
            return "Could not focus " + app + ". Open its call window and try again.";
        if (app == "Teams") Chord([0x11, 0x10], camera ? (byte)0x4F : (byte)0x4D);
        else Chord([0x12], camera ? (byte)0x56 : (byte)0x41);
        return (camera ? "Camera" : "Microphone") + " toggle sent to " + app + ". Check its call controls for the current state.";
    }

    private static void Chord(byte[] modifiers, byte key)
    {
        foreach (var modifier in modifiers) keybd_event(modifier, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 2, UIntPtr.Zero);
        for (var i = modifiers.Length - 1; i >= 0; i--) keybd_event(modifiers[i], 0, 2, UIntPtr.Zero);
    }
}
