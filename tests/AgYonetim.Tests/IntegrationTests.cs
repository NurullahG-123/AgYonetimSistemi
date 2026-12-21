using Stopwatch = System.Diagnostics.Stopwatch;
using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Business.Services;
using AgYonetim.DataAccess;
using AgYonetim.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.Tests;

[Collection("Veritabanı")]
public class DatabaseSetupTests(DatabaseFixture db)
{
    [Fact]
    public void Ornek_ag_genis_veriyle_yuklenir()
    {
        // Diğer testlerin eklediği kayıtlar karışmasın diye ayrı, boş bir veritabanında ölçülür.
        var cs = $@"Server=(localdb)\MSSQLLocalDB;Database=AgYonetimDb_Test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
        var factory = new DbContextFactory(cs);
        try
        {
            DatabaseFixture.Create(cs).InitializeDatabase(seedDemoData: true);
            using var context = factory.Create();
            Assert.Equal(30, context.Devices.Count());
            Assert.Equal(5, context.Devices.Select(d => EF.Property<string>(d, "DeviceKind")).Distinct().Count());
            Assert.Equal(5, context.Locations.Count());
            Assert.Equal(5, context.Subnets.Count());
            Assert.Equal(24, context.NetworkLinks.Count());
            Assert.Equal(1, context.Incidents.Count());
            Assert.Equal(0, context.Users.Count()); // varsayılan kullanıcı/parola yok

            // Örnek cihazların hepsi kendi iş kurallarına uyar (IP, alt ağ üyeliği).
            var devices = context.Devices.Include(d => d.Subnet).ToList();
            Assert.All(devices, d => Assert.Empty(new AgYonetim.Business.Validation.DeviceValidator().Validate(d)));
            Assert.All(devices.Where(d => d.Subnet != null), d =>
                Assert.True(IpHelper.IsInSubnet(d.IpAddress, d.Subnet!.NetworkAddress, d.Subnet.PrefixLength), d.Name));
            Assert.Equal(devices.Count, devices.Select(d => d.IpAddress).Distinct().Count());
        }
        finally
        {
            DatabaseFixture.SqlConnectionPoolClear();
            using var context = factory.Create();
            context.Database.EnsureDeleted();
        }
    }

    [Fact]
    public void Baslatma_tekrar_calisinca_kayit_cogaltmaz()
    {
        int Count() { using var c = db.NewContext(); return c.Devices.Count() + c.Locations.Count() + c.Subnets.Count() + c.NetworkLinks.Count(); }
        var before = Count();
        db.Services.InitializeDatabase(seedDemoData: true);
        Assert.Equal(before, Count());
    }

    [Fact]
    public void Eski_surum_veritabani_guvenlik_tablolariyla_yukseltilir()
    {
        var cs = $@"Server=(localdb)\MSSQLLocalDB;Database=AgYonetimDb_Test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
        var factory = new DbContextFactory(cs);
        try
        {
            using (var context = factory.Create())
            {
                context.Database.EnsureCreated();
                // Önceki sürümde bu tablolar yoktu.
                context.Database.ExecuteSqlRaw("DROP TABLE [AuditLogs]; DROP TABLE [AppUsers];");
            }
            var services = DatabaseFixture.Create(cs);
            services.InitializeDatabase(seedDemoData: false);
            Assert.False(services.Auth.HasAnyUser());
            services.Auth.CreateInitialAdmin("ilk.yonetici", null, "Baslangic123");
            Assert.True(services.Auth.HasAnyUser());
        }
        finally
        {
            DatabaseFixture.SqlConnectionPoolClear();
            using var context = factory.Create();
            context.Database.EnsureDeleted();
        }
    }
}

[Collection("Veritabanı")]
public class AuthenticationTests(DatabaseFixture db)
{
    private AuthService Auth => db.Services.Auth;

    private string CreateUser(UserRole role, string password = "Gecici1234")
    {
        db.LoginAs(UserRole.Yonetici);
        var name = Unique.Name("kullanici").Replace("-", ".");
        Auth.SaveUser(new AppUser { Username = name, Role = role }, password);
        Auth.Logout();
        return name;
    }

    [Fact]
    public void Dogru_bilgilerle_giris_yapilir_ve_parola_ozeti_saklanir()
    {
        var user = Auth.Login(DatabaseFixture.OperatorUser, DatabaseFixture.OperatorPassword);
        Assert.Equal(UserRole.Operator, user.Role);
        Assert.True(db.Services.Session.IsAuthenticated);

        using var context = db.NewContext();
        var stored = context.Users.Single(u => u.Username == DatabaseFixture.OperatorUser);
        Assert.StartsWith("PBKDF2-SHA512$", stored.PasswordHash);
        Assert.DoesNotContain(DatabaseFixture.OperatorPassword, stored.PasswordHash);
        Assert.NotNull(stored.LastLoginAt);
    }

    [Fact]
    public void Kullanici_adi_buyuk_kucuk_harf_duyarsiz()
    {
        Auth.Login(DatabaseFixture.OperatorUser.ToUpperInvariant(), DatabaseFixture.OperatorPassword);
        Assert.Equal(DatabaseFixture.OperatorUser, db.Services.Session.Username);
    }

    [Fact]
    public void Hatali_parola_ve_bilinmeyen_kullanici_ayni_mesaji_alir()
    {
        Auth.Logout();
        var wrongPassword = Assert.Throws<AuthorizationException>(() => Auth.Login(DatabaseFixture.OperatorUser, "Yanlis1234"));
        var unknownUser = Assert.Throws<AuthorizationException>(() => Auth.Login("boyle.biri.yok", "Yanlis1234"));
        Assert.Equal(wrongPassword.Message, unknownUser.Message);
        Assert.False(db.Services.Session.IsAuthenticated);
    }

    [Theory]
    [InlineData("", "x")]
    [InlineData("admin.test", "")]
    [InlineData("admin' OR '1'='1", "' OR '1'='1")]
    public void Bos_veya_enjeksiyon_girdileri_reddedilir(string user, string password) =>
        Assert.Throws<AuthorizationException>(() => Auth.Login(user, password));

    [Fact]
    public void Bes_hatali_denemede_hesap_kilitlenir_dogru_parola_da_kabul_edilmez()
    {
        var name = CreateUser(UserRole.Operator);
        for (int i = 0; i < AuthService.MaxFailedAttempts; i++)
            Assert.Throws<AuthorizationException>(() => Auth.Login(name, "Yanlis1234"));

        var ex = Assert.Throws<AuthorizationException>(() => Auth.Login(name, "Gecici1234"));
        Assert.Contains("kilitlendi", ex.Message);

        // Yönetici parolayı sıfırlayınca kilit kalkar.
        db.LoginAs(UserRole.Yonetici);
        var user = Auth.GetUsers().Single(u => u.Username == name);
        Assert.True(user.IsLocked);
        Auth.SaveUser(user, "YeniParola55");
        Auth.Logout();
        Assert.Equal(name, Auth.Login(name, "YeniParola55").Username);
    }

    [Fact]
    public void Devre_disi_hesap_giris_yapamaz()
    {
        var name = CreateUser(UserRole.Operator);
        db.LoginAs(UserRole.Yonetici);
        var user = Auth.GetUsers().Single(u => u.Username == name);
        user.IsActive = false;
        Auth.SaveUser(user, null);
        Auth.Logout();
        var ex = Assert.Throws<AuthorizationException>(() => Auth.Login(name, "Gecici1234"));
        Assert.Contains("devre dışı", ex.Message);
    }

    [Fact]
    public void Ilk_yonetici_yalnizca_bir_kez_olusturulabilir() =>
        Assert.Throws<AuthorizationException>(() => Auth.CreateInitialAdmin("ikinci.yonetici", null, "Parola12345"));

    [Fact]
    public void Kullanici_kendi_parolasini_degistirir()
    {
        var name = CreateUser(UserRole.Izleyici);
        Auth.Login(name, "Gecici1234");
        Assert.Throws<AuthorizationException>(() => Auth.ChangeOwnPassword("Yanlis1234", "Yepyeni2024"));
        Assert.Throws<ValidationException>(() => Auth.ChangeOwnPassword("Gecici1234", "zayif"));
        Auth.ChangeOwnPassword("Gecici1234", "Yepyeni2024");
        Auth.Logout();
        Assert.Throws<AuthorizationException>(() => Auth.Login(name, "Gecici1234"));
        Auth.Login(name, "Yepyeni2024");
    }

    [Fact]
    public void Zayif_parola_ve_ayni_kullanici_adi_kabul_edilmez()
    {
        db.LoginAs(UserRole.Yonetici);
        Assert.Throws<ValidationException>(() => Auth.SaveUser(new AppUser { Username = Unique.Name("zayif").Replace("-", "."), Role = UserRole.Operator }, "123"));
        Assert.Throws<ValidationException>(() => Auth.SaveUser(new AppUser { Username = Unique.Name("bos").Replace("-", "."), Role = UserRole.Operator }, null));
        var ex = Assert.Throws<BusinessException>(() => Auth.SaveUser(new AppUser { Username = DatabaseFixture.OperatorUser.ToUpper(), Role = UserRole.Operator }, "Parola12345"));
        Assert.Contains("zaten", ex.Message);
    }

    [Fact]
    public void Yonetici_kendini_silemez_ve_son_yonetici_korunur()
    {
        db.LoginAs(UserRole.Yonetici);
        var me = Auth.GetUsers().Single(u => u.Username == DatabaseFixture.AdminUser);
        Assert.Throws<BusinessException>(() => Auth.DeleteUser(me));
        me.Role = UserRole.Operator;
        Assert.Throws<BusinessException>(() => Auth.SaveUser(me, null));
    }

    [Fact]
    public void Giris_denemeleri_denetim_kaydina_yazilir()
    {
        Auth.Logout();
        Assert.Throws<AuthorizationException>(() => Auth.Login(DatabaseFixture.ViewerUser, "Yanlis9999"));
        db.LoginAs(UserRole.Yonetici);
        var log = db.Services.Audit.GetRecent(50);
        Assert.Contains(log, l => l.Username == DatabaseFixture.ViewerUser && l.Action == "Giriş başarısız");
        Assert.Contains(log, l => l.Username == DatabaseFixture.AdminUser && l.Action == "Giriş");
        Assert.DoesNotContain(log, l => (l.Details ?? "").Contains("Yanlis9999"));
    }
}

[Collection("Veritabanı")]
public class AuthorizationTests(DatabaseFixture db)
{
    [Fact]
    public async Task Oturum_acilmadan_hicbir_veri_okunamaz()
    {
        db.Services.Auth.Logout();
        Assert.Throws<AuthorizationException>(() => db.Services.Devices.GetAll());
        Assert.Throws<AuthorizationException>(() => db.Services.Dashboard.GetStats());
        Assert.Throws<AuthorizationException>(() => db.Services.Incidents.GetAll());
        await Assert.ThrowsAsync<AuthorizationException>(() => db.Services.Monitoring.CheckAllAsync());
    }

    [Fact]
    public async Task Izleyici_cihaz_bilgilerine_erisemez_yalnizca_ozet_gorur()
    {
        db.LoginAs(UserRole.Izleyici);
        var stats = db.Services.Dashboard.GetStats();
        Assert.True(stats.TotalDevices > 0);

        Assert.Throws<AuthorizationException>(() => db.Services.Devices.GetAll());
        Assert.Throws<AuthorizationException>(() => db.Services.Locations.GetAll());
        Assert.Throws<AuthorizationException>(() => db.Services.Subnets.GetAll());
        Assert.Throws<AuthorizationException>(() => db.Services.Links.GetAll());
        Assert.Throws<AuthorizationException>(() => db.Services.Incidents.GetAll());
        Assert.Throws<AuthorizationException>(() => db.Services.Monitoring.GetHistory(1));
        Assert.Throws<AuthorizationException>(() => db.Services.Audit.GetRecent());
        Assert.Throws<AuthorizationException>(() => db.Services.Auth.GetUsers());
        await Assert.ThrowsAsync<AuthorizationException>(() => db.Services.Ai.AskAsync("Cihazların IP adresleri neler?"));
        await Assert.ThrowsAsync<AuthorizationException>(() => db.Services.Monitoring.CheckAllAsync());
        Assert.Throws<AuthorizationException>(() =>
            db.Services.Locations.Save(new Location { Name = Unique.Name("yetkisiz") }));
    }

    [Fact]
    public void Operator_envanteri_yonetir_ama_kullanici_ve_denetim_kaydina_erisemez()
    {
        db.LoginAs(UserRole.Operator);
        var location = new Location { Name = Unique.Name("op-konum") };
        db.Services.Locations.Save(location);
        db.Services.Locations.Delete(location);

        Assert.Throws<AuthorizationException>(() => db.Services.Auth.GetUsers());
        Assert.Throws<AuthorizationException>(() => db.Services.Audit.GetRecent());
        Assert.Throws<AuthorizationException>(() =>
            db.Services.Auth.SaveUser(new AppUser { Username = "yetki.yukselt", Role = UserRole.Yonetici }, "Parola12345"));
    }
}

[Collection("Veritabanı")]
public class InventoryRulesTests(DatabaseFixture db)
{
    private AppServices S => db.Services;

    private Location NewLocation()
    {
        var l = new Location { Name = Unique.Name("konum") };
        S.Locations.Save(l);
        return l;
    }

    private static string TestIp() { var n = Unique.Next(); return $"10.250.{n / 250 % 250}.{n % 250 + 1}"; }

    [Fact]
    public void Ayni_IP_iki_cihaza_atanamaz()
    {
        db.LoginAs(UserRole.Operator);
        var loc = NewLocation();
        var ip = TestIp();
        S.Devices.Save(new Server { Name = "A", IpAddress = ip, LocationId = loc.Id });
        var ex = Assert.Throws<BusinessException>(() => S.Devices.Save(new Server { Name = "B", IpAddress = ip, LocationId = loc.Id }));
        Assert.Contains(ip, ex.Message);
    }

    [Fact]
    public void Cihaz_IPsi_secilen_alt_aga_ait_olmali()
    {
        db.LoginAs(UserRole.Operator);
        var subnet = S.Subnets.GetAll().First(s => s.NetworkAddress == "192.168.1.0");
        var ex = Assert.Throws<BusinessException>(() =>
            S.Devices.Save(new Server { Name = "Yanlış ağ", IpAddress = TestIp(), LocationId = NewLocation().Id, SubnetId = subnet.Id }));
        Assert.Contains("alt ağına ait değil", ex.Message);
    }

    [Fact]
    public void Cakisan_alt_ag_eklenemez()
    {
        db.LoginAs(UserRole.Operator);
        var ex = Assert.Throws<BusinessException>(() =>
            S.Subnets.Save(new Subnet { Name = "Çakışan", NetworkAddress = "192.168.0.0", PrefixLength = 16 }));
        Assert.Contains("çakışıyor", ex.Message);
    }

    [Fact]
    public void Cihazi_olan_konum_silinemez()
    {
        db.LoginAs(UserRole.Operator);
        var loc = NewLocation();
        S.Devices.Save(new Server { Name = "S", IpAddress = TestIp(), LocationId = loc.Id });
        var ex = Assert.Throws<BusinessException>(() => S.Locations.Delete(loc));
        Assert.Contains("cihaz kayıtlı", ex.Message);
    }

    [Fact]
    public void Cihaz_silinince_baglantilari_ve_olaylari_da_silinir()
    {
        db.LoginAs(UserRole.Operator);
        var loc = NewLocation();
        var a = new Switch { Name = "A", IpAddress = TestIp(), LocationId = loc.Id, PortCount = 8 };
        var b = new Switch { Name = "B", IpAddress = TestIp(), LocationId = loc.Id, PortCount = 8 };
        S.Devices.Save(a);
        S.Devices.Save(b);
        S.Links.Save(new NetworkLink { SourceDeviceId = a.Id, TargetDeviceId = b.Id, BandwidthMbps = 1000 });
        S.Incidents.Save(new Incident { DeviceId = a.Id, Title = "Test olayı" });

        // Ters yönde aynı bağlantı tekrar eklenemez.
        Assert.Throws<BusinessException>(() => S.Links.Save(new NetworkLink { SourceDeviceId = b.Id, TargetDeviceId = a.Id, BandwidthMbps = 100 }));

        S.Devices.Delete(a);
        using var context = db.NewContext();
        Assert.False(context.NetworkLinks.Any(l => l.SourceDeviceId == a.Id || l.TargetDeviceId == a.Id));
        Assert.False(context.Incidents.Any(i => i.DeviceId == a.Id));
        Assert.True(context.Devices.Any(d => d.Id == b.Id));
    }

    [Fact]
    public void Tum_cihaz_turleri_kaydedilip_dogru_turde_okunur()
    {
        db.LoginAs(UserRole.Operator);
        var loc = NewLocation();
        foreach (var type in DeviceService.DeviceFactories.Keys)
        {
            var device = DeviceService.Create(type);
            device.Name = $"{type} test";
            device.IpAddress = TestIp();
            device.LocationId = loc.Id;
            S.Devices.Save(device);
            var loaded = S.Devices.GetById(device.Id)!;
            Assert.Equal(device.GetType(), loaded.GetType());
            Assert.Equal(type, loaded.DeviceType);
        }
        Assert.Throws<ArgumentException>(() => DeviceService.Create("Tost makinesi"));
    }

    [Fact]
    public void Olay_cozulunce_zaman_damgasi_yazilir_ve_iki_kez_cozulemez()
    {
        db.LoginAs(UserRole.Operator);
        var device = S.Devices.GetAll().First();
        var incident = new Incident { DeviceId = device.Id, Title = "Çözülecek olay", Severity = IncidentSeverity.Dusuk };
        S.Incidents.Save(incident);
        S.Incidents.Resolve(incident);
        var loaded = S.Incidents.GetById(incident.Id)!;
        Assert.Equal(IncidentStatus.Cozuldu, loaded.Status);
        Assert.NotNull(loaded.ResolvedAt);
        Assert.Throws<BusinessException>(() => S.Incidents.Resolve(loaded));
    }

    [Fact]
    public void Kayit_degisiklikleri_kullanici_adiyla_denetlenir()
    {
        db.LoginAs(UserRole.Operator);
        var loc = new Location { Name = Unique.Name("denetim") };
        S.Locations.Save(loc);
        loc.Description = "güncellendi";
        S.Locations.Save(loc);
        S.Locations.Delete(loc);

        db.LoginAs(UserRole.Yonetici);
        var log = S.Audit.GetRecent(100).Where(l => l.Details == loc.Name).ToList();
        Assert.Contains(log, l => l.Action == "Konum eklendi" && l.Username == DatabaseFixture.OperatorUser);
        Assert.Contains(log, l => l.Action == "Konum güncellendi");
        Assert.Contains(log, l => l.Action == "Konum silindi");
    }
}

[Collection("Veritabanı")]
public class MonitoringTests(DatabaseFixture db)
{
    [Fact]
    public async Task Yuzlerce_cihaz_paralel_izlenir_ve_cevrimdisi_cihazlara_bir_kez_olay_acilir()
    {
        db.LoginAs(UserRole.Operator);
        var s = db.Services;
        var location = new Location { Name = Unique.Name("izleme") };
        s.Locations.Save(location);

        // 127.0.0.0/8 bloğunun tamamı yerel makineye döner: 120 "çevrimiçi" cihaz.
        // 192.0.2.0/24 (TEST-NET-1) hiçbir zaman yanıt vermez: 12 "çevrimdışı" cihaz.
        var block = Unique.Next() % 200 + 20;
        var online = Enumerable.Range(1, 120).Select(i => (Device)new Server { Name = $"Yük testi {i}", IpAddress = $"127.{block}.0.{i}", LocationId = location.Id }).ToList();
        var offline = Enumerable.Range(1, 12).Select(i => (Device)new Switch { Name = $"Ulaşılamaz {i}", IpAddress = $"192.0.2.{block % 20 * 12 + i}", LocationId = location.Id, PortCount = 8 }).ToList();
        var maintenance = new Firewall { Name = "Bakımdaki FW", IpAddress = $"192.0.2.{250 - block % 5}", LocationId = location.Id, Status = DeviceStatus.Bakimda };
        foreach (var d in online.Concat(offline).Append(maintenance)) s.Devices.Save(d);
        var ids = online.Concat(offline).Append(maintenance).Select(d => d.Id).ToHashSet();

        var changed = new List<PingResult>();
        s.Monitoring.DeviceStatusChanged += (_, r) => { lock (changed) changed.Add(r); };

        var watch = Stopwatch.StartNew();
        var results = await s.Monitoring.CheckAllAsync();
        watch.Stop();

        var mine = results.Where(r => ids.Contains(r.Device.Id)).ToList();
        Assert.Equal(133, mine.Count);
        Assert.All(mine.Where(r => online.Any(o => o.Id == r.Device.Id)), r => Assert.True(r.Success));
        Assert.All(mine.Where(r => offline.Any(o => o.Id == r.Device.Id)), r => Assert.False(r.Success));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), $"İzleme çok uzun sürdü: {watch.Elapsed}");

        var stored = s.Devices.GetAll().Where(d => ids.Contains(d.Id)).ToList();
        Assert.All(stored.Where(d => online.Any(o => o.Id == d.Id)), d => Assert.Equal(DeviceStatus.Cevrimici, d.Status));
        Assert.All(stored.Where(d => offline.Any(o => o.Id == d.Id)), d => Assert.Equal(DeviceStatus.Cevrimdisi, d.Status));
        Assert.Equal(DeviceStatus.Bakimda, stored.Single(d => d.Id == maintenance.Id).Status);
        Assert.Equal(132, changed.Count(r => ids.Contains(r.Device.Id)));

        int AutoIncidents() { using var c = db.NewContext(); return c.Incidents.Count(i => ids.Contains(i.DeviceId) && i.IsAutomatic); }
        Assert.Equal(12, AutoIncidents());

        // İkinci turda çevrimdışı cihazlar için yeni olay açılmaz.
        await s.Monitoring.CheckAllAsync();
        Assert.Equal(12, AutoIncidents());
        Assert.True(s.Monitoring.GetHistory(online[0].Id).Count >= 2);

        // Olay önem derecesi cihaz türüne göre belirlenir (Switch → Yüksek).
        using var context = db.NewContext();
        Assert.All(context.Incidents.Where(i => ids.Contains(i.DeviceId)).ToList(), i => Assert.Equal(IncidentSeverity.Yuksek, i.Severity));

        // Pano istatistikleri veritabanıyla tutarlı.
        var stats = s.Dashboard.GetStats();
        var all = s.Devices.GetAll();
        Assert.Equal(all.Count, stats.TotalDevices);
        Assert.Equal(all.Count(d => d.Status == DeviceStatus.Cevrimici), stats.OnlineDevices);
        Assert.Equal(all.Count(d => d.Status == DeviceStatus.Cevrimdisi), stats.OfflineDevices);
        Assert.Equal(stats.TotalDevices, stats.ByStatus.Values.Sum());
        Assert.Equal(stats.TotalDevices, stats.ByLocation.Values.Sum());
        Assert.Equal(stats.OpenIncidents, stats.OpenIncidentsBySeverity.Values.Sum());

        // Testin eklediği cihazlar temizlenir (diğer testleri etkilemesin).
        foreach (var d in stored) s.Devices.Delete(d);
        s.Locations.Delete(location);
    }
}

[Collection("Veritabanı")]
public class AiServiceTests(DatabaseFixture db)
{
    [Fact]
    public async Task Soru_ag_baglamiyla_gonderilir_IP_adresleri_gizlenir()
    {
        db.LoginAs(UserRole.Operator);
        var answer = await db.Services.Ai.AskAsync("192.168.1.1 neden yavaş?");
        Assert.Equal(db.Ai.Answer, answer);

        var prompt = db.Ai.Prompts[^1];
        Assert.Contains("AĞ DURUMU", prompt);
        Assert.Contains("Çekirdek Router", prompt);
        Assert.DoesNotMatch(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", prompt);
        Assert.Contains("[IP gizli]", prompt);
        Assert.DoesNotContain("00:1A:2B", prompt); // MAC adresleri gönderilmez
    }

    [Fact]
    public async Task Olay_analizi_oneriyi_olaya_kaydeder()
    {
        db.LoginAs(UserRole.Operator);
        var device = db.Services.Devices.GetAll().First(d => d.DeviceType == "Router");
        var incident = new Incident { DeviceId = device.Id, Title = "Router yanıt vermiyor", Severity = IncidentSeverity.Kritik };
        db.Services.Incidents.Save(incident);

        await db.Services.Ai.AnalyzeIncidentAsync(incident);
        Assert.Equal(db.Ai.Answer, db.Services.Incidents.GetById(incident.Id)!.AiSuggestion);
        Assert.Contains("Router yanıt vermiyor", db.Ai.Prompts[^1]);
    }

    [Fact]
    public async Task Bos_ve_cok_uzun_soru_reddedilir()
    {
        db.LoginAs(UserRole.Operator);
        await Assert.ThrowsAsync<BusinessException>(() => db.Services.Ai.AskAsync("   "));
        await Assert.ThrowsAsync<BusinessException>(() => db.Services.Ai.AskAsync(new string('a', 2001)));
    }

    [Fact]
    public void IP_paylasimi_ayarla_acilabilir()
    {
        var shared = new AgYonetim.Business.AI.NetworkAiService(db.Ai, null!, null!, null!, null!, db.Services.Session, db.Services.Audit, shareIpAddresses: true);
        Assert.Equal("10.0.0.1", shared.Protect("10.0.0.1"));
        Assert.Equal("[IP gizli]", db.Services.Ai.Protect("10.0.0.1"));
    }
}
