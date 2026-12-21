using AgYonetim.Business.Security;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Services;

public record DashboardStats(
    int TotalDevices,
    int OnlineDevices,
    int OfflineDevices,
    int OpenIncidents,
    double? AverageLatencyMs,
    Dictionary<DeviceStatus, int> ByStatus,
    Dictionary<string, int> ByType,
    Dictionary<IncidentSeverity, int> OpenIncidentsBySeverity,
    Dictionary<string, int> ByLocation);

/// <summary>Panodaki istatistikleri LINQ gruplamalarıyla hesaplar.</summary>
public class DashboardService
{
    private readonly IRepository<Device> _devices;
    private readonly IRepository<Incident> _incidents;
    private readonly UserSession _session;

    public DashboardService(IRepository<Device> devices, IRepository<Incident> incidents, UserSession session)
    {
        _devices = devices;
        _incidents = incidents;
        _session = session;
    }

    /// <summary>Yalnızca toplu sayılar döner; tek tek cihaz bilgisi (IP, MAC vb.) içermez.</summary>
    public DashboardStats GetStats()
    {
        _session.Demand(Permission.ViewDashboard);
        var devices = _devices.GetAll();
        var openIncidents = _incidents.Find(i => i.Status != IncidentStatus.Cozuldu);
        var latencies = devices.Where(d => d.LastLatencyMs.HasValue).Select(d => (double)d.LastLatencyMs!.Value).ToList();

        return new DashboardStats(
            TotalDevices: devices.Count,
            OnlineDevices: devices.Count(d => d.Status == DeviceStatus.Cevrimici),
            OfflineDevices: devices.Count(d => d.Status == DeviceStatus.Cevrimdisi),
            OpenIncidents: openIncidents.Count,
            AverageLatencyMs: latencies.Count > 0 ? Math.Round(latencies.Average(), 1) : null,
            ByStatus: devices.GroupBy(d => d.Status).ToDictionary(g => g.Key, g => g.Count()),
            ByType: devices.GroupBy(d => d.DeviceType).ToDictionary(g => g.Key, g => g.Count()),
            OpenIncidentsBySeverity: openIncidents.GroupBy(i => i.Severity).ToDictionary(g => g.Key, g => g.Count()),
            ByLocation: devices.GroupBy(d => d.LocationName).ToDictionary(g => g.Key, g => g.Count()));
    }
}
