using AgYonetim.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.DataAccess;

/// <summary>Cihazları konum ve alt ağ bilgileriyle birlikte getirir.</summary>
public class DeviceRepository : Repository<Device>
{
    public DeviceRepository(IDbContextFactory factory) : base(factory) { }

    protected override IQueryable<Device> Query(AgYonetimContext context) =>
        context.Devices.AsNoTracking().Include(d => d.Location).Include(d => d.Subnet);

    /// <summary>Yalnızca izleme alanlarını günceller; kullanıcının diğer düzenlemelerini ezmez.</summary>
    public void UpdateStatus(Device device)
    {
        using var context = ContextFactory.Create();
        context.Devices.Where(d => d.Id == device.Id).ExecuteUpdate(s => s
            .SetProperty(d => d.Status, device.Status)
            .SetProperty(d => d.LastSeenAt, device.LastSeenAt)
            .SetProperty(d => d.LastCheckedAt, device.LastCheckedAt)
            .SetProperty(d => d.LastLatencyMs, device.LastLatencyMs));
    }

    /// <summary>Yalnızca haritadaki konumu günceller.</summary>
    public void UpdateMapPosition(int deviceId, double x, double y)
    {
        using var context = ContextFactory.Create();
        context.Devices.Where(d => d.Id == deviceId).ExecuteUpdate(s => s
            .SetProperty(d => d.MapX, x).SetProperty(d => d.MapY, y));
    }

    /// <summary>Elle verilen tüm konumları siler; harita otomatik yerleşime döner.</summary>
    public void ResetMapPositions()
    {
        using var context = ContextFactory.Create();
        context.Devices.ExecuteUpdate(s => s
            .SetProperty(d => d.MapX, (double?)null).SetProperty(d => d.MapY, (double?)null));
    }

    /// <summary>Cihaza bağlı tüm bağlantıları silip cihazı siler (tek işlemde).</summary>
    public override void Delete(Device entity)
    {
        using var context = ContextFactory.Create();
        using var tx = context.Database.BeginTransaction();
        context.NetworkLinks
            .Where(l => l.SourceDeviceId == entity.Id || l.TargetDeviceId == entity.Id)
            .ExecuteDelete();
        context.Devices.Where(d => d.Id == entity.Id).ExecuteDelete();
        tx.Commit();
    }
}

public class NetworkLinkRepository : Repository<NetworkLink>
{
    public NetworkLinkRepository(IDbContextFactory factory) : base(factory) { }

    protected override IQueryable<NetworkLink> Query(AgYonetimContext context) =>
        context.NetworkLinks.AsNoTracking().Include(l => l.SourceDevice).Include(l => l.TargetDevice);
}

public class IncidentRepository : Repository<Incident>
{
    public IncidentRepository(IDbContextFactory factory) : base(factory) { }

    protected override IQueryable<Incident> Query(AgYonetimContext context) =>
        context.Incidents.AsNoTracking().Include(i => i.Device);

    public override List<Incident> GetAll()
    {
        using var context = ContextFactory.Create();
        return Query(context).OrderByDescending(i => i.OpenedAt).ToList();
    }
}

public class PingLogRepository : Repository<PingLog>
{
    public PingLogRepository(IDbContextFactory factory) : base(factory) { }

    protected override IQueryable<PingLog> Query(AgYonetimContext context) =>
        context.PingLogs.AsNoTracking().Include(p => p.Device);

    public List<PingLog> GetForDevice(int deviceId, int count)
    {
        using var context = ContextFactory.Create();
        return context.PingLogs.AsNoTracking()
            .Where(p => p.DeviceId == deviceId)
            .OrderByDescending(p => p.CheckedAt).Take(count)
            .OrderBy(p => p.CheckedAt).ToList();
    }

    /// <summary>Belirtilen tarihten eski kayıtları temizler; silinen satır sayısını döner.</summary>
    public int DeleteOlderThan(DateTime threshold)
    {
        using var context = ContextFactory.Create();
        return context.PingLogs.Where(p => p.CheckedAt < threshold).ExecuteDelete();
    }
}

public class SnmpLogRepository : Repository<SnmpLog>
{
    public SnmpLogRepository(IDbContextFactory factory) : base(factory) { }

    public List<SnmpLog> GetForDevice(int deviceId, int count)
    {
        using var context = ContextFactory.Create();
        return context.SnmpLogs.AsNoTracking()
            .Where(p => p.DeviceId == deviceId)
            .OrderByDescending(p => p.CheckedAt).Take(count)
            .OrderBy(p => p.CheckedAt).ToList();
    }

    public int DeleteOlderThan(DateTime threshold)
    {
        using var context = ContextFactory.Create();
        return context.SnmpLogs.Where(p => p.CheckedAt < threshold).ExecuteDelete();
    }
}

public class UserRepository : Repository<AppUser>
{
    public UserRepository(IDbContextFactory factory) : base(factory) { }

    /// <summary>Kullanıcı adı büyük/küçük harf duyarsız aranır (SQL Server varsayılan harmanlaması).</summary>
    public AppUser? FindByUsername(string username)
    {
        using var context = ContextFactory.Create();
        return context.Users.AsNoTracking().FirstOrDefault(u => u.Username == username);
    }

    /// <summary>Yalnızca giriş/kilit alanlarını günceller.</summary>
    public void UpdateLoginState(AppUser user)
    {
        using var context = ContextFactory.Create();
        context.Users.Where(u => u.Id == user.Id).ExecuteUpdate(s => s
            .SetProperty(u => u.FailedLoginCount, user.FailedLoginCount)
            .SetProperty(u => u.LockoutEnd, user.LockoutEnd)
            .SetProperty(u => u.LastLoginAt, user.LastLoginAt));
    }

    public void UpdatePasswordHash(int userId, string hash)
    {
        using var context = ContextFactory.Create();
        context.Users.Where(u => u.Id == userId).ExecuteUpdate(s => s.SetProperty(u => u.PasswordHash, hash));
    }
}

public class AuditLogRepository : Repository<AuditLog>
{
    public AuditLogRepository(IDbContextFactory factory) : base(factory) { }

    public List<AuditLog> GetRecent(int count)
    {
        using var context = ContextFactory.Create();
        return context.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Take(count).ToList();
    }
}
