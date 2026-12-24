namespace AgYonetim.Business.Snmp;

/// <summary>Cihazın SNMP "system" grubundaki kimlik bilgileri.</summary>
public record SnmpSystemInfo(string Name, string Description, TimeSpan? Uptime);

/// <summary>Bir ağ arayüzünün (port) SNMP ile okunan durumu ve trafik hızı.</summary>
public class SnmpInterface
{
    public int Index { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Alias { get; init; }
    public bool IsAdminUp { get; init; }
    public bool IsUp { get; init; }
    public double SpeedMbps { get; init; }

    public ulong? InOctets { get; init; }
    public ulong? OutOctets { get; init; }
    /// <summary>Sayaçlar 64 bit mi? 32 bit sayaçlar hızlı bağlantılarda sık sık başa döner.</summary>
    public bool Is64Bit { get; init; }

    public double? InMbps { get; private set; }
    public double? OutMbps { get; private set; }

    public string State => !IsAdminUp ? "Kapatılmış" : IsUp ? "Bağlı" : "Bağlı değil";

    /// <summary>Bağlantı hızına göre doluluk (tam çift yönlü: yoğun olan yön esas alınır).</summary>
    public double? UtilizationPercent =>
        SpeedMbps > 0 && InMbps is { } i && OutMbps is { } o ? Math.Min(100, Math.Max(i, o) / SpeedMbps * 100) : null;

    /// <summary>Önceki okumayla arasındaki sayaç farkından hızı hesaplar.</summary>
    internal void ComputeRates(SnmpInterface previous, double seconds)
    {
        if (seconds <= 0 || previous.Is64Bit != Is64Bit) return;
        InMbps = Rate(previous.InOctets, InOctets, seconds);
        OutMbps = Rate(previous.OutOctets, OutOctets, seconds);
    }

    private double? Rate(ulong? before, ulong? now, double seconds)
    {
        if (before is not { } b || now is not { } n) return null;
        if (n < b)
        {
            if (Is64Bit) return null; // 64 bit sayaç başa dönmez; sayaç sıfırlanmıştır.
            n += 1UL << 32;
        }
        return (n - b) * 8 / seconds / 1_000_000;
    }
}

/// <summary>Tek bir SNMP okumasının tüm sonucu.</summary>
public record SnmpReading(SnmpSystemInfo System, double? CpuPercent, IReadOnlyList<SnmpInterface> Interfaces, DateTime ReadAt)
{
    public SnmpInterface? BusiestInterface => Interfaces
        .Where(i => i.InMbps.HasValue && i.OutMbps.HasValue).MaxBy(i => i.InMbps + i.OutMbps);

    /// <summary>Port hızlarını önceki okumaya göre doldurur. Cihaz yeniden başlamışsa sayaçlar sıfırlandığı için hesaplanmaz.</summary>
    internal void ComputeRates(SnmpReading previous)
    {
        if (System.Uptime < previous.System.Uptime) return;
        var seconds = (ReadAt - previous.ReadAt).TotalSeconds;
        var old = previous.Interfaces.ToDictionary(i => i.Index);
        foreach (var item in Interfaces)
            if (old.TryGetValue(item.Index, out var before))
                item.ComputeRates(before, seconds);
    }
}
