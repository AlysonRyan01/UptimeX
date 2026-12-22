using System.Net;
using System.Net.Sockets;

namespace UptimeX.Infrastructure.Monitoring;

/// <summary>Classifica endereços IP que o monitoramento nunca pode conectar (proteção SSRF).</summary>
public static class DestinationGuard
{
    public static bool IsBlocked(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsBlockedV4(address.GetAddressBytes()),
            AddressFamily.InterNetworkV6 => IsBlockedV6(address),
            _ => true
        };
    }

    private static bool IsBlockedV4(byte[] b) =>
        b[0] == 0                                          // 0.0.0.0/8 (não especificado)
        || b[0] == 10                                      // privado
        || b[0] == 127                                     // loopback
        || (b[0] == 100 && b[1] is >= 64 and <= 127)       // CGNAT 100.64/10
        || (b[0] == 169 && b[1] == 254)                    // link-local e metadados de nuvem
        || (b[0] == 172 && b[1] is >= 16 and <= 31)        // privado
        || (b[0] == 192 && b[1] == 0 && b[2] == 0)         // 192.0.0.0/24
        || (b[0] == 192 && b[1] == 0 && b[2] == 2)         // documentação
        || (b[0] == 192 && b[1] == 168)                    // privado
        || (b[0] == 198 && b[1] is 18 or 19)               // benchmark
        || (b[0] == 198 && b[1] == 51 && b[2] == 100)      // documentação
        || (b[0] == 203 && b[1] == 0 && b[2] == 113)       // documentação
        || b[0] >= 224;                                    // multicast, reservado e broadcast

    private static bool IsBlockedV6(IPAddress address)
    {
        if (address.Equals(IPAddress.IPv6None) || address.Equals(IPAddress.IPv6Loopback)
            || address.IsIPv6Multicast || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal)
        {
            return true;
        }

        var b = address.GetAddressBytes();
        if ((b[0] & 0xFE) == 0xFC)
        {
            return true; // unique-local fc00::/7
        }

        // 2001:db8::/32 (documentação)
        if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8)
        {
            return true;
        }

        // NAT64 64:ff9b::/96 embute IPv4: valida o endereço embutido.
        if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xFF && b[3] == 0x9B && b[4..12].All(x => x == 0))
        {
            return IsBlockedV4([b[12], b[13], b[14], b[15]]);
        }

        return false;
    }
}
