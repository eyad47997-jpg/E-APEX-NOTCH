using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace E.DynamicIsland;

public sealed record LanEndpoint(IPAddress Address, IPAddress Mask)
{
    public string Url => $"http://{Address}:8765";

    public bool Allows(IPAddress? remote)
    {
        if (remote is null) return false;
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        if (IPAddress.IsLoopback(remote)) return true;
        var local = Address.GetAddressBytes();
        var mask = Mask.GetAddressBytes();
        var peer = remote.GetAddressBytes();
        return peer.Length == 4 && mask.Length == 4 && Enumerable.Range(0, 4).All(i => (local[i] & mask[i]) == (peer[i] & mask[i]));
    }

    public static LanEndpoint? Find()
    {
        try
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
                .OrderBy(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1);
            foreach (var network in interfaces)
                foreach (var address in network.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork || address.IPv4Mask is null) continue;
                    var bytes = address.Address.GetAddressBytes();
                    var privateAddress = bytes[0] == 10 || bytes[0] == 172 && bytes[1] is >= 16 and <= 31 || bytes[0] == 192 && bytes[1] == 168;
                    if (privateAddress) return new LanEndpoint(address.Address, address.IPv4Mask);
                }
        }
        catch (NetworkInformationException) { }
        return null;
    }
}
