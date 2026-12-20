# Ağ Yönetim Sistemi

Kurumsal bir ağdaki cihazları, konumları, alt ağları ve cihazlar arası bağlantıları yöneten, cihazlara ping atarak durumlarını izleyen ve arızalar için olay kaydı tutan bir Windows masaüstü uygulaması.

> Nesne Tabanlı Programlama dersi dönem projesi (bireysel). **Geliştirme sürüyor.**

## Planlanan özellikler

- Cihaz (Router, Switch, Firewall, Erişim Noktası, Sunucu), konum, alt ağ ve bağlantı yönetimi (CRUD)
- Ping ile cihaz izleme ve otomatik olay kaydı
- DevExpress arayüzü, pano ve grafikler
- Yapay zeka destekli sorun giderme asistanı
- Excel / PDF dışa aktarma

## Kullanılan teknolojiler

- Visual Studio 2026, C#, .NET 10 (Windows Forms)
- DevExpress WinForms
- SQL Server LocalDB + Entity Framework Core 10

## Mimari

```
AgYonetim.Entities    → Varlık sınıfları (domain modeli)         ✔
AgYonetim.DataAccess  → EF Core DbContext, generic repository    ✔
AgYonetim.Business    → Servisler, doğrulama, iş kuralları       ✔
AgYonetim.UI          → DevExpress arayüzü                        (sırada)
```

### İş katmanı

- **Doğrulama:** `IValidator<T>` ve `ValidatorBase<T>`. IPv4/MAC biçimi, ağ adresi, VLAN aralığı, türe özgü kurallar
- **Servisler:** `ServiceBase<T>` (Template Method: doğrula → iş kuralı → kaydet) ve her varlık için türetilmiş servis
- **İş kuralları:** benzersiz IP, IP'nin seçilen alt ağa ait olması, alt ağ çakışması, kullanımdaki konumun silinememesi, tekrar eden bağlantının engellenmesi
- **İstisnalar:** `BusinessException`, `ValidationException`. SQL hata kodları kullanıcıya anlamlı mesaj olarak döner
- **İzleme:** `MonitoringService` cihazlara paralel ICMP ping atar, durumu günceller, ölçümleri kaydeder, çevrimdışı olan cihaz için otomatik olay açar ve `DeviceStatusChanged` olayını tetikler
- **Ayarlar:** bağlantı dizesi repoda olmayan `appsettings.json` dosyasından veya ortam değişkenlerinden okunur

## Derleme

```
dotnet build AgYonetimSistemi.slnx
```
