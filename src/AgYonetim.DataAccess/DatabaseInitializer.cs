using AgYonetim.Entities;

namespace AgYonetim.DataAccess;

/// <summary>Veritabanını oluşturur ve boşsa örnek verilerle doldurur.</summary>
public static class DatabaseInitializer
{
    public static void Initialize(IDbContextFactory factory)
    {
        using var context = factory.Create();
        context.Database.EnsureCreated();

        if (context.Locations.Any())
            return;

        var merkez = new Location { Name = "Merkez Bina - Sistem Odası", Address = "Kat -1", Description = "Ana veri merkezi" };
        var ofis = new Location { Name = "Ofis Katı", Address = "Kat 2", Description = "Personel ofisleri" };
        var depo = new Location { Name = "Depo", Address = "Bahçe binası" };
        context.Locations.AddRange(merkez, ofis, depo);

        var yonetim = new Subnet { Name = "Yönetim", NetworkAddress = "192.168.1.0", PrefixLength = 24, VlanId = 10, Gateway = "192.168.1.1" };
        var sunucu = new Subnet { Name = "Sunucular", NetworkAddress = "10.0.10.0", PrefixLength = 24, VlanId = 20, Gateway = "10.0.10.1" };
        var dns = new Subnet { Name = "Genel DNS (test)", NetworkAddress = "8.8.8.0", PrefixLength = 24, Description = "İnternet erişilebilirlik testi" };
        context.Subnets.AddRange(yonetim, sunucu, dns);

        var loopback = new Server
        {
            Name = "Yerel Makine", IpAddress = "127.0.0.1", Manufacturer = "Dell", Model = "OptiPlex",
            OperatingSystem = "Windows 11", Role = "Yönetim istasyonu", Location = ofis
        };
        var gateway = new Router
        {
            Name = "Çekirdek Router", IpAddress = "192.168.1.1", MacAddress = "00:1A:2B:3C:4D:01",
            Manufacturer = "Cisco", Model = "ISR 4331", RoutingProtocol = "OSPF", WanPortCount = 2,
            Location = merkez, Subnet = yonetim
        };
        var core = new Switch
        {
            Name = "Çekirdek Switch", IpAddress = "192.168.1.2", MacAddress = "00:1A:2B:3C:4D:02",
            Manufacturer = "Cisco", Model = "Catalyst 9300", PortCount = 48, IsManaged = true, IsLayer3 = true,
            Location = merkez, Subnet = yonetim
        };
        var fw = new Firewall
        {
            Name = "Sınır Güvenlik Duvarı", IpAddress = "192.168.1.254", Manufacturer = "Fortinet",
            Model = "FortiGate 60F", PolicyCount = 42, VpnEnabled = true, Location = merkez, Subnet = yonetim
        };
        var ap = new AccessPoint
        {
            Name = "Ofis Wi-Fi AP", IpAddress = "192.168.1.20", Manufacturer = "Ubiquiti", Model = "U6 Pro",
            Ssid = "Sirket-Personel", Band = WifiBand.CiftBant, MaxClients = 120, Location = ofis, Subnet = yonetim
        };
        var web = new Server
        {
            Name = "Web Sunucusu", IpAddress = "10.0.10.5", Manufacturer = "HPE", Model = "ProLiant DL380",
            OperatingSystem = "Ubuntu 24.04", Role = "Web / API", Location = merkez, Subnet = sunucu
        };
        var googleDns = new Server
        {
            Name = "Google DNS", IpAddress = "8.8.8.8", Manufacturer = "Google", OperatingSystem = "-",
            Role = "Dış DNS (internet testi)", Location = merkez, Subnet = dns
        };
        var depoSwitch = new Switch
        {
            Name = "Depo Switch", IpAddress = "192.168.1.30", Manufacturer = "TP-Link", Model = "TL-SG108",
            PortCount = 8, IsManaged = false, Location = depo, Subnet = yonetim
        };
        context.Devices.AddRange(loopback, gateway, core, fw, ap, web, googleDns, depoSwitch);

        context.NetworkLinks.AddRange(
            new NetworkLink { SourceDevice = fw, TargetDevice = gateway, LinkType = LinkType.Ethernet, BandwidthMbps = 1000, Description = "WAN çıkışı" },
            new NetworkLink { SourceDevice = gateway, TargetDevice = core, LinkType = LinkType.Fiber, BandwidthMbps = 10000, Description = "Omurga" },
            new NetworkLink { SourceDevice = core, TargetDevice = ap, LinkType = LinkType.Ethernet, BandwidthMbps = 1000 },
            new NetworkLink { SourceDevice = core, TargetDevice = web, LinkType = LinkType.Fiber, BandwidthMbps = 10000 },
            new NetworkLink { SourceDevice = core, TargetDevice = depoSwitch, LinkType = LinkType.Kablosuz, BandwidthMbps = 300, Description = "Bina arası köprü" });

        context.Incidents.Add(new Incident
        {
            Device = ap, Title = "Wi-Fi bağlantı kopmaları",
            Description = "Ofis katında kullanıcılar öğleden sonra kablosuz bağlantının sık sık koptuğunu bildiriyor.",
            Severity = IncidentSeverity.Orta, OpenedAt = DateTime.Now.AddHours(-5)
        });

        context.SaveChanges();
    }
}
