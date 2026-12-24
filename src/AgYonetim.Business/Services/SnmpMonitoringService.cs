using System.Collections.Concurrent;
using AgYonetim.Business.Security;
using AgYonetim.Business.Snmp;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Services;

/// <summary>
/// SNMP açık cihazlardan port durumu, CPU ve bant genişliği okur, özetini geçmişe kaydeder.
/// Port hızı iki okuma arasındaki sayaç farkıyla bulunduğundan ilk okumada boş gelir.
/// </summary>
public class SnmpMonitoringService(ISnmpClient client, SnmpLogRepository logs, UserSession session)
{
    private readonly ConcurrentDictionary<int, SnmpReading> _lastReadings = new();

    public async Task<SnmpReading> ReadAsync(Device device, CancellationToken ct = default)
    {
        session.Demand(Permission.RunMonitoring);
        if (!device.SnmpEnabled || string.IsNullOrWhiteSpace(device.SnmpCommunity))
            throw new BusinessException($"{device.Name} için SNMP izleme açık değil. Cihazı düzenleyip SNMP bölümünü doldurun.");
        return await PollAsync(device, ct);
    }

    /// <summary>Yetki denetimi olmadan okur; toplu izleme (yetkisi zaten denetlenmiş) kullanır.</summary>
    internal Task<SnmpReading> PollAsync(Device device, CancellationToken ct) => Task.Run(() =>
    {
        var reading = client.Read(device.IpAddress, device.SnmpPort, device.SnmpCommunity!);
        if (_lastReadings.TryGetValue(device.Id, out var previous))
            reading.ComputeRates(previous);
        _lastReadings[device.Id] = reading;

        var busiest = reading.BusiestInterface;
        logs.Add(new SnmpLog
        {
            DeviceId = device.Id, CheckedAt = DateTime.Now, CpuPercent = reading.CpuPercent,
            InMbps = busiest?.InMbps, OutMbps = busiest?.OutMbps
        });
        return reading;
    }, ct);

    public List<SnmpLog> GetHistory(int deviceId, int count = 100)
    {
        session.Demand(Permission.ViewInventory);
        return logs.GetForDevice(deviceId, count);
    }

    internal void DeleteOlderThan(DateTime threshold) => logs.DeleteOlderThan(threshold);
}
