# Ağ Yönetim Sistemi

Kurumsal bir ağdaki **cihazları, konumları, alt ağları ve cihazlar arası bağlantıları** yöneten, cihazlara **ping atarak durumlarını izleyen**, arızalar için **olay kaydı** tutan ve **yapay zeka asistanı** ile sorun giderme önerisi üreten bir Windows masaüstü uygulaması.

> Nesne Tabanlı Programlama dersi dönem projesi (bireysel).

## Özellikler

| Modül | Açıklama |
|---|---|
| **Pano** | Toplam / çevrimiçi / çevrimdışı cihaz, açık olay ve ortalama gecikme kutucukları; durum, tür, önem ve konum grafikleri |
| **Cihazlar** | Router, Switch, Firewall, Erişim Noktası ve Sunucu için ekle / listele / güncelle / sil. Türe göre değişen düzenleme formu, renkli durum sütunu, seçili cihazın gecikme geçmişi grafiği |
| **Konumlar / Alt Ağlar** | CRUD. Alt ağ çakışma kontrolü, ağ adresi ve ağ geçidi doğrulaması, kullanılabilir host sayısı hesabı |
| **Topoloji** | Cihazların ve bağlantıların grafik ağ haritası: duruma göre renk, yakınlaştırma/kaydırma, sürükleyip konumlandırma (veritabanında saklanır), otomatik yerleşim, çift tıkla düzenleme |
| **Bağlantılar** | Cihazlar arası bağlantı listesi (Ethernet, Fiber, Kablosuz, VPN). Kendine ve tekrar eden bağlantı engellenir |
| **İzleme** | Tüm cihazlara paralel ICMP ping, otomatik izleme zamanlayıcısı, durum değişince bildirim, çevrimdışı olan cihaz için **otomatik olay kaydı** |
| **SNMP İzleme** | SNMP v2c ile CPU, çalışma süresi, port durumu, port başına gelen/giden trafik ve doluluk; 10 sn'lik canlı izleme ve CPU geçmişi grafiği. Otomatik izleme SNMP açık cihazları da okur |
| **Ağ Taraması** | Seçilen alt ağı (en fazla /22) ping ile tarar; ad (DNS/SNMP), MAC ve tür tahminiyle listeler, seçilenleri envantere ekler |
| **Olaylar** | Arıza kayıtları, önem/durum takibi, "Çözüldü" işaretleme, **AI ile analiz** (kök neden + çözüm adımları olaya kaydedilir) |
| **AI Asistan** | Ağın güncel envanteri, bağlantıları ve açık olayları bağlam olarak gönderilen sohbet asistanı; tek tıkla "Ağ sağlık özeti" |
| **Rapor** | Her listeyi Excel (XLSX) ve PDF olarak dışa aktarma (PDF: yatay A4, başlık, tarih, kullanıcı ve sayfa numarası), yazdırma önizlemesi |
| **Güvenlik** | Kullanıcı girişi, rol tabanlı yetki (Yönetici / Operatör / İzleyici), PBKDF2 parola özeti, hesap kilitleme, oturum zaman aşımı, denetim kaydı |
| **Kullanıcılar** | Yönetici; kullanıcı ekler, rol atar, devre dışı bırakır, parola sıfırlar. **Denetim Kaydı** ekranında girişler ve tüm değişiklikler görülür |

## Kullanılan teknolojiler

- **Visual Studio 2026**, **C#**, **.NET 10** (Windows Forms)
- **DevExpress WinForms 26.1**: FluentDesignForm, WXI teması (5 renk paleti), GridControl, LayoutControl, LookUpEdit, ChartControl, AlertControl, SplashScreenManager, Excel/PDF dışa aktarma ve yazdırma. Gezinme menüsü, pano kartları ve topoloji haritası GDI+ ile yazılmış özel kontrollerdir
- **SQL Server LocalDB** + **Entity Framework Core 10** (Code First, `EnsureCreated`)
- **Google Gemini API**: `HttpClient` ile REST çağrısı (yapay zeka asistanı ve olay analizi)
- **System.Net.NetworkInformation.Ping**: cihaz erişilebilirlik kontrolü ve ağ taraması
- **[SharpSnmpLib](https://github.com/lextudio/sharpsnmplib)** (MIT): SNMP v2c ile okuma

## Mimari

Uygulama katmanlı yapıdadır. Her katman yalnızca bir alttakini tanır:

```
AgYonetim.UI          → DevExpress formları ve modüller (arayüz)
AgYonetim.Business    → Servisler, doğrulama, iş kuralları, yetki/oturum, izleme, yapay zeka
AgYonetim.DataAccess  → EF Core DbContext, generic repository
AgYonetim.Entities    → Varlık sınıfları (domain modeli)
```

### OOP kavramlarının kullanıldığı yerler

| Kavram | Nerede |
|---|---|
| **Kalıtım** | `Device` soyut sınıfından `Router`, `Switch`, `Firewall`, `AccessPoint`, `Server`; `BaseEntity` tüm varlıkların atası; `ServiceBase<T>`, `ValidatorBase<T>`, `GridModuleBase<T>`, `EditFormBase` |
| **Çok biçimlilik** | `Device.DeviceType` (abstract), `GetDetails()` ve `OutageSeverity` (virtual/override); arayüzde tüm cihazlar tek bir `List<Device>` içinde listelenir |
| **Soyut sınıf / arayüz** | `IMonitorable`, `IRepository<T>`, `IValidator<T>`, `ICrudService<T>`, `IAiAssistant`, `IDbContextFactory` |
| **Kapsülleme** | `Subnet.PrefixLength` setter'ında aralık kontrolü, `Incident.Resolve()` durum geçişi, `private` alanlar ve salt okunur hesaplanan özellikler (`Cidr`, `UsableHostCount`, `IsOpen`) |
| **Generic yapılar** | `Repository<T>`, `ServiceBase<T>`, `GridModuleBase<T>`, `Ui.FillEnum<T>()` |
| **Koleksiyonlar** | `List<T>`, `Dictionary<string, Func<Device>>` (cihaz fabrikası), LINQ gruplamaları (pano istatistikleri) |
| **İstisna yönetimi** | `BusinessException`, `ValidationException`, `AiException`; `ServiceBase.Execute` SQL hata kodlarını anlamlı mesajlara çevirir; arayüzde `Ui.Run` / `Ui.RunAsync` |
| **Tasarım kalıpları** | Template Method (`ServiceBase.Save`, `EditFormBase`), Repository, Factory (`DeviceService.Create`), Observer (`MonitoringService.DeviceStatusChanged` olayı) |

## Veritabanı tasarımı

```mermaid
erDiagram
    Locations ||--o{ Devices : "barındırır"
    Subnets |o--o{ Devices : "içerir"
    Devices ||--o{ NetworkLinks : "kaynak"
    Devices ||--o{ NetworkLinks : "hedef"
    Devices ||--o{ Incidents : "sahip"
    Devices ||--o{ PingLogs : "ölçülür"
    Devices ||--o{ SnmpLogs : "SNMP ile okunur"

    Locations { int Id PK  string Name UK  string Address  string Description }
    Subnets { int Id PK  string Name  string NetworkAddress  int PrefixLength  int VlanId  string Gateway }
    Devices { int Id PK  string DeviceKind "TPH ayırıcı"  string Name  string IpAddress UK  string MacAddress  int Status  int LocationId FK  int SubnetId FK  bool SnmpEnabled  string SnmpCommunity  int SnmpPort  float MapX  float MapY }
    NetworkLinks { int Id PK  int SourceDeviceId FK  int TargetDeviceId FK  int LinkType  int BandwidthMbps }
    Incidents { int Id PK  int DeviceId FK  string Title  int Severity  int Status  datetime OpenedAt  string AiSuggestion }
    PingLogs { int Id PK  int DeviceId FK  datetime CheckedAt  bool Success  long RoundtripMs }
    SnmpLogs { int Id PK  int DeviceId FK  datetime CheckedAt  float CpuPercent  float InMbps  float OutMbps }
    AppUsers { int Id PK  string Username UK  string PasswordHash "PBKDF2"  int Role  bool IsActive  int FailedLoginCount  datetime LockoutEnd }
    AuditLogs { int Id PK  string Username  string Action  string Details  datetime CreatedAt }
```

- Cihaz türleri **Table-per-Hierarchy** ile tek `Devices` tablosunda, `DeviceKind` sütunuyla ayrılır.
- Konumu kullanılan cihaz varken konum silinemez (`Restrict`). Alt ağ silinince cihazların alt ağı boşaltılır (`SetNull`). Cihaz silinince olayları ve ping kayıtları da silinir (`Cascade`), bağlantıları ise servis katmanında bir transaction içinde silinir.
- 7 günden eski ping ve SNMP kayıtları otomatik temizlenir.

## Kurulum ve çalıştırma

**Gereksinimler:** Visual Studio 2026 (".NET masaüstü geliştirme" ve "Veri depolama ve işleme" iş yükleri, SQL Server LocalDB dahil), DevExpress WinForms 26.1 (deneme veya lisanslı) ve .NET 10 SDK.

1. Repoyu klonlayın:
   ```
   git clone https://github.com/NurullahG-123/AgYonetimSistemi.git
   ```
2. `AgYonetimSistemi.slnx` dosyasını Visual Studio 2026 ile açın.
3. *(İsteğe bağlı)* `src/AgYonetim.UI/appsettings.example.json` dosyasını aynı klasöre `appsettings.json` adıyla kopyalayın ve değerleri düzenleyin. Dosya yoksa varsayılan LocalDB bağlantısı kullanılır.
4. `AgYonetim.UI` projesini başlangıç projesi yapıp **F5** ile çalıştırın. İlk açılışta `AgYonetimDb` veritabanı oluşturulur ve 5 konum, 5 alt ağ, 30 cihaz ve 24 bağlantıdan oluşan örnek ağla doldurulur.
5. İlk açılışta **yönetici hesabı oluşturma** ekranı gelir (uygulamada varsayılan kullanıcı/parola yoktur). Diğer kullanıcıları **Yönetim → Kullanıcılar** ekranından ekleyin.

Terminalden çalıştırmak için: `dotnet run --project src\AgYonetim.UI`

### Kurulum dosyası (setup.exe)

Kurulum paketi [Inno Setup 6](https://jrsoftware.org/isinfo.php) ile üretilir. Uygulama .NET çalışma zamanıyla birlikte (self-contained) paketlendiği için hedef bilgisayarda .NET kurulu olması gerekmez; yalnızca **SQL Server Express LocalDB** gerekir (yoksa kurulum sonunda uyarı verilir).

```
winget install JRSoftware.InnoSetup
powershell -ExecutionPolicy Bypass -File installer\build-setup.ps1
```

Çıktı: `installer\Output\AgYonetimSistemi_Setup_1.1.0.exe`. Kurulum yönetici yetkisi istemez; masaüstü kısayolu isteğe bağlıdır ve Denetim Masası'ndan kaldırılabilir.

### Testler

`tests/AgYonetim.Tests` projesinde 128 otomatik test (xUnit) bulunur. Veritabanı testleri her çalıştırmada LocalDB üzerinde **ayrı bir test veritabanı** oluşturur ve sonunda siler; asıl veritabanına dokunulmaz.

```
dotnet test
```

### Yapay zeka ayarı

1. [Google AI Studio](https://aistudio.google.com/apikey) üzerinden ücretsiz bir Gemini API anahtarı alın.
2. Anahtarı aşağıdaki yollardan biriyle tanımlayın:
   - `appsettings.json` → `"Gemini": { "ApiKey": "..." }`, **veya**
   - ortam değişkeni: `setx GEMINI_API_KEY "anahtarınız"` (sonra Visual Studio'yu yeniden başlatın).
3. Model adı `Gemini:Model` ile değiştirilebilir (varsayılan `gemini-flash-lite-latest`).

> `appsettings.json` `.gitignore` ile repodan hariç tutulur. API anahtarı ve bağlantı dizesi repoya yüklenmez.
> Gizlilik için IP adresleri yapay zekaya gönderilmeden önce `[IP gizli]` olarak maskelenir; göndermek için `"Gemini": { "ShareIpAddresses": true }`.

### SNMP ayarı

1. İzlenecek cihazda SNMP v2c'yi **salt okunur** bir topluluk adıyla açın ve bu bilgisayarın IP'sine izin verin.
2. **Cihazlar → Düzenle → SNMP** bölümünde izlemeyi açıp topluluk adını girin, sonra **SNMP İzleme** ekranını açın. Trafik hızı iki okuma arasındaki farktan hesaplandığı için ikinci okumada görünür.

**Gerçek cihaz yoksa:** `tools/SnmpSimulator` bu bilgisayarın gerçek CPU/trafik değerlerini (`127.0.0.1`) ve üç sanal cihazı (`127.0.0.11` switch, `.12` router, `.13` firewall) SNMP v2c ile sunar. Topluluk adı `simulasyon`, port 161; yalnızca bu bilgisayardan erişilir.

```
dotnet run --project tools\SnmpSimulator
```

> SNMP v2c topluluk adını ağ üzerinde şifresiz gönderir; uygulama da onu veritabanında düz metin saklar. Yazma yetkisi olan veya başka yerde kullanılan bir parola girmeyin.

## Güvenlik

| Önlem | Ayrıntı |
|---|---|
| **Kimlik doğrulama** | Uygulama giriş yapılmadan açılmaz. İlk açılışta yönetici hesabı oluşturulur; varsayılan parola yoktur |
| **Parola saklama** | PBKDF2-HMAC-SHA512, 210.000 iterasyon, kullanıcıya özel 16 bayt rastgele tuz; sabit süreli karşılaştırma |
| **Parola politikası** | En az 8 karakter, harf + rakam, kullanıcı adını içeremez |
| **Kaba kuvvete karşı** | 5 hatalı girişte hesap 5 dakika kilitlenir; hatalı parola ve bilinmeyen kullanıcı aynı mesajı ve aynı süreyi alır |
| **Yetkilendirme** | Rol tabanlı; denetim **iş katmanında** yapılır (arayüz atlansa bile servisler yetkisiz çağrıyı reddeder). İzleyici cihaz bilgilerini (cihaz listesi, IP, MAC, olaylar) göremez, yalnızca panodaki toplam sayıları görür |
| **Oturum** | 15 dakika işlem yapılmazsa oturum kapanır (`Security:IdleTimeoutMinutes`); **Ctrl+L** ile hemen kilitlenir |
| **Denetim kaydı** | Girişler, başarısız denemeler, kilitlenmeler, kullanıcı işlemleri ve tüm ekle/güncelle/sil işlemleri kullanıcı adıyla kaydedilir. Parolalar kaydedilmez |
| **SQL enjeksiyonu** | Tüm sorgular EF Core LINQ ile parametreli; kullanıcı girdisi içeren ham SQL yoktur |
| **Gizli bilgiler** | API anahtarı repoya girmez, URL'de değil HTTP başlığında gönderilir; model adı URL'ye eklenmeden önce doğrulanır |

| Yetki | İzleyici | Operatör | Yönetici |
|---|:-:|:-:|:-:|
| Pano (toplu sayılar) | ✔ | ✔ | ✔ |
| Cihaz / konum / alt ağ / bağlantı görme ve düzenleme | | ✔ | ✔ |
| Olaylar, izleme (ping), AI asistan, dışa aktarma | | ✔ | ✔ |
| Kullanıcı yönetimi, denetim kaydı | | | ✔ |

## Kullanım ipuçları

- Başlık çubuğundaki **Tümünü kontrol et** tüm cihazlara ping atar. Örnek verilerdeki `127.0.0.1` ve genel DNS sunucuları (`8.8.8.8`, `8.8.4.4`, `1.1.1.1`, `9.9.9.9`) gerçekten yanıt verir, diğerleri çevrimdışı görünür ve otomatik olay açılır.
- Sağ üstteki kullanıcı menüsünden parolanızı değiştirebilir veya çıkış yapabilirsiniz.
- Grid'de çift tıklama veya **Enter** düzenler, **Delete** siler; **Ctrl+N** yeni kayıt açar, **F5** listeyi yeniler.
- Olaylar ekranında bir olay seçip **AI ile analiz et** düğmesine basın. Öneri, sağdaki olay ayrıntısı panelinde görünür ve veritabanına kaydedilir.
- Başlık çubuğundaki **Tema** menüsünden beş renk paletinden biri seçilir (Açık, Ferah, Sakin, Koyu, Koyu gri); seçim bir sonraki açılışta hatırlanır.
- Sol menü, üstteki ☰ düğmesiyle daraltılabilir.

## Yapay zeka araçlarının kullanımı

Bu projenin geliştirilmesinde kod yardımı için yapay zeka aracı (Claude Code) kullanılmıştır. Uygulamanın kendi yapay zeka özelliği Google Gemini API ile sağlanır.
