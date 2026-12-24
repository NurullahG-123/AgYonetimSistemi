namespace AgYonetim.Entities;

/// <summary>Bir cihazdan SNMP ile okunan CPU ve trafik özetinin zaman damgalı kaydı.</summary>
public class SnmpLog : BaseEntity
{
    public int DeviceId { get; set; }
    public Device? Device { get; set; }

    public DateTime CheckedAt { get; set; } = DateTime.Now;
    public double? CpuPercent { get; set; }

    /// <summary>En yoğun portun gelen/giden trafiği. İlk okumada hız hesaplanamadığı için boştur.</summary>
    public double? InMbps { get; set; }
    public double? OutMbps { get; set; }
}
