using System.Net;
using System.Text;
using AgYonetim.Business;
using AgYonetim.Business.AI;
using AgYonetim.Business.Security;
using AgYonetim.Business.Validation;
using AgYonetim.Entities;

namespace AgYonetim.Tests;

public class IpHelperTests
{
    [Theory]
    [InlineData("192.168.1.10", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("255.255.255.255", true)]
    [InlineData("256.1.1.1", false)]
    [InlineData("1", false)]
    [InlineData("1.2.3", false)]
    [InlineData("1.2.3.4.5", false)]
    [InlineData("a.b.c.d", false)]
    [InlineData("1.2.3.-4", false)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    [InlineData("192.168.1.10; del *", false)]
    public void IPv4_dogrulama(string? ip, bool expected) => Assert.Equal(expected, IpHelper.IsValidIPv4(ip));

    [Theory]
    [InlineData("00:1A:2B:3C:4D:5E", true)]
    [InlineData("00-1a-2b-3c-4d-5e", true)]
    [InlineData("001A2B3C4D5E", false)]
    [InlineData("00:1A:2B:3C:4D", false)]
    [InlineData("GG:1A:2B:3C:4D:5E", false)]
    public void MAC_dogrulama(string mac, bool expected) => Assert.Equal(expected, IpHelper.IsValidMac(mac));

    [Fact]
    public void MAC_normalize_edilir() => Assert.Equal("00:1A:2B:3C:4D:5E", IpHelper.NormalizeMac("00-1a-2b-3c-4d-5e"));

    [Theory]
    [InlineData("192.168.1.77", "192.168.1.0", 24, true)]
    [InlineData("192.168.2.1", "192.168.1.0", 24, false)]
    [InlineData("10.1.200.3", "10.0.0.0", 8, true)]
    [InlineData("8.8.8.8", "0.0.0.0", 0, true)]
    [InlineData("172.16.5.1", "172.16.5.1", 32, true)]
    [InlineData("172.16.5.2", "172.16.5.1", 32, false)]
    public void Alt_ag_uyeligi(string ip, string network, int prefix, bool expected) =>
        Assert.Equal(expected, IpHelper.IsInSubnet(ip, network, prefix));

    [Theory]
    [InlineData("192.168.1.0", 24, true)]
    [InlineData("192.168.1.5", 24, false)]
    [InlineData("10.0.0.0", 8, true)]
    public void Ag_adresi_kontrolu(string ip, int prefix, bool expected) => Assert.Equal(expected, IpHelper.IsNetworkAddress(ip, prefix));
}

public class ValidatorTests
{
    [Fact]
    public void Gecerli_cihaz_hatasiz()
    {
        var device = new Switch { Name = "SW", IpAddress = "10.0.0.2", LocationId = 1, PortCount = 24 };
        Assert.Empty(new DeviceValidator().Validate(device));
    }

    [Fact]
    public void Gecersiz_cihaz_tum_hatalari_doner()
    {
        var device = new Switch { Name = " ", IpAddress = "999.1.1.1", MacAddress = "xx", LocationId = 0, PortCount = 0 };
        var errors = new DeviceValidator().Validate(device);
        Assert.Contains(errors, e => e.Contains("Cihaz adı"));
        Assert.Contains(errors, e => e.Contains("IP adresi"));
        Assert.Contains(errors, e => e.Contains("MAC"));
        Assert.Contains(errors, e => e.Contains("konum"));
        Assert.Contains(errors, e => e.Contains("port sayısı"));
    }

    [Theory]
    [InlineData(typeof(Router))]
    [InlineData(typeof(AccessPoint))]
    [InlineData(typeof(Firewall))]
    public void Ture_ozgu_kurallar(Type type)
    {
        Device device = type.Name switch
        {
            nameof(Router) => new Router { WanPortCount = 99 },
            nameof(AccessPoint) => new AccessPoint { MaxClients = 0, Ssid = new string('x', 40) },
            _ => new Firewall { PolicyCount = -1 }
        };
        device.Name = "X"; device.IpAddress = "10.0.0.1"; device.LocationId = 1;
        Assert.NotEmpty(new DeviceValidator().Validate(device));
    }

    [Fact]
    public void Alt_ag_kurallari()
    {
        var errors = new SubnetValidator().Validate(new Subnet
        {
            Name = "N", NetworkAddress = "192.168.1.5", PrefixLength = 24, VlanId = 5000, Gateway = "10.0.0.1"
        });
        Assert.Contains(errors, e => e.Contains("ağ adresi değil"));
        Assert.Contains(errors, e => e.Contains("VLAN"));
        Assert.Contains(errors, e => e.Contains("Ağ geçidi"));
    }

    [Fact]
    public void Baglanti_kendine_baglanamaz()
    {
        var errors = new NetworkLinkValidator().Validate(new NetworkLink { SourceDeviceId = 3, TargetDeviceId = 3, BandwidthMbps = 0 });
        Assert.Contains(errors, e => e.Contains("kendisine"));
        Assert.Contains(errors, e => e.Contains("Bant genişliği"));
    }

    [Fact]
    public void Olay_gelecekte_acilamaz()
    {
        var errors = new IncidentValidator().Validate(new Incident { Title = "T", DeviceId = 1, OpenedAt = DateTime.Now.AddDays(1) });
        Assert.Contains(errors, e => e.Contains("gelecekte"));
    }

    [Theory]
    [InlineData("ab", false)]
    [InlineData("ayse.yilmaz", true)]
    [InlineData("ayşe", false)]
    [InlineData("admin'--", false)]
    [InlineData("user name", false)]
    public void Kullanici_adi_kurallari(string username, bool valid) =>
        Assert.Equal(valid, new UserValidator().Validate(new AppUser { Username = username }).Count == 0);
}

public class PasswordSecurityTests
{
    [Fact]
    public void Ozet_dogrulanir_ve_duz_parola_icermez()
    {
        var hash = PasswordHasher.Hash("Gizli1234", 1000);
        Assert.StartsWith("PBKDF2-SHA512$1000$", hash);
        Assert.DoesNotContain("Gizli1234", hash);
        Assert.True(PasswordHasher.Verify("Gizli1234", hash));
        Assert.False(PasswordHasher.Verify("gizli1234", hash));
        Assert.False(PasswordHasher.Verify("", hash));
    }

    [Fact]
    public void Ayni_parola_farkli_tuzla_farkli_ozet_uretir() =>
        Assert.NotEqual(PasswordHasher.Hash("Gizli1234", 1000), PasswordHasher.Hash("Gizli1234", 1000));

    [Fact]
    public void Varsayilan_iterasyon_OWASP_onerisine_uygun() =>
        Assert.StartsWith($"PBKDF2-SHA512${PasswordHasher.DefaultIterations}$", PasswordHasher.Hash("Gizli1234"));

    [Theory]
    [InlineData("")]
    [InlineData("duz-metin-parola")]
    [InlineData("PBKDF2-SHA512$abc$xxx$yyy")]
    [InlineData("PBKDF2-SHA512$1000$!!!$???")]
    [InlineData("MD5$1$a$b")]
    public void Bozuk_ozet_reddedilir(string stored) => Assert.False(PasswordHasher.Verify("Gizli1234", stored));

    [Theory]
    [InlineData("kisa1", false)]
    [InlineData("sadeceharf", false)]
    [InlineData("12345678", false)]
    [InlineData("ayse.yilmaz1", false)] // kullanıcı adını içeriyor
    [InlineData("GuvenliParola9", true)]
    public void Parola_politikasi(string password, bool valid) =>
        Assert.Equal(valid, AuthService.CheckPasswordPolicy(password, "ayse.yilmaz").Count == 0);
}

public class RolePermissionTests
{
    [Fact]
    public void Izleyici_yalnizca_panoyu_gorur()
    {
        Assert.Equal([Permission.ViewDashboard], RolePermissions.For(UserRole.Izleyici));
        Assert.False(RolePermissions.Has(UserRole.Izleyici, Permission.ViewInventory));
    }

    [Fact]
    public void Operator_kullanici_yonetemez_denetim_kaydini_goremez()
    {
        Assert.True(RolePermissions.Has(UserRole.Operator, Permission.EditInventory));
        Assert.True(RolePermissions.Has(UserRole.Operator, Permission.UseAi));
        Assert.False(RolePermissions.Has(UserRole.Operator, Permission.ManageUsers));
        Assert.False(RolePermissions.Has(UserRole.Operator, Permission.ViewAuditLog));
    }

    [Fact]
    public void Yonetici_tum_yetkilere_sahip() =>
        Assert.All(Enum.GetValues<Permission>(), p => Assert.True(RolePermissions.Has(UserRole.Yonetici, p)));

    [Fact]
    public void Oturum_yoksa_hicbir_yetki_yok()
    {
        var session = new UserSession();
        Assert.All(Enum.GetValues<Permission>(), p => Assert.False(session.Can(p)));
        Assert.Throws<AuthorizationException>(() => session.Demand(Permission.ViewDashboard));
    }
}

public class DeviceModelTests
{
    [Fact]
    public void Ping_sonucu_durumu_gunceller()
    {
        var d = new Server { Name = "S", IpAddress = "10.0.0.1" };
        var now = DateTime.Now;
        d.ApplyPingResult(true, 12, now);
        Assert.Equal(DeviceStatus.Cevrimici, d.Status);
        Assert.Equal(12, d.LastLatencyMs);
        Assert.Equal(now, d.LastSeenAt);

        d.ApplyPingResult(false, null, now.AddMinutes(1));
        Assert.Equal(DeviceStatus.Cevrimdisi, d.Status);
        Assert.Equal(now, d.LastSeenAt); // son görülme korunur
    }

    [Fact]
    public void Bakimdaki_cihazin_durumu_degismez()
    {
        var d = new Firewall { Status = DeviceStatus.Bakimda };
        d.ApplyPingResult(false, null, DateTime.Now);
        Assert.Equal(DeviceStatus.Bakimda, d.Status);
    }

    [Fact]
    public void Cok_bicimlilik_tur_adi_ve_ariza_onemi()
    {
        Device[] devices = [new Router(), new Switch(), new Firewall(), new AccessPoint(), new Server()];
        Assert.Equal(5, devices.Select(d => d.DeviceType).Distinct().Count());
        Assert.All(devices, d => Assert.True(Enum.IsDefined(d.OutageSeverity)));
    }

    [Theory]
    [InlineData(24, 254)]
    [InlineData(30, 2)]
    [InlineData(31, 2)]
    [InlineData(32, 1)]
    public void Kullanilabilir_host_sayisi(int prefix, long expected) =>
        Assert.Equal(expected, new Subnet { NetworkAddress = "10.0.0.0", PrefixLength = prefix }.UsableHostCount);

    [Fact]
    public void Kullanici_kilit_durumu()
    {
        var user = new AppUser { LockoutEnd = DateTime.Now.AddMinutes(1) };
        Assert.True(user.IsLockedOut(DateTime.Now));
        Assert.False(user.IsLockedOut(DateTime.Now.AddMinutes(2)));
    }
}

public class GeminiAssistantTests
{
    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static readonly ChatMessage[] Question = [new(ChatRole.User, "merhaba")];

    [Fact]
    public async Task Anahtar_yoksa_istek_gonderilmez()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");
        var ai = new GeminiAssistant(null, "gemini-test", new HttpClient(handler));
        Assert.False(ai.IsConfigured);
        await Assert.ThrowsAsync<AiException>(() => ai.GenerateAsync("s", Question));
        Assert.Null(handler.Request);
    }

    [Fact]
    public async Task Basarili_yanit_okunur_ve_anahtar_URLde_degil_basliktadir()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Merhaba! "},{"text":"Nasıl yardımcı olabilirim?"}]}}]}""");
        var ai = new GeminiAssistant("GIZLI-ANAHTAR", "gemini-test", new HttpClient(handler));
        var answer = await ai.GenerateAsync("sistem", Question);
        Assert.Equal("Merhaba! Nasıl yardımcı olabilirim?", answer);
        Assert.DoesNotContain("GIZLI-ANAHTAR", handler.Request!.RequestUri!.ToString());
        Assert.Equal("GIZLI-ANAHTAR", handler.Request.Headers.GetValues("x-goog-api-key").Single());
        Assert.Equal("https", handler.Request.RequestUri.Scheme);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "kota")]
    [InlineData(HttpStatusCode.Unauthorized, "API anahtarı")]
    [InlineData(HttpStatusCode.NotFound, "modeli bulunamadı")]
    [InlineData(HttpStatusCode.InternalServerError, "500")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "yoğun")]
    public async Task Hata_kodlari_anlasilir_mesaja_cevrilir(HttpStatusCode status, string expected)
    {
        var ai = new GeminiAssistant("k", "gemini-test", new HttpClient(new FakeHandler(status, """{"error":{"message":"x"}}""")));
        var ex = await Assert.ThrowsAsync<AiException>(() => ai.GenerateAsync("s", Question));
        Assert.Contains(expected, ex.Message);
    }

    private sealed class BusyThenOkHandler : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Urls.Add(request.RequestUri!.ToString());
            var busy = Urls.Count == 1;
            var body = busy ? """{"error":{"message":"overloaded"}}""" : """{"candidates":[{"content":{"parts":[{"text":"tamam"}]}}]}""";
            return Task.FromResult(new HttpResponseMessage(busy ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
            { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public async Task Model_yogunsa_yedek_modelle_tekrar_denenir()
    {
        var handler = new BusyThenOkHandler();
        var ai = new GeminiAssistant("k", "gemini-test", new HttpClient(handler));
        Assert.Equal("tamam", await ai.GenerateAsync("s", Question));
        Assert.Equal(2, handler.Urls.Count);
        Assert.Contains(GeminiAssistant.FallbackModel, handler.Urls[1]);
    }

    [Theory]
    [InlineData("../../v1/other")]
    [InlineData("model?key=x")]
    [InlineData("model#x")]
    public async Task Gecersiz_model_adi_reddedilir(string model)
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");
        var ai = new GeminiAssistant("k", model, new HttpClient(handler));
        await Assert.ThrowsAsync<AiException>(() => ai.GenerateAsync("s", Question));
        Assert.Null(handler.Request);
    }
}
