using AgYonetim.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.DataAccess;

/// <summary>
/// Veritabanını oluşturur, eski sürümden kalan veritabanına güvenlik tablolarını ekler ve
/// örnek ağ verilerini yükler. Örnek veriler ada/IP'ye göre eklendiği için tekrar çalıştırmak güvenlidir:
/// yalnızca eksik olan kayıtlar eklenir, kullanıcının verileri değiştirilmez.
/// </summary>
public static class DatabaseInitializer
{
    public static void Initialize(IDbContextFactory factory, bool seedDemoData = true)
    {
        using (var context = factory.Create())
        {
            context.Database.EnsureCreated();
            EnsureSecuritySchema(context);
            context.Database.ExecuteSqlRaw(MonitoringSchemaSql);
        }
        if (seedDemoData)
            SeedDemoNetwork(factory);
    }

    // ------------------------------------------------------------------ Şema yükseltme

    /// <summary>
    /// EnsureCreated var olan veritabanına yeni tablo eklemez. Kullanıcı ve denetim tabloları
    /// yoksa sabit (kullanıcı girdisi içermeyen) bir betikle oluşturulur.
    /// </summary>
    private static void EnsureSecuritySchema(AgYonetimContext context)
    {
        bool exists = context.Database
            .SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]")
            .AsEnumerable().First() == 1;
        if (!exists)
            context.Database.ExecuteSqlRaw(SecuritySchemaSql);
    }

    internal const string SecuritySchemaSql = """
        CREATE TABLE [AppUsers] (
            [Id] int NOT NULL IDENTITY,
            [Username] nvarchar(50) NOT NULL,
            [FullName] nvarchar(100) NULL,
            [PasswordHash] nvarchar(200) NOT NULL,
            [Role] int NOT NULL,
            [IsActive] bit NOT NULL,
            [FailedLoginCount] int NOT NULL,
            [LockoutEnd] datetime2 NULL,
            [LastLoginAt] datetime2 NULL,
            [CreatedAt] datetime2 NOT NULL,
            CONSTRAINT [PK_AppUsers] PRIMARY KEY ([Id])
        );
        CREATE UNIQUE INDEX [IX_AppUsers_Username] ON [AppUsers] ([Username]);
        CREATE TABLE [AuditLogs] (
            [Id] int NOT NULL IDENTITY,
            [Username] nvarchar(50) NOT NULL,
            [Action] nvarchar(60) NOT NULL,
            [Details] nvarchar(500) NULL,
            [CreatedAt] datetime2 NOT NULL,
            CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
        );
        CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
        """;

    /// <summary>Topoloji haritası ve SNMP izleme sürümünün ekledikleri; yalnızca eksik olanlar oluşturulur.</summary>
    internal const string MonitoringSchemaSql = """
        IF COL_LENGTH(N'dbo.Devices', N'SnmpEnabled') IS NULL
            ALTER TABLE [Devices] ADD
                [SnmpEnabled] bit NOT NULL CONSTRAINT [DF_Devices_SnmpEnabled] DEFAULT 0,
                [SnmpCommunity] nvarchar(64) NULL,
                [SnmpPort] int NOT NULL CONSTRAINT [DF_Devices_SnmpPort] DEFAULT 161,
                [MapX] float NULL,
                [MapY] float NULL;
        IF OBJECT_ID(N'dbo.SnmpLogs', N'U') IS NULL
        BEGIN
            CREATE TABLE [SnmpLogs] (
                [Id] int NOT NULL IDENTITY,
                [DeviceId] int NOT NULL,
                [CheckedAt] datetime2 NOT NULL,
                [CpuPercent] float NULL,
                [InMbps] float NULL,
                [OutMbps] float NULL,
                [CreatedAt] datetime2 NOT NULL,
                CONSTRAINT [PK_SnmpLogs] PRIMARY KEY ([Id]),
                CONSTRAINT [FK_SnmpLogs_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE CASCADE
            );
            CREATE INDEX [IX_SnmpLogs_DeviceId_CheckedAt] ON [SnmpLogs] ([DeviceId], [CheckedAt]);
        END
        """;

    // ------------------------------------------------------------------ Örnek veriler

    private static void SeedDemoNetwork(IDbContextFactory factory)
    {
        using var context = factory.Create();
        bool freshDatabase = !context.Locations.Any();

        var locations = new Dictionary<string, Location>();
        Location Loc(string name, string? address, string? description = null) =>
            locations[name] = context.Locations.FirstOrDefault(l => l.Name == name)
                              ?? context.Locations.Add(new Location { Name = name, Address = address, Description = description }).Entity;

        var merkez = Loc("Merkez Bina - Sistem Odası", "Kat -1", "Ana veri merkezi");
        var ofis = Loc("Ofis Katı", "Kat 2", "Personel ofisleri");
        var depo = Loc("Depo", "Bahçe binası");
        var yonetimKati = Loc("Yönetim Katı", "Kat 3", "Yönetim ve toplantı odaları");
        var sube = Loc("Ankara Şube", "Çankaya / Ankara", "VPN ile bağlı şube ofisi");

        Subnet Net(string name, string network, int prefix, int? vlan, string? gateway, string? description = null) =>
            context.Subnets.FirstOrDefault(s => s.NetworkAddress == network && s.PrefixLength == prefix)
            ?? context.Subnets.Add(new Subnet
            {
                Name = name, NetworkAddress = network, PrefixLength = prefix, VlanId = vlan, Gateway = gateway, Description = description
            }).Entity;

        var yonetim = Net("Yönetim", "192.168.1.0", 24, 10, "192.168.1.1");
        var sunucu = Net("Sunucular", "10.0.10.0", 24, 20, "10.0.10.1");
        var dns = Net("Genel DNS (test)", "8.8.8.0", 24, null, null, "İnternet erişilebilirlik testi");
        var personel = Net("Personel", "192.168.20.0", 24, 30, "192.168.20.1", "Ofis kullanıcıları ve yazıcılar");
        var subeNet = Net("Şube LAN", "172.16.5.0", 24, 50, "172.16.5.1", "Ankara şube yerel ağı");

        var existingIps = context.Devices.Select(d => d.IpAddress).ToHashSet();
        var devices = new Dictionary<string, Device>();
        T Dev<T>(T device) where T : Device
        {
            if (existingIps.Contains(device.IpAddress))
            {
                devices[device.IpAddress] = context.Devices.First(d => d.IpAddress == device.IpAddress);
                return device;
            }
            context.Devices.Add(device);
            devices[device.IpAddress] = device;
            return device;
        }

        // Gerçekten yanıt veren adresler: yerel makine ve genel DNS sunucuları.
        Dev(new Server { Name = "Yerel Makine", IpAddress = "127.0.0.1", Manufacturer = "Dell", Model = "OptiPlex", OperatingSystem = "Windows 11", Role = "Yönetim istasyonu", Location = ofis });
        Dev(new Server { Name = "Google DNS", IpAddress = "8.8.8.8", Manufacturer = "Google", OperatingSystem = "-", Role = "Dış DNS (internet testi)", Location = merkez, Subnet = dns });
        Dev(new Server { Name = "Google DNS 2", IpAddress = "8.8.4.4", Manufacturer = "Google", OperatingSystem = "-", Role = "Yedek dış DNS", Location = merkez });
        Dev(new Server { Name = "Cloudflare DNS", IpAddress = "1.1.1.1", Manufacturer = "Cloudflare", OperatingSystem = "-", Role = "Dış DNS (internet testi)", Location = merkez });
        Dev(new Server { Name = "Quad9 DNS", IpAddress = "9.9.9.9", Manufacturer = "Quad9", OperatingSystem = "-", Role = "Güvenli dış DNS", Location = merkez });

        // Merkez
        Dev(new Router { Name = "Çekirdek Router", IpAddress = "192.168.1.1", MacAddress = "00:1A:2B:3C:4D:01", Manufacturer = "Cisco", Model = "ISR 4331", RoutingProtocol = "OSPF", WanPortCount = 2, Location = merkez, Subnet = yonetim });
        Dev(new Switch { Name = "Çekirdek Switch", IpAddress = "192.168.1.2", MacAddress = "00:1A:2B:3C:4D:02", Manufacturer = "Cisco", Model = "Catalyst 9300", PortCount = 48, IsManaged = true, IsLayer3 = true, Location = merkez, Subnet = yonetim });
        Dev(new Switch { Name = "Dağıtım Switch 1", IpAddress = "192.168.1.3", MacAddress = "00:1A:2B:3C:4D:03", Manufacturer = "Cisco", Model = "Catalyst 9200", PortCount = 24, IsManaged = true, Location = merkez, Subnet = yonetim });
        Dev(new Firewall { Name = "Sınır Güvenlik Duvarı", IpAddress = "192.168.1.254", Manufacturer = "Fortinet", Model = "FortiGate 60F", PolicyCount = 42, VpnEnabled = true, Location = merkez, Subnet = yonetim });
        Dev(new Firewall { Name = "Yedek Güvenlik Duvarı", IpAddress = "192.168.1.253", Manufacturer = "Fortinet", Model = "FortiGate 60F", PolicyCount = 42, VpnEnabled = true, Location = merkez, Subnet = yonetim, Status = DeviceStatus.Bakimda, Notes = "HA çifti, bakım modunda" });
        Dev(new Server { Name = "Web Sunucusu", IpAddress = "10.0.10.5", Manufacturer = "HPE", Model = "ProLiant DL380", OperatingSystem = "Ubuntu 24.04", Role = "Web / API", Location = merkez, Subnet = sunucu });
        Dev(new Server { Name = "Veritabanı Sunucusu", IpAddress = "10.0.10.6", Manufacturer = "HPE", Model = "ProLiant DL380", OperatingSystem = "Windows Server 2025", Role = "SQL Server", Location = merkez, Subnet = sunucu });
        Dev(new Server { Name = "Dosya Sunucusu", IpAddress = "10.0.10.7", Manufacturer = "Synology", Model = "RS3621xs+", OperatingSystem = "DSM 7", Role = "Dosya paylaşımı / yedek", Location = merkez, Subnet = sunucu });
        Dev(new Server { Name = "Etki Alanı Denetleyicisi", IpAddress = "10.0.10.10", Manufacturer = "Dell", Model = "PowerEdge R650", OperatingSystem = "Windows Server 2025", Role = "Active Directory / DNS", Location = merkez, Subnet = sunucu });
        Dev(new Switch { Name = "Sunucu Rack Switch", IpAddress = "10.0.10.2", Manufacturer = "Juniper", Model = "EX4300", PortCount = 48, IsManaged = true, IsLayer3 = true, Location = merkez, Subnet = sunucu });
        Dev(new Server { Name = "İzleme Sunucusu", IpAddress = "10.0.10.12", Manufacturer = "Lenovo", Model = "ThinkSystem SR250", OperatingSystem = "Debian 13", Role = "Zabbix / log toplama", Location = merkez, Subnet = sunucu });
        Dev(new Server { Name = "Yedekleme Sunucusu", IpAddress = "10.0.10.11", Manufacturer = "Dell", Model = "PowerEdge R550", OperatingSystem = "Veeam B&R", Role = "Yedekleme", Location = merkez, Subnet = sunucu });

        // Ofis ve yönetim katları
        Dev(new AccessPoint { Name = "Ofis Wi-Fi AP", IpAddress = "192.168.1.20", Manufacturer = "Ubiquiti", Model = "U6 Pro", Ssid = "Sirket-Personel", Band = WifiBand.CiftBant, MaxClients = 120, Location = ofis, Subnet = yonetim });
        Dev(new AccessPoint { Name = "Toplantı Odası AP", IpAddress = "192.168.1.21", Manufacturer = "Ubiquiti", Model = "U6 Lite", Ssid = "Sirket-Misafir", Band = WifiBand.GHz5, MaxClients = 60, Location = yonetimKati, Subnet = yonetim });
        Dev(new AccessPoint { Name = "Yönetim Katı AP", IpAddress = "192.168.1.22", Manufacturer = "Aruba", Model = "AP-515", Ssid = "Sirket-Personel", Band = WifiBand.GHz6, MaxClients = 80, Location = yonetimKati, Subnet = yonetim });
        Dev(new Switch { Name = "Ofis Kat Switch", IpAddress = "192.168.20.2", Manufacturer = "HPE Aruba", Model = "2930F", PortCount = 48, IsManaged = true, Location = ofis, Subnet = personel });
        Dev(new Switch { Name = "Yönetim Kat Switch", IpAddress = "192.168.20.3", Manufacturer = "HPE Aruba", Model = "2530", PortCount = 24, IsManaged = true, Location = yonetimKati, Subnet = personel });
        Dev(new Server { Name = "Yazıcı Sunucusu", IpAddress = "192.168.20.50", Manufacturer = "HP", Model = "ProDesk 600", OperatingSystem = "Windows Server 2022", Role = "Yazdırma", Location = ofis, Subnet = personel });

        // Depo
        Dev(new Switch { Name = "Depo Switch", IpAddress = "192.168.1.30", Manufacturer = "TP-Link", Model = "TL-SG108", PortCount = 8, IsManaged = false, Location = depo, Subnet = yonetim });
        Dev(new AccessPoint { Name = "Depo Wi-Fi AP", IpAddress = "192.168.1.31", Manufacturer = "TP-Link", Model = "EAP245", Ssid = "Depo-Terminal", Band = WifiBand.GHz24, MaxClients = 40, Location = depo, Subnet = yonetim });

        // Şube
        Dev(new Router { Name = "Şube Router", IpAddress = "172.16.5.1", Manufacturer = "MikroTik", Model = "RB5009", RoutingProtocol = "Statik", WanPortCount = 1, Location = sube, Subnet = subeNet });
        Dev(new Firewall { Name = "Şube Güvenlik Duvarı", IpAddress = "172.16.5.254", Manufacturer = "Sophos", Model = "XGS 116", PolicyCount = 18, VpnEnabled = true, Location = sube, Subnet = subeNet });
        Dev(new Switch { Name = "Şube Switch", IpAddress = "172.16.5.2", Manufacturer = "Cisco", Model = "CBS350", PortCount = 24, IsManaged = true, Location = sube, Subnet = subeNet });
        Dev(new AccessPoint { Name = "Şube Toplantı AP", IpAddress = "172.16.5.21", Manufacturer = "Ubiquiti", Model = "U6 Mesh", Ssid = "Sube-Misafir", Band = WifiBand.GHz5, MaxClients = 30, Location = sube, Subnet = subeNet });
        Dev(new AccessPoint { Name = "Şube Wi-Fi AP", IpAddress = "172.16.5.20", Manufacturer = "Ubiquiti", Model = "U6 Lite", Ssid = "Sube-Personel", Band = WifiBand.CiftBant, MaxClients = 50, Location = sube, Subnet = subeNet });

        context.SaveChanges();

        // Bağlantılar: yalnızca iki ucu da var olan ve henüz tanımlı olmayan bağlantılar eklenir.
        void Link(string a, string b, LinkType type, int mbps, string? description = null)
        {
            if (!devices.TryGetValue(a, out var source) || !devices.TryGetValue(b, out var target)) return;
            bool exists = context.NetworkLinks.Any(l =>
                (l.SourceDeviceId == source.Id && l.TargetDeviceId == target.Id) ||
                (l.SourceDeviceId == target.Id && l.TargetDeviceId == source.Id));
            if (!exists)
                context.NetworkLinks.Add(new NetworkLink
                {
                    SourceDeviceId = source.Id, TargetDeviceId = target.Id, LinkType = type, BandwidthMbps = mbps, Description = description
                });
        }

        Link("192.168.1.254", "192.168.1.1", LinkType.Ethernet, 1000, "WAN çıkışı");
        Link("192.168.1.253", "192.168.1.1", LinkType.Ethernet, 1000, "HA yedek hattı");
        Link("192.168.1.1", "192.168.1.2", LinkType.Fiber, 10000, "Omurga");
        Link("192.168.1.2", "192.168.1.3", LinkType.Fiber, 10000);
        Link("192.168.1.2", "192.168.1.20", LinkType.Ethernet, 1000);
        Link("192.168.1.2", "10.0.10.5", LinkType.Fiber, 10000);
        Link("192.168.1.3", "10.0.10.6", LinkType.Fiber, 10000);
        Link("192.168.1.3", "10.0.10.7", LinkType.Fiber, 10000);
        Link("192.168.1.3", "10.0.10.10", LinkType.Ethernet, 1000);
        Link("192.168.1.3", "10.0.10.11", LinkType.Fiber, 10000, "Yedekleme hattı");
        Link("192.168.1.2", "192.168.20.2", LinkType.Fiber, 10000, "Ofis katı yukarı bağlantı");
        Link("192.168.1.2", "192.168.20.3", LinkType.Fiber, 10000, "Yönetim katı yukarı bağlantı");
        Link("192.168.20.3", "192.168.1.21", LinkType.Ethernet, 1000);
        Link("192.168.20.3", "192.168.1.22", LinkType.Ethernet, 2500);
        Link("192.168.20.2", "192.168.20.50", LinkType.Ethernet, 1000);
        Link("192.168.1.2", "192.168.1.30", LinkType.Kablosuz, 300, "Bina arası köprü");
        Link("192.168.1.30", "192.168.1.31", LinkType.Ethernet, 1000);
        Link("192.168.1.254", "172.16.5.254", LinkType.Vpn, 200, "Site-to-site IPsec VPN");
        Link("172.16.5.254", "172.16.5.1", LinkType.Ethernet, 1000);
        Link("172.16.5.1", "172.16.5.2", LinkType.Ethernet, 1000);
        Link("172.16.5.2", "172.16.5.20", LinkType.Ethernet, 1000);
        Link("172.16.5.2", "172.16.5.21", LinkType.Ethernet, 1000);
        Link("192.168.1.3", "10.0.10.2", LinkType.Fiber, 40000, "Sunucu rack yukarı bağlantı");
        Link("10.0.10.2", "10.0.10.12", LinkType.Ethernet, 1000);

        if (freshDatabase && devices.TryGetValue("192.168.1.20", out var ap))
        {
            context.Incidents.Add(new Incident
            {
                DeviceId = ap.Id, Title = "Wi-Fi bağlantı kopmaları",
                Description = "Ofis katında kullanıcılar öğleden sonra kablosuz bağlantının sık sık koptuğunu bildiriyor.",
                Severity = IncidentSeverity.Orta, OpenedAt = DateTime.Now.AddHours(-5)
            });
        }

        context.SaveChanges();
    }
}
