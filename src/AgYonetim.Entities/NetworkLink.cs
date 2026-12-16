namespace AgYonetim.Entities;

/// <summary>İki cihaz arasındaki fiziksel/mantıksal bağlantı (topoloji).</summary>
public class NetworkLink : BaseEntity
{
    public int SourceDeviceId { get; set; }
    public Device? SourceDevice { get; set; }

    public int TargetDeviceId { get; set; }
    public Device? TargetDevice { get; set; }

    public LinkType LinkType { get; set; } = LinkType.Ethernet;
    public int BandwidthMbps { get; set; } = 1000;
    public string? Description { get; set; }

    public string SourceName => SourceDevice?.Name ?? string.Empty;
    public string TargetName => TargetDevice?.Name ?? string.Empty;

    public override string ToString() => $"{SourceName} ⇄ {TargetName} ({LinkType}, {BandwidthMbps} Mbps)";
}
