using System.Net.NetworkInformation;
using System.Net.Sockets;
using BitchManager.Models;

namespace BitchManager.Engine;

/// <summary>Protocol Terminal helpers (Swift getLocalNetworkInterfaces()).</summary>
public sealed partial class BitchBoyEngine
{
    /// <summary>
    /// The host's up IPv4 interfaces with friendly names (Swift getLocalNetworkInterfaces, which walks getifaddrs).
    /// Windows names: "Wi-Fi (name)" for wireless adapters, "Ethernet (name)" for wired, "Loopback (lo0)" for loopback.
    /// </summary>
    public static List<NetworkInterfaceInfo> GetLocalNetworkInterfaces()
    {
        var list = new List<NetworkInterfaceInfo>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                IPInterfaceProperties props;
                try { props = ni.GetIPProperties(); }
                catch { continue; }
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var ip = ua.Address.ToString();
                    var isLo = ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ip == "127.0.0.1";
                    string friendly;
                    if (isLo) friendly = "Loopback (lo0)";
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) friendly = $"Wi-Fi ({ni.Name})";
                    else if (ni.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
                             or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.Ethernet3Megabit)
                        friendly = $"Ethernet ({ni.Name})";
                    else friendly = $"Interface ({ni.Name})";
                    list.Add(new NetworkInterfaceInfo(friendly, ip, isLo));
                }
            }
        }
        catch
        {
            // fall through to the loopback fallback
        }
        if (list.Count == 0) list.Add(new NetworkInterfaceInfo("Loopback (lo0)", "127.0.0.1", true));
        return list;
    }
}
