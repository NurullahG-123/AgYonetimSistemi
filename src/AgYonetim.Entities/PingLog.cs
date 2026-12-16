namespace AgYonetim.Entities;

/// <summary>Bir cihaza yapılan tek bir erişilebilirlik kontrolünün sonucu.</summary>
public class PingLog : BaseEntity
{
    public int DeviceId { get; set; }
    public Device? Device { get; set; }

    public DateTime CheckedAt { get; set; } = DateTime.Now;
    public bool Success { get; set; }
    public long? RoundtripMs { get; set; }
}
