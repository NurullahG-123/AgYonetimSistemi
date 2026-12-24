using System.Net;
using System.Net.Sockets;
using System.Text;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;

namespace AgYonetim.Business.Snmp;

/// <summary>SNMP okuma sözleşmesi (testlerde sahte cihazla değiştirilebilir).</summary>
public interface ISnmpClient
{
    /// <summary>Yalnızca kimlik bilgilerini okur (hızlı; ağ taramasında kullanılır).</summary>
    SnmpSystemInfo GetSystem(string ip, int port, string community);

    /// <summary>Kimlik, CPU ve tüm portları okur.</summary>
    SnmpReading Read(string ip, int port, string community);
}

/// <summary>SNMP v2c istemcisi. Yalnızca okuma yapar; cihazda hiçbir ayarı değiştirmez.</summary>
public class SnmpClient(int timeoutMs) : ISnmpClient
{
    private const string SysDescr = "1.3.6.1.2.1.1.1.0", SysUpTime = "1.3.6.1.2.1.1.3.0", SysName = "1.3.6.1.2.1.1.5.0";
    private const string IfEntry = "1.3.6.1.2.1.2.2.1", IfXEntry = "1.3.6.1.2.1.31.1.1.1";
    private const string HrProcessorLoad = "1.3.6.1.2.1.25.3.3.1.2";
    private const string CiscoCpu5Min = "1.3.6.1.4.1.9.9.109.1.1.1.1.8";

    public SnmpSystemInfo GetSystem(string ip, int port, string community) =>
        Run(ip, port, () =>
        {
            var result = Messenger.Get(VersionCode.V2, new IPEndPoint(IPAddress.Parse(ip), port), new OctetString(community),
                [new(new ObjectIdentifier(SysDescr)), new(new ObjectIdentifier(SysUpTime)), new(new ObjectIdentifier(SysName))], timeoutMs);
            var values = result.ToDictionary(v => v.Id.ToString(), v => v.Data);
            return new SnmpSystemInfo(
                Text(values.GetValueOrDefault(SysName)) ?? string.Empty,
                Text(values.GetValueOrDefault(SysDescr)) ?? string.Empty,
                values.GetValueOrDefault(SysUpTime) is TimeTicks ticks ? TimeSpan.FromSeconds(ticks.ToUInt32() / 100d) : null);
        });

    public SnmpReading Read(string ip, int port, string community)
    {
        var system = GetSystem(ip, port, community);
        return Run(ip, port, () =>
        {
            var endpoint = new IPEndPoint(IPAddress.Parse(ip), port);
            Dictionary<int, ISnmpData> Column(string oid) => Walk(endpoint, community, oid);

            var cpu = Column(HrProcessorLoad);
            if (cpu.Count == 0) cpu = Column(CiscoCpu5Min);
            var loads = cpu.Values.Select(Number).Where(n => n.HasValue).Select(n => (double)n!.Value).ToList();

            var descr = Column(IfEntry + ".2");
            var speed = Column(IfEntry + ".5");
            var admin = Column(IfEntry + ".7");
            var oper = Column(IfEntry + ".8");
            var names = Column(IfXEntry + ".1");
            var highSpeed = Column(IfXEntry + ".15");
            var alias = Column(IfXEntry + ".18");
            var hcIn = Column(IfXEntry + ".6");
            var hcOut = Column(IfXEntry + ".10");
            bool needs32 = descr.Keys.Any(i => !hcIn.ContainsKey(i) || !hcOut.ContainsKey(i));
            var in32 = needs32 ? Column(IfEntry + ".10") : [];
            var out32 = needs32 ? Column(IfEntry + ".16") : [];
            var readAt = DateTime.UtcNow;

            var interfaces = descr.Keys.Order().Select(i =>
            {
                bool is64 = hcIn.ContainsKey(i) && hcOut.ContainsKey(i);
                var mbps = Number(highSpeed.GetValueOrDefault(i));
                return new SnmpInterface
                {
                    Index = i,
                    Name = Text(names.GetValueOrDefault(i)) ?? Text(descr[i]) ?? $"Port {i}",
                    Alias = Text(alias.GetValueOrDefault(i)),
                    IsAdminUp = Number(admin.GetValueOrDefault(i)) == 1,
                    IsUp = Number(oper.GetValueOrDefault(i)) == 1,
                    SpeedMbps = mbps is > 0 ? mbps.Value : (Number(speed.GetValueOrDefault(i)) ?? 0) / 1_000_000d,
                    Is64Bit = is64,
                    InOctets = Number((is64 ? hcIn : in32).GetValueOrDefault(i)),
                    OutOctets = Number((is64 ? hcOut : out32).GetValueOrDefault(i))
                };
            }).ToList();

            return new SnmpReading(system, loads.Count > 0 ? Math.Round(loads.Average(), 1) : null, interfaces, readAt);
        });
    }

    /// <summary>Tablonun bir sütununu okur; anahtar satır numarasıdır (OID'nin son parçası).</summary>
    private Dictionary<int, ISnmpData> Walk(IPEndPoint endpoint, string community, string oid)
    {
        var rows = new List<Variable>();
        Messenger.BulkWalk(VersionCode.V2, endpoint, new OctetString(community), OctetString.Empty,
            new ObjectIdentifier(oid), rows, timeoutMs, 20, WalkMode.WithinSubtree, null!, null!);
        var result = new Dictionary<int, ISnmpData>();
        foreach (var row in rows)
            result[(int)row.Id.ToNumerical()[^1]] = row.Data;
        return result;
    }

    private static T Run<T>(string ip, int port, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Lextm.SharpSnmpLib.Messaging.TimeoutException ex)
        {
            throw new BusinessException($"{ip}:{port} SNMP isteğine yanıt vermedi. Cihazda SNMP v2c'nin açık olduğunu, " +
                                        "topluluk adının doğru olduğunu ve bu bilgisayara izin verildiğini kontrol edin.", ex);
        }
        catch (Exception ex) when (ex is SnmpException or SocketException)
        {
            throw new BusinessException($"{ip}:{port} SNMP ile okunamadı: {ex.Message}", ex);
        }
    }

    private static ulong? Number(ISnmpData? data) => data switch
    {
        Integer32 i => i.ToInt32() >= 0 ? (ulong)i.ToInt32() : null,
        Gauge32 g => g.ToUInt32(),
        Counter32 c => c.ToUInt32(),
        Counter64 c => c.ToUInt64(),
        _ => null
    };

    private static string? Text(ISnmpData? data)
    {
        if (data is not OctetString s) return null;
        var text = s.ToString(Encoding.UTF8).Trim('\0', ' ', '\r', '\n');
        return text.Length == 0 ? null : text;
    }
}
