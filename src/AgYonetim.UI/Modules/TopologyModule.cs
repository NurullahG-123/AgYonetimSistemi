using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Editors;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Modules;

/// <summary>Cihazların ve bağlantıların grafik ağ haritası.</summary>
public class TopologyModule : ModuleBase
{
    private readonly TopologyView _view = new();

    public TopologyModule(AppServices services) : base(services)
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(8) };
        card.Controls.Add(_view);
        Body.Controls.Add(card);

        AddCommand("Yenile", "icon%20builder/actions_refresh", RefreshData, tooltip: "Haritayı yenile (F5)");
        if (Session.Can(Permission.EditInventory))
        {
            _view.AllowMove = true;
            _view.DeviceMoved += (device, x, y) =>
            {
                if (!Ui.Run(FindForm(), () => Services.Devices.SaveMapPosition(device.Id, x, y))) RefreshData();
            };
            _view.DeviceOpened += EditDevice;
            AddCommand("Otomatik yerleştir", "icon%20builder/actions_hyperlink", ResetLayout,
                tooltip: "Elle taşınan cihazları otomatik konumlarına döndür");
        }
        AddCommand("Ekrana sığdır", "icon%20builder/actions_zoom", _view.FitToView, primary: true, tooltip: "Tüm haritayı göster");
    }

    public override string Title => "Topoloji Haritası";

    public override void RefreshData()
    {
        List<Device> devices = [];
        List<NetworkLink> links = [];
        if (!Ui.Run(FindForm(), () => { devices = Services.Devices.GetAll(); links = Services.Links.GetAll(); }))
            return;
        _view.SetData(devices, links);
        int offline = devices.Count(d => d.Status == DeviceStatus.Cevrimdisi);
        Subtitle = $"{devices.Count} cihaz · {links.Count} bağlantı" + (offline > 0 ? $" · {offline} çevrimdışı" : "") +
                   " · tekerlekle yakınlaştırın, sürükleyerek taşıyın";
    }

    private void ResetLayout()
    {
        if (!Ui.Confirm(FindForm(), "Elle taşıdığınız tüm cihazlar otomatik konumlarına dönsün mü?")) return;
        if (!Ui.Run(FindForm(), Services.Devices.ResetMapPositions)) return;
        RefreshData();
        _view.FitToView();
    }

    private void EditDevice(Device device)
    {
        Ui.Run(FindForm(), () =>
        {
            using var form = new DeviceEditForm(Services.Devices, Services.Locations.GetAll(), Services.Subnets.GetAll(), device);
            form.ShowDialog(FindForm());
        });
        RefreshData();
    }
}
