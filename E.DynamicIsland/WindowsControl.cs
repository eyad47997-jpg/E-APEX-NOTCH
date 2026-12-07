using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace E.DynamicIsland;

public static class WindowsControl
{
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool LockWorkStation();
    [StructLayout(LayoutKind.Sequential)] private struct FileTime { public uint Low, High; public ulong Value => ((ulong)High << 32) | Low; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)] private struct MemoryStatus
    {
        public uint Length; public uint Load; public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    private static ulong _idle, _total;
    private static void Key(byte key) { keybd_event(key, 0, 0, UIntPtr.Zero); keybd_event(key, 0, 2, UIntPtr.Zero); }
    public static void VolumeUp() { try { SetVolumePercent(GetVolumePercent() + 5); } catch { Key(0xAF); } }
    public static void VolumeDown() { try { SetVolumePercent(GetVolumePercent() - 5); } catch { Key(0xAE); } }
    public static void Mute()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            device.AudioEndpointVolume.Mute = !device.AudioEndpointVolume.Mute;
        }
        catch { Key(0xAD); }
    }
    public static int GetVolumePercent()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return (int)Math.Round(device.AudioEndpointVolume.MasterVolumeLevelScalar * 100);
    }
    public static void SetVolumePercent(double percent)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        if (percent > 0) device.AudioEndpointVolume.Mute = false;
        device.AudioEndpointVolume.MasterVolumeLevelScalar = (float)(Math.Clamp(percent, 0, 100) / 100);
    }
    public static void MediaPlayPause() => Key(0xB3);
    public static void MediaNext() => Key(0xB0);
    public static void MediaPrevious() => Key(0xB1);
    public static string BatteryLabel()
    {
        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        return (power.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0 || power.BatteryLifePercent < 0
            ? "" : $"BAT {power.BatteryLifePercent * 100:F0}%";
    }
    public static string LockScreen() => LockWorkStation() ? "Screen locked." : $"Could not lock screen (Windows error {Marshal.GetLastWin32Error()}).";
    public static (double Cpu, double Ram) GetUsage()
    {
        double cpu = 0, ram = 0;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var i = idle.Value; var t = kernel.Value + user.Value;
            if (_total > 0 && t > _total) cpu = Math.Clamp(100.0 * (1.0 - (double)(i - _idle) / (t - _total)), 0, 100);
            _idle = i; _total = t;
        }
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref status)) ram = status.Load;
        return (cpu, ram);
    }
    private static readonly Dictionary<string, string> Apps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["explorer"] = "explorer.exe", ["notepad"] = "notepad.exe", ["calculator"] = "calc.exe", ["settings"] = "ms-settings:"
    };
    public static string Open(string app)
    {
        if (!Apps.TryGetValue(app, out var path)) return "This application is not approved.";
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); return $"Opened {app}."; }
        catch (Exception ex) { return $"Could not open {app}: {ex.Message}"; }
    }
}
