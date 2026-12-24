using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using AgYonetim.Business.Security;
using AgYonetim.Business.Snmp;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Services;

/// <summary>Taramada bulunan cihaz. Ad ve tür tahmindir; envantere eklemeden önce kullanıcı değiştirebilir.</summary>
public class ScanResult
{
    public bool Selected { get; set; }
    public string IpAddress { get; init; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "Sunucu";
    public string? MacAddress { get; init; }
    public long RoundtripMs { get; init; }
    public string? Description { get; init; }
    public bool SnmpResponded { get; init; }

    /// <summary>Bu IP zaten kayıtlıysa envanterdeki cihazın adı.</summary>
    public string? ExistingName { get; set; }
    public bool IsNew => ExistingName == null;
    public string State => IsNew ? "Yeni" : $"Kayıtlı: {ExistingName}";
}

/// <summary>Envanterdeki bir alt ağı ping ile tarar, bulunan cihazları envantere ekler.</summary>
public class NetworkScanService(DeviceService devices, IRepository<Device> deviceRepository, ISnmpClient snmp,
    SecurityContext security, int pingTimeoutMs)
{
    /// <summary>En fazla /22 (1022 adres) taranır; daha büyüğü çok uzun sürer ve ağı gereksiz yorar.</summary>
    public const int MinPrefixLength = 22;
    private const int MaxParallel = 64;

    /// <summary>Alt ağdaki kullanılabilir adresler (ağ ve yayın adresleri hariç).</summary>
    public static List<string> HostAddresses(string networkAddress, int prefixLength)
    {
        if (prefixLength < MinPrefixLength)
            throw new BusinessException($"En fazla /{MinPrefixLength} büyüklüğünde bir alt ağ taranabilir. Daha küçük bir alt ağ tanımlayın.");
        uint first = IpHelper.ToUInt32(networkAddress) & IpHelper.MaskFromPrefix(prefixLength);
        uint last = first | ~IpHelper.MaskFromPrefix(prefixLength);
        if (prefixLength < 31) { first++; last--; }
        var list = new List<string>();
        for (ulong ip = first; ip <= last; ip++)
            list.Add($"{ip >> 24 & 255}.{ip >> 16 & 255}.{ip >> 8 & 255}.{ip & 255}");
        return list;
    }

    /// <param name="community">Doluysa yanıt veren cihazlara SNMP ile adı ve modeli de sorulur.</param>
    /// <param name="progress">Kontrol edilen adres sayısı.</param>
    public async Task<List<ScanResult>> ScanAsync(Subnet subnet, string? community = null,
        IProgress<int>? progress = null, CancellationToken ct = default)
    {
        security.Session.Demand(Permission.RunMonitoring);
        var addresses = HostAddresses(subnet.NetworkAddress, subnet.PrefixLength);
        community = string.IsNullOrWhiteSpace(community) ? null : community.Trim();
        security.Audit.Log("Ağ taraması", $"{subnet.Name} ({subnet.Cidr})");

        var known = await Task.Run(() => deviceRepository.GetAll().ToDictionary(d => d.IpAddress, d => d.Name), ct);
        using var throttle = new SemaphoreSlim(MaxParallel);
        int done = 0;
        var tasks = addresses.Select(async ip =>
        {
            await throttle.WaitAsync(ct);
            try { return await ProbeAsync(ip, subnet, community, known, ct); }
            finally
            {
                throttle.Release();
                progress?.Report(Interlocked.Increment(ref done));
            }
        }).ToList();
        return (await Task.WhenAll(tasks)).OfType<ScanResult>().ToList();
    }

    private async Task<ScanResult?> ProbeAsync(string ip, Subnet subnet, string? community,
        Dictionary<string, string> known, CancellationToken ct)
    {
        long rtt;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(IPAddress.Parse(ip), TimeSpan.FromMilliseconds(pingTimeoutMs), cancellationToken: ct);
            if (reply.Status != IPStatus.Success) return null;
            rtt = reply.RoundtripTime;
        }
        catch (PingException)
        {
            return null;
        }

        var hostName = GetHostNameAsync(ip, ct);
        var mac = Task.Run(() => GetMac(ip), ct);
        var system = Task.Run(() =>
        {
            if (community == null) return null;
            try { return snmp.GetSystem(ip, 161, community); }
            catch (BusinessException) { return null; } // SNMP kapalı; ping yanıtı yeterli.
        }, ct);
        await Task.WhenAll(hostName, mac, system);

        var info = system.Result;
        var existing = known.GetValueOrDefault(ip);
        return new ScanResult
        {
            IpAddress = ip,
            Name = Shorten(FirstFilled(info?.Name, hostName.Result, $"Cihaz {ip}"), 100),
            DeviceType = GuessType(info?.Description, ip == subnet.Gateway),
            MacAddress = mac.Result,
            RoundtripMs = rtt,
            Description = info?.Description,
            SnmpResponded = info != null,
            ExistingName = existing,
            Selected = existing == null
        };
    }

    /// <summary>Seçili yeni cihazları ekler. Hatalı olanlar diğerlerini engellemez; mesajları döner.</summary>
    public (int Added, List<string> Errors) AddToInventory(IEnumerable<ScanResult> results, Subnet subnet, int locationId, string? community)
    {
        security.Session.Demand(Permission.EditInventory);
        int added = 0;
        var errors = new List<string>();
        foreach (var result in results.Where(r => r.Selected && r.IsNew))
        {
            var device = DeviceService.Create(result.DeviceType);
            device.Name = result.Name;
            device.IpAddress = result.IpAddress;
            device.MacAddress = result.MacAddress;
            device.LocationId = locationId;
            device.SubnetId = subnet.Id;
            device.Notes = result.Description is { } text ? Shorten(text, 1000) : null;
            device.SnmpEnabled = result.SnmpResponded;
            device.SnmpCommunity = result.SnmpResponded ? community : null;
            device.ApplyPingResult(true, result.RoundtripMs, DateTime.Now);
            try
            {
                devices.Save(device);
                result.ExistingName = device.Name;
                result.Selected = false;
                added++;
            }
            catch (ValidationException ex) { errors.Add($"{result.IpAddress}: {string.Join(" ", ex.Errors)}"); }
            catch (BusinessException ex) { errors.Add($"{result.IpAddress}: {ex.Message}"); }
        }
        return (added, errors);
    }

    /// <summary>SNMP açıklamasındaki anahtar kelimelerden türü tahmin eder; bilgi yoksa ağ geçidi Router, diğerleri Sunucu sayılır.</summary>
    internal static string GuessType(string? description, bool isGateway)
    {
        bool Has(params string[] words) =>
            description != null && words.Any(w => description.Contains(w, StringComparison.OrdinalIgnoreCase));

        if (Has("firewall", "fortigate", "sophos", "pfsense", "opnsense", "palo alto")) return "Firewall";
        if (Has("access point", "unifi", "aironet", "wireless")) return "Erişim Noktası";
        if (Has("switch", "catalyst", "procurve")) return "Switch";
        if (Has("router", "routeros", "mikrotik")) return "Router";
        return isGateway ? "Router" : "Sunucu";
    }

    private static async Task<string?> GetHostNameAsync(string ip, CancellationToken ct)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(ip, ct).WaitAsync(TimeSpan.FromSeconds(3), ct);
            return entry.HostName == ip ? null : entry.HostName;
        }
        catch (Exception ex) when (ex is SocketException or System.TimeoutException)
        {
            return null;
        }
    }

    private static string FirstFilled(params string?[] values) => values.First(v => !string.IsNullOrWhiteSpace(v))!;
    private static string Shorten(string value, int max) => value.Length <= max ? value : value[..max];

    /// <summary>MAC adresini ARP ile bulur; yalnızca bu bilgisayarla aynı yerel ağdaki cihazlarda sonuç verir.</summary>
    private static string? GetMac(string ip)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var buffer = new byte[6];
        int length = buffer.Length;
        int target = BitConverter.ToInt32(IPAddress.Parse(ip).GetAddressBytes());
        if (SendARP(target, 0, buffer, ref length) != 0 || length != 6 || buffer.All(b => b == 0)) return null;
        return string.Join(':', buffer.Select(b => b.ToString("X2")));
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(int destinationIp, int sourceIp, byte[] macAddress, ref int macLength);
}
