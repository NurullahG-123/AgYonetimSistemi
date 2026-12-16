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
AgYonetim.Business    → Servisler, doğrulama, iş kuralları       (sırada)
AgYonetim.UI          → DevExpress arayüzü                        (sırada)
```

Bu aşamada:
- `Device` soyut sınıfı ve ondan türeyen cihaz sınıfları (kalıtım, çok biçimlilik), `IMonitorable` arayüzü
- `Location`, `Subnet`, `NetworkLink`, `Incident`, `PingLog` varlıkları
- EF Core `AgYonetimContext` (TPH kalıtım eşlemesi, ilişkiler ve silme davranışları)
- Generic `IRepository<T>` / `Repository<T>` ve özelleşmiş repository'ler
- İlk çalıştırmada veritabanını oluşturan ve örnek veri yükleyen `DatabaseInitializer`

## Derleme

```
dotnet build AgYonetimSistemi.slnx
```
