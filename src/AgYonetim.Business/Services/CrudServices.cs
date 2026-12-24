using AgYonetim.Business.Security;
using AgYonetim.Business.Validation;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Services;

public class LocationService : ServiceBase<Location>
{
    private readonly IRepository<Device> _devices;

    public LocationService(IRepository<Location> repository, IRepository<Device> devices, SecurityContext security)
        : base(repository, new LocationValidator(), security, Permission.ViewInventory, Permission.EditInventory)
    {
        _devices = devices;
    }

    protected override string EntityName => "Konum";
    protected override string Describe(Location e) => e.Name;

    protected override void Normalize(Location e)
    {
        e.Name = e.Name.Trim();
        e.Address = Trim(e.Address);
        e.Description = Trim(e.Description);
    }

    protected override void CheckBusinessRules(Location e)
    {
        if (Repository.Any(x => x.Name == e.Name && x.Id != e.Id))
            throw new BusinessException($"'{e.Name}' adında bir konum zaten var.");
    }

    protected override void CheckCanDelete(Location e)
    {
        var count = _devices.Count(d => d.LocationId == e.Id);
        if (count > 0)
            throw new BusinessException($"Bu konumda {count} cihaz kayıtlı. Önce cihazları başka konuma taşıyın veya silin.");
    }
}

public class SubnetService : ServiceBase<Subnet>
{
    public SubnetService(IRepository<Subnet> repository, SecurityContext security)
        : base(repository, new SubnetValidator(), security, Permission.ViewInventory, Permission.EditInventory) { }

    protected override string EntityName => "Alt ağ";
    protected override string Describe(Subnet e) => $"{e.Name} ({e.Cidr})";

    protected override void Normalize(Subnet e)
    {
        e.Name = e.Name.Trim();
        e.NetworkAddress = e.NetworkAddress.Trim();
        e.Gateway = Trim(e.Gateway);
        e.Description = Trim(e.Description);
    }

    protected override void CheckBusinessRules(Subnet e)
    {
        // Çakışan alt ağları engelle: iki ağdan küçük önekli olan diğerini kapsıyorsa çakışır.
        foreach (var other in Repository.Find(x => x.Id != e.Id))
        {
            var prefix = Math.Min(e.PrefixLength, other.PrefixLength);
            if (IpHelper.IsInSubnet(e.NetworkAddress, other.NetworkAddress, prefix))
                throw new BusinessException($"{e.Cidr} alt ağı mevcut '{other.Name}' ({other.Cidr}) alt ağıyla çakışıyor.");
        }
    }
}

public class DeviceService : ServiceBase<Device>
{
    private readonly DeviceRepository _devices;
    private readonly IRepository<Subnet> _subnets;

    public DeviceService(DeviceRepository repository, IRepository<Subnet> subnets, SecurityContext security)
        : base(repository, new DeviceValidator(), security, Permission.ViewInventory, Permission.EditInventory)
    {
        _devices = repository;
        _subnets = subnets;
    }

    /// <summary>Topoloji haritasında sürüklenen cihazın konumunu saklar.</summary>
    public void SaveMapPosition(int deviceId, double x, double y)
    {
        Security.Session.Demand(Permission.EditInventory);
        Execute(() => _devices.UpdateMapPosition(deviceId, x, y));
    }

    public void ResetMapPositions()
    {
        Security.Session.Demand(Permission.EditInventory);
        Execute(_devices.ResetMapPositions);
    }

    protected override string EntityName => "Cihaz";
    protected override string Describe(Device e) => $"{e.Name} ({e.IpAddress})";

    /// <summary>Kullanıcının seçebileceği cihaz türleri ve fabrika metotları.</summary>
    public static readonly IReadOnlyDictionary<string, Func<Device>> DeviceFactories = new Dictionary<string, Func<Device>>
    {
        ["Router"] = () => new Router(),
        ["Switch"] = () => new Switch(),
        ["Firewall"] = () => new Firewall(),
        ["Erişim Noktası"] = () => new AccessPoint(),
        ["Sunucu"] = () => new Server()
    };

    public static Device Create(string deviceType) =>
        DeviceFactories.TryGetValue(deviceType, out var factory)
            ? factory()
            : throw new ArgumentException($"Bilinmeyen cihaz türü: {deviceType}", nameof(deviceType));

    protected override void Normalize(Device e)
    {
        e.Name = e.Name.Trim();
        e.IpAddress = e.IpAddress.Trim();
        e.MacAddress = Trim(e.MacAddress) is { } mac && IpHelper.IsValidMac(mac) ? IpHelper.NormalizeMac(mac) : Trim(e.MacAddress);
        e.Manufacturer = Trim(e.Manufacturer);
        e.Model = Trim(e.Model);
        e.Notes = Trim(e.Notes);
        e.SnmpCommunity = Trim(e.SnmpCommunity);
    }

    protected override void CheckBusinessRules(Device e)
    {
        if (Repository.Any(x => x.IpAddress == e.IpAddress && x.Id != e.Id))
            throw new BusinessException($"{e.IpAddress} IP adresi başka bir cihaza atanmış.");

        if (e.SubnetId is int subnetId)
        {
            var subnet = _subnets.GetById(subnetId)
                         ?? throw new BusinessException("Seçilen alt ağ bulunamadı.");
            if (!IpHelper.IsInSubnet(e.IpAddress, subnet.NetworkAddress, subnet.PrefixLength))
                throw new BusinessException($"{e.IpAddress} adresi seçilen {subnet.Cidr} alt ağına ait değil.");
        }
    }
}

public class NetworkLinkService : ServiceBase<NetworkLink>
{
    public NetworkLinkService(IRepository<NetworkLink> repository, SecurityContext security)
        : base(repository, new NetworkLinkValidator(), security, Permission.ViewInventory, Permission.EditInventory) { }

    protected override string EntityName => "Bağlantı";
    protected override string Describe(NetworkLink e) =>
        e.SourceDevice != null && e.TargetDevice != null ? $"{e.SourceName} ⇄ {e.TargetName}" : $"cihaz #{e.SourceDeviceId} ⇄ #{e.TargetDeviceId}";

    protected override void Normalize(NetworkLink e) => e.Description = Trim(e.Description);

    protected override void CheckBusinessRules(NetworkLink e)
    {
        bool duplicate = Repository.Any(x => x.Id != e.Id &&
            ((x.SourceDeviceId == e.SourceDeviceId && x.TargetDeviceId == e.TargetDeviceId) ||
             (x.SourceDeviceId == e.TargetDeviceId && x.TargetDeviceId == e.SourceDeviceId)));
        if (duplicate)
            throw new BusinessException("Bu iki cihaz arasında zaten bir bağlantı tanımlı.");
    }
}

public class IncidentService : ServiceBase<Incident>
{
    public IncidentService(IRepository<Incident> repository, SecurityContext security)
        : base(repository, new IncidentValidator(), security, Permission.ViewIncidents, Permission.ManageIncidents) { }

    protected override string EntityName => "Olay";
    protected override string Describe(Incident e) => e.Title;

    protected override void Normalize(Incident e)
    {
        e.Title = e.Title.Trim();
        e.Description = Trim(e.Description);
        if (e.Status == IncidentStatus.Cozuldu) e.ResolvedAt ??= DateTime.Now;
        else e.ResolvedAt = null;
    }

    public List<Incident> GetOpen()
    {
        DemandRead();
        return Execute(() => Repository.Find(i => i.Status != IncidentStatus.Cozuldu));
    }

    public void Resolve(Incident incident)
    {
        try
        {
            incident.Resolve();
        }
        catch (InvalidOperationException ex)
        {
            throw new BusinessException(ex.Message, ex);
        }
        Save(incident);
    }

    /// <summary>Cihaz için zaten açık bir otomatik olay var mı?</summary>
    public bool HasOpenAutomaticIncident(int deviceId) =>
        Execute(() => Repository.Any(i => i.DeviceId == deviceId && i.IsAutomatic && i.Status != IncidentStatus.Cozuldu));
}
