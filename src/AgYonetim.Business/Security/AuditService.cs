using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Security;

/// <summary>Denetim kaydı: giriş denemeleri ve kayıt değişiklikleri buraya yazılır.</summary>
public class AuditService
{
    private readonly AuditLogRepository _repository;
    private readonly UserSession _session;

    public AuditService(AuditLogRepository repository, UserSession session)
    {
        _repository = repository;
        _session = session;
    }

    /// <summary>Kayıt ekler. Denetim kaydı yazılamazsa asıl işlem başarısız sayılmaz.</summary>
    public void Log(string action, string? details = null, string? username = null)
    {
        try
        {
            _repository.Add(new AuditLog
            {
                Username = Truncate(username ?? _session.Username, 50)!,
                Action = Truncate(action, 60)!,
                Details = Truncate(details, 500),
                CreatedAt = DateTime.Now
            });
        }
        catch (Exception)
        {
            // Denetim kaydı yardımcı bir özelliktir; veritabanı hatası kullanıcının işlemini engellememeli.
        }
    }

    public List<AuditLog> GetRecent(int count = 500)
    {
        _session.Demand(Permission.ViewAuditLog);
        return _repository.GetRecent(count);
    }

    private static string? Truncate(string? value, int max) =>
        value == null || value.Length <= max ? value : value[..(max - 1)] + "…";
}
