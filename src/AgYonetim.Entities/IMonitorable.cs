namespace AgYonetim.Entities;

/// <summary>
/// Ağ üzerinden izlenebilen (ping atılabilen) her nesnenin sözleşmesi.
/// </summary>
public interface IMonitorable
{
    string Name { get; }
    string IpAddress { get; }
    DeviceStatus Status { get; }

    /// <summary>Bir izleme sonucunu nesnenin durumuna uygular.</summary>
    void ApplyPingResult(bool success, long? roundtripMs, DateTime checkedAt);
}
