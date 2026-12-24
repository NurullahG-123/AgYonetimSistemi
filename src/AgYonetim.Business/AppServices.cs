using AgYonetim.Business.AI;
using AgYonetim.Business.Security;
using AgYonetim.Business.Services;
using AgYonetim.Business.Snmp;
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
    public SnmpMonitoringService Snmp { get; }
    public NetworkScanService Scanner { get; }
    public DashboardService Dashboard { get; }
    public NetworkAiService Ai { get; }
    public UserSession Session { get; } = new();
    public AuthService Auth { get; }
    public AuditService Audit { get; }

    private readonly IDbContextFactory _factory;

    public AppServices(AppSettings settings, IAiAssistant? assistant = null, ISnmpClient? snmpClient = null)
    {
        Settings = settings;
        _factory = new DbContextFactory(settings.ConnectionString);

        Audit = new AuditService(new AuditLogRepository(_factory), Session);
        Auth = new AuthService(new UserRepository(_factory), Session, Audit);
        var security = new SecurityContext(Session, Audit);

        var locationRepo = new Repository<Entities.Location>(_factory);
        var subnetRepo = new Repository<Entities.Subnet>(_factory);
        var deviceRepo = new DeviceRepository(_factory);
        var linkRepo = new NetworkLinkRepository(_factory);
        var incidentRepo = new IncidentRepository(_factory);
        var pingRepo = new PingLogRepository(_factory);

        Locations = new LocationService(locationRepo, deviceRepo, security);
        Subnets = new SubnetService(subnetRepo, security);
        Devices = new DeviceService(deviceRepo, subnetRepo, security);
        Links = new NetworkLinkService(linkRepo, security);
        Incidents = new IncidentService(incidentRepo, security);
        snmpClient ??= new SnmpClient(settings.SnmpTimeoutMs);
        Snmp = new SnmpMonitoringService(snmpClient, new SnmpLogRepository(_factory), Session);
        Scanner = new NetworkScanService(Devices, deviceRepo, snmpClient, security, settings.PingTimeoutMs);
        Monitoring = new MonitoringService(deviceRepo, pingRepo, Incidents, Snmp, Session, settings.PingTimeoutMs);
        Dashboard = new DashboardService(deviceRepo, incidentRepo, Session);

        assistant ??= new GeminiAssistant(settings.GeminiApiKey, settings.GeminiModel);
        Ai = new NetworkAiService(assistant, deviceRepo, linkRepo, Incidents, pingRepo, Session, Audit, settings.ShareIpAddressesWithAi);
    }

    /// <summary>Veritabanını oluşturur/yükseltir ve örnek verileri yükler.</summary>
    public void InitializeDatabase(bool seedDemoData = true)
    {
        try
        {
            DatabaseInitializer.Initialize(_factory, seedDemoData);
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
