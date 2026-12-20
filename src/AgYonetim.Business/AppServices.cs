using AgYonetim.Business.Services;
using AgYonetim.DataAccess;

namespace AgYonetim.Business;

/// <summary>
/// Bileşim kökü: tüm repository ve servis nesnelerini bir kez oluşturur ve arayüze sunar.
/// Arayüz katmanı veritabanını doğrudan değil, yalnızca bu servisler üzerinden kullanır.
/// </summary>
public class AppServices
{
    public AppSettings Settings { get; }
    public LocationService Locations { get; }
    public SubnetService Subnets { get; }
    public DeviceService Devices { get; }
    public NetworkLinkService Links { get; }
    public IncidentService Incidents { get; }
    public MonitoringService Monitoring { get; }
    public DashboardService Dashboard { get; }

    private readonly IDbContextFactory _factory;

    public AppServices(AppSettings settings)
    {
        Settings = settings;
        _factory = new DbContextFactory(settings.ConnectionString);

        var locationRepo = new Repository<Entities.Location>(_factory);
        var subnetRepo = new Repository<Entities.Subnet>(_factory);
        var deviceRepo = new DeviceRepository(_factory);
        var linkRepo = new NetworkLinkRepository(_factory);
        var incidentRepo = new IncidentRepository(_factory);
        var pingRepo = new PingLogRepository(_factory);

        Locations = new LocationService(locationRepo, deviceRepo);
        Subnets = new SubnetService(subnetRepo);
        Devices = new DeviceService(deviceRepo, subnetRepo);
        Links = new NetworkLinkService(linkRepo);
        Incidents = new IncidentService(incidentRepo);
        Monitoring = new MonitoringService(deviceRepo, pingRepo, Incidents, settings.PingTimeoutMs);
        Dashboard = new DashboardService(deviceRepo, incidentRepo);
    }

    /// <summary>Veritabanını oluşturur ve örnek verileri yükler.</summary>
    public void InitializeDatabase()
    {
        try
        {
            DatabaseInitializer.Initialize(_factory);
        }
        catch (Exception ex)
        {
            throw new BusinessException(
                "Veritabanı hazırlanamadı. SQL Server LocalDB'nin kurulu olduğundan emin olun " +
                "(Visual Studio Installer → 'Veri depolama ve işleme' iş yükü) veya appsettings.json içindeki " +
                "bağlantı dizesini kontrol edin.\n\nAyrıntı: " + ex.GetBaseException().Message, ex);
        }
    }
}
