namespace AgYonetim.Entities;

/// <summary>
/// Ağ cihazlarının soyut temel sınıfı. Router, Switch, Firewall, AccessPoint ve Server
/// bu sınıftan türer (kalıtım). Veritabanında tek tabloda (TPH) saklanır.
/// </summary>
public abstract class Device : BaseEntity, IMonitorable
{
    public string Name { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Notes { get; set; }

    public DeviceStatus Status { get; set; } = DeviceStatus.Bilinmiyor;
    public DateTime? LastSeenAt { get; set; }
    public DateTime? LastCheckedAt { get; set; }
    public long? LastLatencyMs { get; set; }

    /// <summary>Port, CPU ve trafik bilgisi SNMP v2c ile okunsun mu?</summary>
    public bool SnmpEnabled { get; set; }
    public string? SnmpCommunity { get; set; }
    public int SnmpPort { get; set; } = 161;

    /// <summary>Topoloji haritasında elle verilen konum; boşsa otomatik yerleştirilir.</summary>
    public double? MapX { get; set; }
    public double? MapY { get; set; }

    public int LocationId { get; set; }
    public Location? Location { get; set; }

    public int? SubnetId { get; set; }
    public Subnet? Subnet { get; set; }

    public ICollection<Incident> Incidents { get; set; } = new List<Incident>();
    public ICollection<PingLog> PingLogs { get; set; } = new List<PingLog>();

    /// <summary>Cihaz türünün kullanıcıya gösterilen adı (çok biçimlilik).</summary>
    public abstract string DeviceType { get; }

    /// <summary>Cihaz arızalandığında açılacak olayın varsayılan önem derecesi.</summary>
    public virtual IncidentSeverity OutageSeverity => IncidentSeverity.Orta;

    /// <summary>Türe özgü özellikleri özetleyen metin. Alt sınıflar genişletir.</summary>
    public virtual string GetDetails() => $"{Manufacturer} {Model}".Trim();

    /// <summary>Grid'de gösterim için kısa özet.</summary>
    public string Summary => GetDetails();

    public string LocationName => Location?.Name ?? string.Empty;
    public string SubnetName => Subnet?.Cidr ?? string.Empty;

    public void ApplyPingResult(bool success, long? roundtripMs, DateTime checkedAt)
    {
        LastCheckedAt = checkedAt;
        // Bakımdaki cihazın durumu izleme tarafından değiştirilmez.
        if (Status == DeviceStatus.Bakimda)
        {
            if (success) { LastSeenAt = checkedAt; LastLatencyMs = roundtripMs; }
            return;
        }

        if (success)
        {
            Status = DeviceStatus.Cevrimici;
            LastSeenAt = checkedAt;
            LastLatencyMs = roundtripMs;
        }
        else
        {
            Status = DeviceStatus.Cevrimdisi;
            LastLatencyMs = null;
        }
    }

    public override string ToString() => $"{Name} ({IpAddress})";
}

public class Router : Device
{
    public string? RoutingProtocol { get; set; }
    public int WanPortCount { get; set; } = 1;

    public override string DeviceType => "Router";
    public override IncidentSeverity OutageSeverity => IncidentSeverity.Kritik;

    public override string GetDetails() =>
        $"{base.GetDetails()} | Yönlendirme: {RoutingProtocol ?? "-"} | WAN: {WanPortCount}";
}

public class Switch : Device
{
    public int PortCount { get; set; } = 24;
    public bool IsManaged { get; set; } = true;
    public bool IsLayer3 { get; set; }

    public override string DeviceType => "Switch";
    public override IncidentSeverity OutageSeverity => IncidentSeverity.Yuksek;

    public override string GetDetails() =>
        $"{base.GetDetails()} | {PortCount} port | {(IsManaged ? "Yönetilebilir" : "Yönetilemez")}{(IsLayer3 ? " | L3" : "")}";
}

public class Firewall : Device
{
    public int PolicyCount { get; set; }
    public bool VpnEnabled { get; set; }

    public override string DeviceType => "Firewall";
    public override IncidentSeverity OutageSeverity => IncidentSeverity.Kritik;

    public override string GetDetails() =>
        $"{base.GetDetails()} | {PolicyCount} kural | VPN: {(VpnEnabled ? "Açık" : "Kapalı")}";
}

public class AccessPoint : Device
{
    public string? Ssid { get; set; }
    public WifiBand Band { get; set; } = WifiBand.CiftBant;
    public int MaxClients { get; set; } = 50;

    public override string DeviceType => "Erişim Noktası";

    public override string GetDetails() =>
        $"{base.GetDetails()} | SSID: {Ssid ?? "-"} | Bant: {Band} | Maks. istemci: {MaxClients}";
}

public class Server : Device
{
    public string? OperatingSystem { get; set; }
    public string? Role { get; set; }

    public override string DeviceType => "Sunucu";
    public override IncidentSeverity OutageSeverity => IncidentSeverity.Yuksek;

    public override string GetDetails() =>
        $"{base.GetDetails()} | {OperatingSystem ?? "-"} | Rol: {Role ?? "-"}";
}
