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

    public List<PingLog> GetRecent(int count)
    {
        using var context = ContextFactory.Create();
        return Query(context).OrderByDescending(p => p.CheckedAt).Take(count).ToList();
    }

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
