using AgYonetim.Business;
using AgYonetim.Business.Services;
using AgYonetim.Business.Snmp;
using AgYonetim.DataAccess;
using AgYonetim.Entities;
using Lextm.SharpSnmpLib;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.Tests;

/// <summary>Sabit değerlerle yanıt veren SNMP cihazı (gerçek protokol, UDP).</summary>
public sealed class FakeSnmpAgent : SnmpSimulator.SnmpAgent
{
    public const string Community = "test-okuma";

    public FakeSnmpAgent(bool highCapacity = true, string address = "127.0.0.1", int port = 0)
        : base(address, port, Community)
    {
        Set("1.3.6.1.2.1.1.1.0", new OctetString("Test Switch"));
        Set("1.3.6.1.2.1.1.3.0", new TimeTicks(8_640_000)); // 1 gün
        Set("1.3.6.1.2.1.1.5.0", new OctetString("sw-test"));
        for (int i = 1; i <= 2; i++)
        {
            Set($"1.3.6.1.2.1.2.2.1.2.{i}", new OctetString($"GigabitEthernet0/{i}"));
            Set($"1.3.6.1.2.1.2.2.1.5.{i}", new Gauge32(1_000_000_000u));
            Set($"1.3.6.1.2.1.2.2.1.7.{i}", new Integer32(1));
            Set($"1.3.6.1.2.1.2.2.1.8.{i}", new Integer32(i)); // 1: bağlı, 2: bağlı değil
            Set($"1.3.6.1.2.1.2.2.1.10.{i}", new Counter32(1000u));
            Set($"1.3.6.1.2.1.2.2.1.16.{i}", new Counter32(1000u));
            if (!highCapacity) continue;
            Set($"1.3.6.1.2.1.31.1.1.1.1.{i}", new OctetString($"Gi0/{i}"));
            Set($"1.3.6.1.2.1.31.1.1.1.6.{i}", new Counter64(5_000_000_000ul));
            Set($"1.3.6.1.2.1.31.1.1.1.10.{i}", new Counter64(7_000_000_000ul));
            Set($"1.3.6.1.2.1.31.1.1.1.15.{i}", new Gauge32(1000u));
        }
        Set("1.3.6.1.2.1.25.3.3.1.2.1", new Integer32(20));
        Set("1.3.6.1.2.1.25.3.3.1.2.2", new Integer32(40));
    }
}

public class SnmpClientTests
{
    private readonly SnmpClient _client = new(1000);

    [Fact]
    public void Kimlik_cpu_ve_portlar_okunur()
    {
        using var agent = new FakeSnmpAgent();
        var reading = _client.Read("127.0.0.1", agent.Port, FakeSnmpAgent.Community);

        Assert.Equal("sw-test", reading.System.Name);
        Assert.Equal(TimeSpan.FromDays(1), reading.System.Uptime);
        Assert.Equal(30, reading.CpuPercent);
        Assert.Equal(["Gi0/1", "Gi0/2"], reading.Interfaces.Select(i => i.Name));
        Assert.Equal([true, false], reading.Interfaces.Select(i => i.IsUp));
        Assert.All(reading.Interfaces, i => Assert.True(i.Is64Bit));
        Assert.Equal(1000, reading.Interfaces[0].SpeedMbps);
        Assert.Null(reading.Interfaces[0].InMbps); // ilk okumada hız bilinmez
    }

    [Fact]
    public void Eski_cihazda_32_bit_sayaclar_kullanilir()
    {
        using var agent = new FakeSnmpAgent(highCapacity: false);
        var port = _client.Read("127.0.0.1", agent.Port, FakeSnmpAgent.Community).Interfaces[0];
        Assert.False(port.Is64Bit);
        Assert.Equal("GigabitEthernet0/1", port.Name);
        Assert.Equal(1000, port.SpeedMbps);
        Assert.Equal(1000ul, port.InOctets);
    }

    [Fact]
    public void Yanlis_topluluk_adi_anlasilir_hata_verir()
    {
        using var agent = new FakeSnmpAgent();
        var ex = Assert.Throws<BusinessException>(() => new SnmpClient(300).Read("127.0.0.1", agent.Port, "yanlis"));
        Assert.Contains("yanıt vermedi", ex.Message);
        Assert.DoesNotContain("yanlis", ex.Message); // topluluk adı mesaja sızmaz
    }

    private static SnmpReading Reading(ulong octets, bool is64, int second, int uptime) => new(
        new SnmpSystemInfo("x", "", TimeSpan.FromSeconds(uptime)), null,
        [new SnmpInterface { Index = 1, SpeedMbps = 100, Is64Bit = is64, InOctets = octets, OutOctets = 0 }],
        new DateTime(2026, 1, 1).AddSeconds(second));

    [Fact]
    public void Hiz_ve_doluluk_sayac_farkindan_hesaplanir()
    {
        var now = Reading(13_500_000, true, 10, 110);
        now.ComputeRates(Reading(1_000_000, true, 0, 100)); // 12.5 MB / 10 sn = 10 Mbps
        Assert.Equal(10, now.Interfaces[0].InMbps!.Value, 3);
        Assert.Equal(10, now.Interfaces[0].UtilizationPercent!.Value, 3);
    }

    [Fact]
    public void Basa_donen_32_bit_sayac_duzeltilir_yeniden_baslayan_cihazda_hiz_hesaplanmaz()
    {
        var wrapped = Reading(1_250_000 - 1000, false, 1, 101);
        wrapped.ComputeRates(Reading(uint.MaxValue - 999, false, 0, 100));
        Assert.Equal(10, wrapped.Interfaces[0].InMbps!.Value, 3);

        var rebooted = Reading(500, false, 10, 5);
        rebooted.ComputeRates(Reading(1_000_000, false, 0, 100));
        Assert.Null(rebooted.Interfaces[0].InMbps);
    }
}

public class TopologyLayoutTests
{
    private static NetworkLink Link(int a, int b) => new() { SourceDeviceId = a, TargetDeviceId = b };

    [Fact]
    public void Agac_soldan_saga_dizilir_ve_cihazlar_cakismaz()
    {
        Device[] devices = [new Switch { Id = 1 }, new Firewall { Id = 2 }, new Server { Id = 3 }, new Server { Id = 4 }, new Server { Id = 5 }, new Server { Id = 6 }];
        var map = TopologyLayout.Compute(devices, [Link(1, 2), Link(1, 3), Link(1, 4), Link(3, 4), Link(1, 99)]);

        Assert.Equal(6, map.Count);
        Assert.Equal(map.Count, map.Values.Distinct().Count());
        Assert.Equal(0, map[2].X); // sınır cihazı en solda
        Assert.True(map[1].X > map[2].X && map[3].X > map[1].X);
        Assert.All(new[] { 5, 6 }, id => Assert.True(map[id].Y > map[4].Y)); // bağlantısızlar en altta
    }

    [Fact]
    public void Bos_ag_hata_vermez() => Assert.Empty(TopologyLayout.Compute([], []));
}

[Collection("Veritabanı")]
public class NetworkFeatureTests(DatabaseFixture db)
{
    private AppServices S => db.Services;

    private (Subnet Subnet, Location Location) NewLoopbackSubnet()
    {
        db.LoginAs(UserRole.Operator);
        // 127.0.0.0/8 her zaman yanıt verir; testler internet veya gerçek ağ gerektirmez.
        var subnet = new Subnet { Name = Unique.Name("tarama"), NetworkAddress = $"127.77.{Unique.Next() % 250}.0", PrefixLength = 30 };
        S.Subnets.Save(subnet);
        return (subnet, S.Locations.GetAll()[0]);
    }

    [Fact]
    public async Task Snmp_okumasi_gecmise_yazilir_ve_toplu_izlemeyle_calisir()
    {
        var (subnet, location) = NewLoopbackSubnet();
        using var agent = new FakeSnmpAgent(address: subnet.NetworkAddress[..^1] + "1");
        var device = new Switch
        {
            Name = Unique.Name("snmp"), IpAddress = subnet.NetworkAddress[..^1] + "1", LocationId = location.Id,
            SnmpEnabled = true, SnmpCommunity = FakeSnmpAgent.Community, SnmpPort = agent.Port
        };
        S.Devices.Save(device);

        await S.Snmp.ReadAsync(device);
        agent.Set("1.3.6.1.2.1.31.1.1.1.6.1", new Counter64(5_100_000_000ul));
        await Task.Delay(50);
        var second = await S.Snmp.ReadAsync(device);
        Assert.True(second.Interfaces[0].InMbps > 0);
        Assert.Equal("Gi0/1", second.BusiestInterface!.Name);

        Assert.True((await S.Monitoring.CheckDeviceAsync(device)).Success);
        var history = S.Snmp.GetHistory(device.Id);
        Assert.Equal(3, history.Count);
        Assert.All(history, h => Assert.Equal(30, h.CpuPercent));

        S.Devices.Delete(device);
        Assert.Empty(S.Snmp.GetHistory(device.Id));
    }

    [Fact]
    public async Task Snmp_yaniti_olmasa_da_ping_sonucu_gecerlidir()
    {
        var (subnet, location) = NewLoopbackSubnet();
        var device = new Server
        {
            Name = Unique.Name("snmpsiz"), IpAddress = subnet.NetworkAddress[..^1] + "1", LocationId = location.Id,
            SnmpEnabled = true, SnmpCommunity = "x", SnmpPort = 1
        };
        S.Devices.Save(device);
        Assert.True((await S.Monitoring.CheckDeviceAsync(device)).Success);
        await Assert.ThrowsAsync<BusinessException>(() => S.Snmp.ReadAsync(device));
        S.Devices.Delete(device);
    }

    [Fact]
    public void Snmp_acikken_topluluk_adi_zorunludur()
    {
        var (_, location) = NewLoopbackSubnet();
        var device = new Server { Name = "x", IpAddress = "127.78.0.1", LocationId = location.Id, SnmpEnabled = true };
        var ex = Assert.Throws<ValidationException>(() => S.Devices.Save(device));
        Assert.Contains("topluluk", ex.Message);
    }

    [Fact]
    public async Task Tarama_cihazlari_bulur_ve_envantere_ekler()
    {
        var (subnet, location) = NewLoopbackSubnet();
        var found = await S.Scanner.ScanAsync(subnet);
        Assert.Equal(2, found.Count); // /30: iki kullanılabilir adres
        Assert.All(found, r => Assert.True(r is { IsNew: true, Selected: true }));

        found[1].Selected = false;
        found[0].Name = Unique.Name("bulunan");
        found[0].DeviceType = "Switch";
        var (added, errors) = S.Scanner.AddToInventory(found, subnet, location.Id, null);
        Assert.Equal(1, added);
        Assert.Empty(errors);

        var saved = Assert.IsType<Switch>(S.Devices.GetAll().Single(d => d.IpAddress == found[0].IpAddress));
        Assert.Equal((subnet.Id, DeviceStatus.Cevrimici, false), (saved.SubnetId!.Value, saved.Status, saved.SnmpEnabled));

        var again = await S.Scanner.ScanAsync(subnet);
        Assert.False(again.Single(r => r.IpAddress == saved.IpAddress).IsNew);
        Assert.Equal(0, S.Scanner.AddToInventory(again.Where(r => !r.IsNew), subnet, location.Id, null).Added);
        S.Devices.Delete(saved);
    }

    [Fact]
    public async Task Tarama_iptal_edilebilir_ve_buyuk_ag_reddedilir()
    {
        var (subnet, _) = NewLoopbackSubnet();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => S.Scanner.ScanAsync(subnet, ct: cancel.Token));
        await Assert.ThrowsAsync<BusinessException>(() => S.Scanner.ScanAsync(new Subnet { NetworkAddress = "10.0.0.0", PrefixLength = 16 }));
        Assert.Equal(254, NetworkScanService.HostAddresses("10.0.0.0", 24).Count);
        Assert.Equal(["10.0.0.4", "10.0.0.5"], NetworkScanService.HostAddresses("10.0.0.4", 31));
    }

    [Theory]
    [InlineData("Cisco IOS Software, Catalyst L3 Switch Software", false, "Switch")]
    [InlineData("RouterOS RB5009", false, "Router")]
    [InlineData("FortiGate-60F", true, "Firewall")]
    [InlineData(null, true, "Router")]
    [InlineData("Linux debian 6.1", false, "Sunucu")]
    public void Cihaz_turu_tahmin_edilir(string? description, bool gateway, string expected) =>
        Assert.Equal(expected, NetworkScanService.GuessType(description, gateway));

    [Fact]
    public async Task Izleyici_yeni_islemleri_yapamaz()
    {
        db.LoginAs(UserRole.Izleyici);
        await Assert.ThrowsAsync<AuthorizationException>(() => S.Scanner.ScanAsync(new Subnet { NetworkAddress = "127.0.0.0", PrefixLength = 30 }));
        await Assert.ThrowsAsync<AuthorizationException>(() => S.Snmp.ReadAsync(new Server { SnmpEnabled = true, SnmpCommunity = "x" }));
        Assert.Throws<AuthorizationException>(() => S.Snmp.GetHistory(1));
        Assert.Throws<AuthorizationException>(() => S.Devices.SaveMapPosition(1, 0, 0));
        Assert.Throws<AuthorizationException>(S.Devices.ResetMapPositions);
    }

    [Fact]
    public void Harita_konumu_saklanir_ve_sifirlanir()
    {
        db.LoginAs(UserRole.Operator);
        var device = S.Devices.GetAll()[0];
        S.Devices.SaveMapPosition(device.Id, 12.5, -40);
        var saved = S.Devices.GetById(device.Id)!;
        Assert.Equal((12.5, -40d), (saved.MapX!.Value, saved.MapY!.Value));
        S.Devices.ResetMapPositions();
        Assert.Null(S.Devices.GetById(device.Id)!.MapX);
    }

    [Fact]
    public void Onceki_surum_veritabani_veri_kaybetmeden_yukseltilir()
    {
        var cs = $@"Server=(localdb)\MSSQLLocalDB;Database=AgYonetimDb_Test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
        var factory = new DbContextFactory(cs);
        try
        {
            DatabaseFixture.Create(cs).InitializeDatabase(seedDemoData: true);
            using (var context = factory.Create())
                context.Database.ExecuteSqlRaw("DROP TABLE [SnmpLogs]; ALTER TABLE [Devices] DROP COLUMN [SnmpEnabled], [SnmpCommunity], [SnmpPort], [MapX], [MapY];");

            DatabaseFixture.Create(cs).InitializeDatabase(seedDemoData: true);
            using (var context = factory.Create())
            {
                Assert.Equal(30, context.Devices.Count());
                Assert.All(context.Devices.ToList(), d => Assert.Equal((false, 161), (d.SnmpEnabled, d.SnmpPort)));
                Assert.Empty(context.SnmpLogs);
            }
        }
        finally
        {
            DatabaseFixture.SqlConnectionPoolClear();
            using var context = factory.Create();
            context.Database.EnsureDeleted();
        }
    }
}
