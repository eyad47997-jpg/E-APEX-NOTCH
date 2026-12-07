using Microsoft.Win32;

namespace E.DynamicIsland;

// Windows privacy history is a best-effort signal, not a guaranteed hardware-use API.
public static class DeviceActivityService
{
    private const string PathPrefix = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    public static bool CameraActive() => Active("webcam");
    public static bool MicrophoneActive() => Active("microphone");
    private static bool Active(string capability)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var key = root.OpenSubKey(PathPrefix + capability);
                if (key is not null && Scan(key, 0)) return true;
            }
            catch { /* Registry privacy history may be unavailable or restricted. */ }
        }
        return false;
    }
    private static bool Scan(RegistryKey key, int depth)
    {
        try
        {
            var start = Convert.ToInt64(key.GetValue("LastUsedTimeStart") ?? 0L);
            var stop = Convert.ToInt64(key.GetValue("LastUsedTimeStop") ?? 0L);
            if (start > 0 && start > stop) return true;
            if (depth >= 3) return false;
            foreach (var child in key.GetSubKeyNames())
            {
                using var subkey = key.OpenSubKey(child);
                if (subkey is not null && Scan(subkey, depth + 1)) return true;
            }
        }
        catch { }
        return false;
    }
}
