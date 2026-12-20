using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace AgYonetim.Business;

/// <summary>IPv4 / MAC adresi doğrulama ve alt ağ hesaplamaları.</summary>
public static partial class IpHelper
{
    [GeneratedRegex(@"^([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}$")]
    private static partial Regex MacRegex();

    public static bool IsValidIPv4(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var parts = value.Split('.');
        if (parts.Length != 4) return false;
        // IPAddress.TryParse "1" gibi kısa biçimleri de kabul ettiği için 4 parçayı ayrıca kontrol ediyoruz.
        return parts.All(p => p.Length is > 0 and <= 3 && p.All(char.IsDigit) && int.Parse(p) <= 255)
               && IPAddress.TryParse(value, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork;
    }

    public static bool IsValidMac(string? value) => !string.IsNullOrWhiteSpace(value) && MacRegex().IsMatch(value);

    public static uint ToUInt32(string ip)
    {
        var bytes = IPAddress.Parse(ip).GetAddressBytes();
        return (uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]);
    }

    public static uint MaskFromPrefix(int prefixLength) =>
        prefixLength == 0 ? 0u : uint.MaxValue << (32 - prefixLength);

    /// <summary>Verilen adres, ağ adresinin kendisi mi (host bitleri sıfır mı)?</summary>
    public static bool IsNetworkAddress(string ip, int prefixLength) =>
        (ToUInt32(ip) & ~MaskFromPrefix(prefixLength)) == 0;

    public static bool IsInSubnet(string ip, string networkAddress, int prefixLength)
    {
        var mask = MaskFromPrefix(prefixLength);
        return (ToUInt32(ip) & mask) == (ToUInt32(networkAddress) & mask);
    }

    public static string NormalizeMac(string mac) => mac.Replace('-', ':').ToUpperInvariant();
}
