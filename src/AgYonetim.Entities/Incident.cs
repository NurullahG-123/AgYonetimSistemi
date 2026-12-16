namespace AgYonetim.Entities;

/// <summary>Bir cihazla ilgili arıza / olay kaydı.</summary>
public class Incident : BaseEntity
{
    public int DeviceId { get; set; }
    public Device? Device { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    public IncidentSeverity Severity { get; set; } = IncidentSeverity.Orta;
    public IncidentStatus Status { get; set; } = IncidentStatus.Acik;

    public DateTime OpenedAt { get; set; } = DateTime.Now;
    public DateTime? ResolvedAt { get; set; }

    /// <summary>İzleme servisi tarafından otomatik açıldı mı?</summary>
    public bool IsAutomatic { get; set; }

    /// <summary>Yapay zekanın ürettiği çözüm önerisi.</summary>
    public string? AiSuggestion { get; set; }

    public bool IsOpen => Status != IncidentStatus.Cozuldu;
    public string DeviceName => Device?.Name ?? string.Empty;

    public TimeSpan Duration => (ResolvedAt ?? DateTime.Now) - OpenedAt;

    public void Resolve()
    {
        if (!IsOpen)
            throw new InvalidOperationException("Olay zaten çözülmüş.");
        Status = IncidentStatus.Cozuldu;
        ResolvedAt = DateTime.Now;
    }
}
