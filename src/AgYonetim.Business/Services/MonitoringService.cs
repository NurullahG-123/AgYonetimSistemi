using System.Net.NetworkInformation;
using AgYonetim.Business.Security;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Services;

public record PingResult(Device Device, bool Success, long? RoundtripMs, DeviceStatus OldStatus)
{
    public bool StatusChanged => OldStatus != Device.Status;
}

/// <summary>
/// Cihazlara ICMP ping atarak durumlarını günceller, sonuçları kaydeder ve
/// çevrimdışı olan cihazlar için otomatik olay açar.
/// </summary>
public class MonitoringService
{
    private const int MaxParallelPings = 16;

    private readonly DeviceRepository _devices;
    private readonly PingLogRepository _pingLogs;
    private readonly IncidentService _incidents;
    private readonly SnmpMonitoringService _snmp;
    private readonly UserSession _session;
    private readonly int _timeoutMs;

    public MonitoringService(DeviceRepository devices, PingLogRepository pingLogs, IncidentService incidents,
        SnmpMonitoringService snmp, UserSession session, int timeoutMs)
    {
        _devices = devices;
        _pingLogs = pingLogs;
        _incidents = incidents;
        _snmp = snmp;
        _session = session;
        _timeoutMs = timeoutMs;
    }

    /// <summary>Bir cihazın durumu değiştiğinde tetiklenir.</summary>
    public event EventHandler<PingResult>? DeviceStatusChanged;

    public async Task<PingResult> CheckDeviceAsync(Device device, CancellationToken ct = default)
    {
        _session.Demand(Permission.RunMonitoring);
        return await CheckCoreAsync(device, ct);
    }

    private async Task<PingResult> CheckCoreAsync(Device device, CancellationToken ct)
    {
        var oldStatus = device.Status;
        var (success, rtt) = await PingAsync(device.IpAddress, ct);
        var now = DateTime.Now;

        device.ApplyPingResult(success, rtt, now);
        await Task.Run(() =>
        {
            _devices.UpdateStatus(device);
            _pingLogs.Add(new PingLog { DeviceId = device.Id, CheckedAt = now, Success = success, RoundtripMs = rtt });
            if (oldStatus != DeviceStatus.Cevrimdisi && device.Status == DeviceStatus.Cevrimdisi)
                OpenOutageIncident(device);
        }, ct);

        if (success && device.SnmpEnabled)
        {
            try { await _snmp.PollAsync(device, ct); }
            catch (BusinessException) { /* SNMP yanıtı yoksa ping sonucu yine geçerlidir; hata SNMP ekranında gösterilir. */ }
        }

        var result = new PingResult(device, success, rtt, oldStatus);
        if (result.StatusChanged)
            DeviceStatusChanged?.Invoke(this, result);
        return result;
    }

    public async Task<List<PingResult>> CheckAllAsync(CancellationToken ct = default)
    {
        _session.Demand(Permission.RunMonitoring);
        var devices = await Task.Run(() => _devices.GetAll(), ct);
        using var throttle = new SemaphoreSlim(MaxParallelPings);

        var tasks = devices.Select(async d =>
        {
            await throttle.WaitAsync(ct);
            try { return await CheckCoreAsync(d, ct); }
            finally { throttle.Release(); }
        });

        var results = (await Task.WhenAll(tasks)).ToList();
        // 7 günden eski ölçümleri temizle ki tablo sınırsız büyümesin.
        await Task.Run(() =>
        {
            var threshold = DateTime.Now.AddDays(-7);
            _pingLogs.DeleteOlderThan(threshold);
            _snmp.DeleteOlderThan(threshold);
        }, ct);
        return results;
    }

    public List<PingLog> GetHistory(int deviceId, int count = 50)
    {
        _session.Demand(Permission.ViewInventory);
        return _pingLogs.GetForDevice(deviceId, count);
    }

    private async Task<(bool Success, long? Rtt)> PingAsync(string ip, CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(System.Net.IPAddress.Parse(ip), TimeSpan.FromMilliseconds(_timeoutMs), cancellationToken: ct);
            return reply.Status == IPStatus.Success ? (true, reply.RoundtripTime) : (false, null);
        }
        catch (PingException)
        {
            return (false, null);
        }
    }

    private void OpenOutageIncident(Device device)
    {
        if (_incidents.HasOpenAutomaticIncident(device.Id))
            return;

        _incidents.SaveAsSystem(new Incident
        {
            DeviceId = device.Id,
            Title = $"{device.Name} erişilemiyor",
            Description = $"{device.DeviceType} türündeki {device.Name} ({device.IpAddress}) cihazı ping isteklerine yanıt vermiyor. " +
                          $"Son görülme: {device.LastSeenAt?.ToString("g") ?? "hiç"}.",
            Severity = device.OutageSeverity,
            IsAutomatic = true,
            OpenedAt = DateTime.Now
        });
    }
}
