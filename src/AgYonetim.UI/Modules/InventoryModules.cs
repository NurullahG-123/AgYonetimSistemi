using AgYonetim.Business;
using AgYonetim.Entities;
using AgYonetim.UI.Editors;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Modules;

public class LocationsModule : GridModuleBase<Location>
{
    public LocationsModule(AppServices services) : base(services) { }

    public override string Title => "Konumlar";
    protected override string DescribeList(List<Location> items) => $"{items.Count} konum · binalar, katlar ve sistem odaları";

    protected override void ConfigureColumns()
    {
        AddColumn(nameof(Entities.Location.Name), "Ad", 220);
        AddColumn(nameof(Entities.Location.Address), "Adres", 180);
        AddColumn(nameof(Entities.Location.Description), "Açıklama", 300);
        AddColumn(nameof(Entities.Location.CreatedAt), "Oluşturulma", 130, "g");
    }

    protected override List<Location> LoadItems() => Services.Locations.GetAll();

    protected override bool ShowEditor(Location? item)
    {
        using var form = new LocationEditForm(Services.Locations, item);
        return form.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override void DeleteItem(Location item) => Services.Locations.Delete(item);
    protected override string DescribeItem(Location item) => $"'{item.Name}' konumu";
}

public class SubnetsModule : GridModuleBase<Subnet>
{
    public SubnetsModule(AppServices services) : base(services) { }

    public override string Title => "Alt Ağlar";
    protected override string DescribeList(List<Subnet> items) =>
        $"{items.Count} alt ağ · toplam {items.Sum(s => (long)s.UsableHostCount):n0} kullanılabilir adres";

    protected override void ConfigureColumns()
    {
        AddColumn(nameof(Subnet.Name), "Ad", 180);
        AddColumn(nameof(Subnet.Cidr), "CIDR", 140);
        AddColumn(nameof(Subnet.VlanId), "VLAN", 70);
        AddColumn(nameof(Subnet.Gateway), "Ağ geçidi", 120);
        AddColumn(nameof(Subnet.UsableHostCount), "Kullanılabilir host", 120, "n0");
        AddColumn(nameof(Subnet.Description), "Açıklama", 250);
    }

    protected override List<Subnet> LoadItems() => Services.Subnets.GetAll();

    protected override bool ShowEditor(Subnet? item)
    {
        using var form = new SubnetEditForm(Services.Subnets, item);
        return form.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override void DeleteItem(Subnet item) => Services.Subnets.Delete(item);
    protected override string DescribeItem(Subnet item) =>
        $"'{item.Name}' ({item.Cidr}) alt ağı\n(Bu alt ağdaki cihazların alt ağ bilgisi boşaltılır.)";
}

public class LinksModule : GridModuleBase<NetworkLink>
{
    public LinksModule(AppServices services) : base(services) { }

    public override string Title => "Bağlantılar";
    protected override string DescribeList(List<NetworkLink> items) =>
        $"{items.Count} fiziksel/mantıksal bağlantı · ağ topolojisi";

    protected override void ConfigureColumns()
    {
        AddColumn(nameof(NetworkLink.SourceName), "Kaynak cihaz", 200);
        AddColumn(nameof(NetworkLink.TargetName), "Hedef cihaz", 200);
        AddBadgeColumn<LinkType>(nameof(NetworkLink.LinkType), "Tür", t => t switch
        {
            LinkType.Fiber => Theme.Purple,
            LinkType.Kablosuz => Theme.Teal,
            LinkType.Vpn => Theme.Warning,
            _ => Theme.Accent
        });
        AddColumn(nameof(NetworkLink.BandwidthMbps), "Bant genişliği (Mbps)", 140, "n0");
        AddColumn(nameof(NetworkLink.Description), "Açıklama", 250);
    }

    protected override List<NetworkLink> LoadItems() => Services.Links.GetAll();

    protected override bool ShowEditor(NetworkLink? item)
    {
        using var form = new NetworkLinkEditForm(Services.Links, Services.Devices.GetAll(), item);
        return form.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override void DeleteItem(NetworkLink item) => Services.Links.Delete(item);
    protected override string DescribeItem(NetworkLink item) => $"{item.SourceName} ⇄ {item.TargetName} bağlantısı";
}
