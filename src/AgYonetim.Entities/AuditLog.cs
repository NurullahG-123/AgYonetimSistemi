namespace AgYonetim.Entities;

/// <summary>Kim, ne zaman, ne yaptı: giriş denemeleri ve kayıt değişiklikleri için denetim izi.</summary>
public class AuditLog : BaseEntity
{
    public string Username { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? Details { get; set; }
}
