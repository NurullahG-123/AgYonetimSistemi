using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Lextm.SharpSnmpLib;
using SnmpSimulator;

// Ağ Yönetim Sistemi'nin SNMP ekranını gerçek ağ cihazı olmadan göstermek için.
// 127.0.0.1 bu bilgisayarın GERÇEK CPU ve trafik değerlerini verir; diğerleri sanal cihazdır.
// Yalnızca 127.x adreslerini dinler, ağdaki başka bilgisayarlardan erişilemez.
const string Community = "simulasyon";
const int Port = 161;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.Title = "SNMP Simülatörü";
try
{
    using var local = new SnmpAgent("127.0.0.1", Port, Community);
    var simulated = new[]
    {
        new SimulatedDevice("127.0.0.11", "SIM-SW-01", "Simulated Switch, 8 port Gigabit (SNMP Simülatörü)", 15,
            [("Gi0/1", "Sunucu", 1000, 0.45), ("Gi0/2", "Ofis", 1000, 0.20), ("Gi0/3", "Yazıcı", 100, 0.02), ("Gi0/4", "Erişim noktası", 1000, 0.12),
             ("Gi0/5", "", 1000, -1), ("Gi0/6", "", 1000, -1), ("Gi0/7", "Kamera", 100, 0.35), ("Gi0/8", "Omurga", 1000, 0.70)]),
        new SimulatedDevice("127.0.0.12", "SIM-RTR-01", "Simulated Router (SNMP Simülatörü)", 35,
            [("WAN0", "İnternet", 200, 0.60), ("LAN0", "Omurga", 1000, 0.15), ("WAN1", "Yedek hat", 100, -1)]),
        new SimulatedDevice("127.0.0.13", "SIM-FW-01", "Simulated Firewall (SNMP Simülatörü)", 55,
            [("port1", "Dış ağ", 1000, 0.30), ("port2", "İç ağ", 1000, 0.32), ("port3", "DMZ", 1000, 0.08)])
    };

    Console.WriteLine($"SNMP Simülatörü çalışıyor (v2c, port {Port}, topluluk adı: {Community})");
    Console.WriteLine("  127.0.0.1   bu bilgisayar (gerçek değerler)");
    foreach (var d in simulated) Console.WriteLine($"  {d.Address,-11} {d.Name} (sanal)");
    Console.WriteLine("\nDurdurmak için bu pencereyi kapatın.");

    var computer = new LocalComputer(local);
    while (true)
    {
        computer.Update();
        foreach (var d in simulated) d.Update();
        await Task.Delay(1000);
    }
}
catch (SocketException ex)
{
    Console.WriteLine($"Başlatılamadı: {ex.Message}\nSimülatör zaten açık olabilir veya {Port} numaralı portu başka bir program kullanıyordur.");
    if (!Console.IsInputRedirected) Console.ReadKey();
    return 1;
}

namespace SnmpSimulator
{
    /// <summary>Ajanın okunabilir değerlerini standart MIB numaralarıyla yazar.</summary>
    internal static class Mib
    {
        public static void System(SnmpAgent agent, string name, string description, TimeSpan uptime)
        {
            agent.Set("1.3.6.1.2.1.1.1.0", Text(description));
            agent.Set("1.3.6.1.2.1.1.3.0", new TimeTicks((uint)(uptime.TotalSeconds * 100 % uint.MaxValue)));
            agent.Set("1.3.6.1.2.1.1.5.0", Text(name));
        }

        public static void Cpu(SnmpAgent agent, double percent) =>
            agent.Set("1.3.6.1.2.1.25.3.3.1.2.1", new Integer32((int)Math.Round(Math.Clamp(percent, 0, 100))));

        public static void Interface(SnmpAgent agent, int index, string name, string alias, long mbps, bool up, ulong received, ulong sent)
        {
            agent.Set($"1.3.6.1.2.1.2.2.1.2.{index}", Text(name));
            agent.Set($"1.3.6.1.2.1.2.2.1.7.{index}", new Integer32(1));
            agent.Set($"1.3.6.1.2.1.2.2.1.8.{index}", new Integer32(up ? 1 : 2));
            agent.Set($"1.3.6.1.2.1.31.1.1.1.1.{index}", Text(name));
            agent.Set($"1.3.6.1.2.1.31.1.1.1.6.{index}", new Counter64(received));
            agent.Set($"1.3.6.1.2.1.31.1.1.1.10.{index}", new Counter64(sent));
            agent.Set($"1.3.6.1.2.1.31.1.1.1.15.{index}", new Gauge32((uint)Math.Max(0, mbps)));
            agent.Set($"1.3.6.1.2.1.31.1.1.1.18.{index}", Text(alias));
        }

        private static OctetString Text(string value) => new(value, global::System.Text.Encoding.UTF8);
    }

    /// <summary>CPU'su ve port trafiği zamanla dalgalanan sanal cihaz. Yükü 0'dan küçük olan port bağlı değildir.</summary>
    internal sealed class SimulatedDevice(string address, string name, string description, double baseCpu,
        (string Name, string Alias, int Mbps, double Load)[] ports)
    {
        private readonly SnmpAgent _agent = new(address, 161, "simulasyon");
        private readonly double[] _in = new double[ports.Length], _out = new double[ports.Length];
        private readonly DateTime _started = DateTime.UtcNow;
        private DateTime _last = DateTime.UtcNow;

        public string Address => address;
        public string Name => name;

        public void Update()
        {
            var now = DateTime.UtcNow;
            double seconds = (now - _last).TotalSeconds, t = (now - _started).TotalSeconds;
            _last = now;
            Mib.System(_agent, name, description, now - _started);
            Mib.Cpu(_agent, baseCpu + 12 * Math.Sin(t / 40) + Random.Shared.NextDouble() * 8);
            for (int i = 0; i < ports.Length; i++)
            {
                var (portName, alias, mbps, load) = ports[i];
                double bytes = Math.Max(0, load) * mbps * 125_000 * seconds * (0.8 + 0.3 * Math.Sin(t / 25 + i) + Random.Shared.NextDouble() * 0.1);
                _in[i] += bytes;
                _out[i] += bytes * 0.4;
                Mib.Interface(_agent, i + 1, portName, alias, mbps, load >= 0, (ulong)_in[i], (ulong)_out[i]);
            }
        }
    }

    /// <summary>Bu bilgisayarın Windows'tan okunan gerçek CPU ve ağ bağdaştırıcısı değerleri.</summary>
    internal sealed class LocalComputer(SnmpAgent agent)
    {
        private readonly NetworkInterface[] _adapters = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        // Windows her bağdaştırıcının sürücü katmanlarını ("Wi-Fi-...-0000") ve gizli bağlantıları ("...* 10") da listeler.
        .Where(n => !n.Name.Contains('*') && !Regex.IsMatch(n.Name, @"-\d{4}$")).ToArray();
        private long _idle, _total;

        public void Update()
        {
            Mib.System(agent, Environment.MachineName, RuntimeInformation.OSDescription, TimeSpan.FromMilliseconds(Environment.TickCount64));
            if (GetSystemTimes(out long idle, out long kernel, out long user))
            {
                long total = kernel + user; // kernel süresi boşta geçen süreyi de içerir
                if (_total > 0 && total > _total) Mib.Cpu(agent, 100.0 * (1 - (double)(idle - _idle) / (total - _total)));
                (_idle, _total) = (idle, total);
            }
            var current = NetworkInterface.GetAllNetworkInterfaces().ToDictionary(n => n.Id);
            for (int i = 0; i < _adapters.Length; i++)
            {
                // Çıkarılan bağdaştırıcı "bağlı değil" görünür; numaralar sabit kalır.
                bool present = current.TryGetValue(_adapters[i].Id, out var adapter);
                adapter ??= _adapters[i];
                bool up = present && adapter.OperationalStatus == OperationalStatus.Up;
                ulong received = 0, sent = 0;
                try
                {
                    var stats = adapter.GetIPStatistics();
                    (received, sent) = ((ulong)stats.BytesReceived, (ulong)stats.BytesSent);
                }
                catch (NetworkInformationException) { up = false; }
                Mib.Interface(agent, i + 1, adapter.Name, adapter.Description, up ? adapter.Speed / 1_000_000 : 0, up, received, sent);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    }
}
