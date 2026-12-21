using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace AgYonetim.UI.Editors;

public class LocationEditForm : EditFormBase
{
    private readonly LocationService _service;
    private readonly Location _entity;
    private readonly TextEdit _name = new();
    private readonly TextEdit _address = new();
    private readonly MemoEdit _description = new();

    public LocationEditForm(LocationService service, Location? entity)
        : base(entity == null ? "Yeni Konum" : "Konumu Düzenle", 480, 300)
    {
        _service = service;
        _entity = entity ?? new Location();

        AddField("Ad *", _name);
        AddField("Adres", _address);
        AddMemo("Açıklama", _description);
        AddFiller();

        _name.Text = _entity.Name;
        _address.Text = _entity.Address;
        _description.Text = _entity.Description;
    }

    protected override void SaveEntity()
    {
        _entity.Name = _name.Text;
        _entity.Address = _address.Text;
        _entity.Description = _description.Text;
        _service.Save(_entity);
    }
}

public class SubnetEditForm : EditFormBase
{
    private readonly SubnetService _service;
    private readonly Subnet _entity;
    private readonly TextEdit _name = new();
    private readonly TextEdit _network = new();
    private readonly SpinEdit _prefix = new();
    private readonly SpinEdit _vlan = new();
    private readonly TextEdit _gateway = new();
    private readonly MemoEdit _description = new();

    public SubnetEditForm(SubnetService service, Subnet? entity)
        : base(entity == null ? "Yeni Alt Ağ" : "Alt Ağı Düzenle", 480, 400)
    {
        _service = service;
        _entity = entity ?? new Subnet();

        _prefix.Properties.MinValue = 0;
        _prefix.Properties.MaxValue = 32;
        _prefix.Properties.IsFloatValue = false;
        _vlan.Properties.MinValue = 0;
        _vlan.Properties.MaxValue = 4094;
        _vlan.Properties.IsFloatValue = false;
        _network.Properties.NullValuePrompt = "ör. 192.168.10.0";
        _vlan.Properties.NullValuePrompt = "0 = VLAN yok";

        AddField("Ad *", _name);
        AddField("Ağ adresi *", _network);
        AddField("Önek (/CIDR) *", _prefix);
        AddField("VLAN", _vlan);
        AddField("Ağ geçidi", _gateway);
        AddMemo("Açıklama", _description);
        AddFiller();

        _name.Text = _entity.Name;
        _network.Text = _entity.NetworkAddress;
        _prefix.Value = _entity.PrefixLength;
        _vlan.Value = _entity.VlanId ?? 0;
        _gateway.Text = _entity.Gateway;
        _description.Text = _entity.Description;
    }

    protected override void SaveEntity()
    {
        _entity.Name = _name.Text;
        _entity.NetworkAddress = _network.Text;
        _entity.PrefixLength = (int)_prefix.Value;
        _entity.VlanId = _vlan.Value == 0 ? null : (int)_vlan.Value;
        _entity.Gateway = _gateway.Text;
        _entity.Description = _description.Text;
        _service.Save(_entity);
    }
}

public class NetworkLinkEditForm : EditFormBase
{
    private readonly NetworkLinkService _service;
    private readonly NetworkLink _entity;
    private readonly LookUpEdit _source = new();
    private readonly LookUpEdit _target = new();
    private readonly ImageComboBoxEdit _type = Ui.CreateEnumEditor<LinkType>();
    private readonly SpinEdit _bandwidth = new();
    private readonly TextEdit _description = new();

    public NetworkLinkEditForm(NetworkLinkService service, List<Device> devices, NetworkLink? entity)
        : base(entity == null ? "Yeni Bağlantı" : "Bağlantıyı Düzenle", 480, 330)
    {
        _service = service;
        _entity = entity ?? new NetworkLink();

        foreach (var lookup in new[] { _source, _target })
            DeviceLookup.Configure(lookup, devices);
        _bandwidth.Properties.MinValue = 1;
        _bandwidth.Properties.MaxValue = 400_000;
        _bandwidth.Properties.IsFloatValue = false;

        AddField("Kaynak cihaz *", _source);
        AddField("Hedef cihaz *", _target);
        AddField("Bağlantı türü", _type);
        AddField("Bant genişliği (Mbps)", _bandwidth);
        AddField("Açıklama", _description);
        AddFiller();

        _source.EditValue = _entity.SourceDeviceId == 0 ? null : _entity.SourceDeviceId;
        _target.EditValue = _entity.TargetDeviceId == 0 ? null : _entity.TargetDeviceId;
        _type.EditValue = _entity.LinkType;
        _bandwidth.Value = _entity.BandwidthMbps;
        _description.Text = _entity.Description;
    }

    protected override void SaveEntity()
    {
        _entity.SourceDeviceId = SelectedId(_source) ?? 0;
        _entity.TargetDeviceId = SelectedId(_target) ?? 0;
        _entity.LinkType = (LinkType)_type.EditValue;
        _entity.BandwidthMbps = (int)_bandwidth.Value;
        _entity.Description = _description.Text;
        _service.Save(_entity);
    }
}

public class IncidentEditForm : EditFormBase
{
    private readonly IncidentService _service;
    private readonly Incident _entity;
    private readonly LookUpEdit _device = new();
    private readonly TextEdit _title = new();
    private readonly ImageComboBoxEdit _severity = Ui.CreateEnumEditor<IncidentSeverity>();
    private readonly ImageComboBoxEdit _status = Ui.CreateEnumEditor<IncidentStatus>();
    private readonly MemoEdit _description = new();

    public IncidentEditForm(IncidentService service, List<Device> devices, Incident? entity)
        : base(entity == null ? "Yeni Olay" : "Olayı Düzenle", 560, 420)
    {
        _service = service;
        _entity = entity ?? new Incident();

        DeviceLookup.Configure(_device, devices);

        AddField("Cihaz *", _device);
        AddField("Başlık *", _title);
        AddField("Önem", _severity);
        AddField("Durum", _status);
        AddMemo("Açıklama", _description, 120);
        var opened = new LabelControl { Text = $"Açılış: {_entity.OpenedAt:g}" + (_entity.IsAutomatic ? "  (izleme tarafından otomatik açıldı)" : "") };
        AddField(" ", opened).TextVisible = false;
        AddFiller();

        _device.EditValue = _entity.DeviceId == 0 ? null : _entity.DeviceId;
        _title.Text = _entity.Title;
        _severity.EditValue = _entity.Severity;
        _status.EditValue = _entity.Status;
        _description.Text = _entity.Description;
    }

    protected override void SaveEntity()
    {
        _entity.DeviceId = SelectedId(_device) ?? 0;
        _entity.Title = _title.Text;
        _entity.Severity = (IncidentSeverity)_severity.EditValue;
        _entity.Status = (IncidentStatus)_status.EditValue;
        _entity.Description = _description.Text;
        _service.Save(_entity);
    }
}

/// <summary>Cihaz seçimi için ortak LookUpEdit ayarı.</summary>
internal static class DeviceLookup
{
    public static void Configure(LookUpEdit lookup, List<Device> devices)
    {
        lookup.Properties.DataSource = devices;
        lookup.Properties.DisplayMember = nameof(Device.Name);
        lookup.Properties.ValueMember = nameof(Device.Id);
        lookup.Properties.NullText = "(cihaz seçin)";
        lookup.Properties.Columns.Add(new LookUpColumnInfo(nameof(Device.Name), "Ad"));
        lookup.Properties.Columns.Add(new LookUpColumnInfo(nameof(Device.DeviceType), "Tür"));
        lookup.Properties.Columns.Add(new LookUpColumnInfo(nameof(Device.IpAddress), "IP"));
        lookup.Properties.SearchMode = SearchMode.AutoFilter;
        lookup.Properties.PopupWidth = 420;
    }
}
