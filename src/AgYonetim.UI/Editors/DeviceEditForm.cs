using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;

namespace AgYonetim.UI.Editors;

/// <summary>
/// Tüm cihaz türleri için tek düzenleme penceresi. Seçilen türe göre yalnızca
/// o türe ait alan grubu gösterilir.
/// </summary>
public class DeviceEditForm : EditFormBase
{
    private readonly DeviceService _service;
    private readonly Device? _existing;

    private readonly ComboBoxEdit _type = new();
    private readonly TextEdit _name = new();
    private readonly TextEdit _ip = new();
    private readonly TextEdit _mac = new();
    private readonly TextEdit _manufacturer = new();
    private readonly TextEdit _model = new();
    private readonly LookUpEdit _location = new();
    private readonly LookUpEdit _subnet = new();
    private readonly ImageComboBoxEdit _status = Ui.CreateEnumEditor<DeviceStatus>();
    private readonly MemoEdit _notes = new();

    private readonly CheckEdit _snmpEnabled = new() { Text = "SNMP v2c ile izle (port, CPU, trafik)" };
    private readonly TextEdit _snmpCommunity = new();
    private readonly SpinEdit _snmpPort = NewSpin(1, 65535);

    // Router
    private readonly ComboBoxEdit _routingProtocol = new();
    private readonly SpinEdit _wanPorts = NewSpin(0, 16);
    // Switch
    private readonly SpinEdit _portCount = NewSpin(1, 512);
    private readonly CheckEdit _managed = new() { Text = "Yönetilebilir" };
    private readonly CheckEdit _layer3 = new() { Text = "Katman 3 (L3)" };
    // Firewall
    private readonly SpinEdit _policyCount = NewSpin(0, 100_000);
    private readonly CheckEdit _vpn = new() { Text = "VPN etkin" };
    // Access point
    private readonly TextEdit _ssid = new();
    private readonly ImageComboBoxEdit _band = Ui.CreateEnumEditor<WifiBand>();
    private readonly SpinEdit _maxClients = NewSpin(1, 1000);
    // Server
    private readonly TextEdit _os = new();
    private readonly TextEdit _role = new();

    private readonly Dictionary<string, LayoutControlGroup> _typeGroups = new();

    public DeviceEditForm(DeviceService service, List<Location> locations, List<Subnet> subnets, Device? existing)
        : base(existing == null ? "Yeni Cihaz" : $"Cihazı Düzenle - {existing.DeviceType}", 600, 720)
    {
        _service = service;
        _existing = existing;

        _type.Properties.Items.AddRange(DeviceService.DeviceFactories.Keys.ToArray());
        _type.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _type.Enabled = existing == null; // Kayıtlı cihazın türü değiştirilemez.
        _type.SelectedIndexChanged += (_, _) => UpdateTypeGroups();

        ConfigureLookup(_location, locations, "(konum seçin)", (nameof(Entities.Location.Name), "Konum"));
        ConfigureLookup(_subnet, subnets, "(alt ağ yok)", (nameof(Subnet.Name), "Ad"), (nameof(Subnet.Cidr), "CIDR"));
        _subnet.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Delete) { ToolTip = "Alt ağı kaldır" });
        _subnet.ButtonClick += (_, e) => { if (e.Button.Kind == ButtonPredefines.Delete) _subnet.EditValue = null; };

        _ip.Properties.NullValuePrompt = "ör. 192.168.1.10";
        _mac.Properties.NullValuePrompt = "ör. 00:1A:2B:3C:4D:5E";
        _routingProtocol.Properties.Items.AddRange(new[] { "OSPF", "BGP", "EIGRP", "RIP", "Statik" });

        AddField("Tür *", _type);
        AddField("Ad *", _name);
        AddField("IP adresi *", _ip);
        AddField("MAC adresi", _mac);
        AddField("Üretici", _manufacturer);
        AddField("Model", _model);
        AddField("Konum *", _location);
        AddField("Alt ağ", _subnet);
        AddField("Durum", _status);

        _typeGroups["Router"] = AddGroup("Router özellikleri", ("Yönlendirme protokolü", _routingProtocol), ("WAN port sayısı", _wanPorts));
        _typeGroups["Switch"] = AddGroup("Switch özellikleri", ("Port sayısı", _portCount), (" ", _managed), (" ", _layer3));
        _typeGroups["Firewall"] = AddGroup("Güvenlik duvarı özellikleri", ("Kural sayısı", _policyCount), (" ", _vpn));
        _typeGroups["Erişim Noktası"] = AddGroup("Erişim noktası özellikleri", ("SSID", _ssid), ("Bant", _band), ("Maks. istemci", _maxClients));
        _typeGroups["Sunucu"] = AddGroup("Sunucu özellikleri", ("İşletim sistemi", _os), ("Rol", _role));

        _snmpCommunity.Properties.UseSystemPasswordChar = true;
        AddGroup("SNMP", (" ", _snmpEnabled), ("Topluluk adı", _snmpCommunity), ("Port", _snmpPort));
        _snmpEnabled.CheckedChanged += (_, _) => _snmpCommunity.Enabled = _snmpPort.Enabled = _snmpEnabled.Checked;

        AddMemo("Notlar", _notes, 60);
        AddFiller();

        LoadValues(existing ?? new Server { Status = DeviceStatus.Bilinmiyor });
        _type.EditValue = existing?.DeviceType ?? "Switch";
        UpdateTypeGroups();
    }

    private static SpinEdit NewSpin(int min, int max)
    {
        var spin = new SpinEdit();
        spin.Properties.MinValue = min;
        spin.Properties.MaxValue = max;
        spin.Properties.IsFloatValue = false;
        return spin;
    }

    private static void ConfigureLookup<T>(LookUpEdit lookup, List<T> source, string nullText, params (string Field, string Caption)[] columns)
    {
        lookup.Properties.DataSource = source;
        lookup.Properties.DisplayMember = columns[0].Field;
        lookup.Properties.ValueMember = "Id";
        lookup.Properties.NullText = nullText;
        foreach (var (field, caption) in columns)
            lookup.Properties.Columns.Add(new LookUpColumnInfo(field, caption));
    }

    private LayoutControlGroup AddGroup(string caption, params (string Caption, Control Editor)[] fields)
    {
        var group = FormLayout.Root.AddGroup(caption);
        foreach (var (text, editor) in fields)
        {
            var item = group.AddItem(text, editor);
            if (editor is CheckEdit) item.TextVisible = false;
        }
        return group;
    }

    private void UpdateTypeGroups()
    {
        var selected = _type.EditValue as string;
        FormLayout.BeginUpdate();
        foreach (var (type, group) in _typeGroups)
            group.Visibility = type == selected ? LayoutVisibility.Always : LayoutVisibility.Never;
        FormLayout.EndUpdate();
    }

    private void LoadValues(Device d)
    {
        _name.Text = d.Name;
        _ip.Text = d.IpAddress;
        _mac.Text = d.MacAddress;
        _manufacturer.Text = d.Manufacturer;
        _model.Text = d.Model;
        _location.EditValue = d.LocationId == 0 ? null : d.LocationId;
        _subnet.EditValue = d.SubnetId;
        _status.EditValue = d.Status;
        _notes.Text = d.Notes;
        _snmpEnabled.Checked = d.SnmpEnabled;
        _snmpCommunity.Text = d.SnmpCommunity;
        _snmpPort.Value = d.SnmpPort;
        _snmpCommunity.Enabled = _snmpPort.Enabled = d.SnmpEnabled;

        // Varsayılanlar: her türün kendi varsayılan değerleri yeni bir örnekten alınır.
        var router = d as Router ?? new Router();
        _routingProtocol.Text = router.RoutingProtocol;
        _wanPorts.Value = router.WanPortCount;
        var sw = d as Switch ?? new Switch();
        _portCount.Value = sw.PortCount;
        _managed.Checked = sw.IsManaged;
        _layer3.Checked = sw.IsLayer3;
        var fw = d as Firewall ?? new Firewall();
        _policyCount.Value = fw.PolicyCount;
        _vpn.Checked = fw.VpnEnabled;
        var ap = d as AccessPoint ?? new AccessPoint();
        _ssid.Text = ap.Ssid;
        _band.EditValue = ap.Band;
        _maxClients.Value = ap.MaxClients;
        var server = d as Server ?? new Server();
        _os.Text = server.OperatingSystem;
        _role.Text = server.Role;
    }

    protected override void SaveEntity()
    {
        var device = _existing ?? DeviceService.Create((string)_type.EditValue);

        device.Name = _name.Text;
        device.IpAddress = _ip.Text;
        device.MacAddress = _mac.Text;
        device.Manufacturer = _manufacturer.Text;
        device.Model = _model.Text;
        device.LocationId = SelectedId(_location) ?? 0;
        device.SubnetId = SelectedId(_subnet);
        device.Status = (DeviceStatus)_status.EditValue;
        device.Notes = _notes.Text;
        device.SnmpEnabled = _snmpEnabled.Checked;
        device.SnmpCommunity = _snmpCommunity.Text;
        device.SnmpPort = (int)_snmpPort.Value;

        switch (device)
        {
            case Router r:
                r.RoutingProtocol = string.IsNullOrWhiteSpace(_routingProtocol.Text) ? null : _routingProtocol.Text.Trim();
                r.WanPortCount = (int)_wanPorts.Value;
                break;
            case Switch s:
                s.PortCount = (int)_portCount.Value;
                s.IsManaged = _managed.Checked;
                s.IsLayer3 = _layer3.Checked;
                break;
            case Firewall f:
                f.PolicyCount = (int)_policyCount.Value;
                f.VpnEnabled = _vpn.Checked;
                break;
            case AccessPoint a:
                a.Ssid = string.IsNullOrWhiteSpace(_ssid.Text) ? null : _ssid.Text.Trim();
                a.Band = (WifiBand)_band.EditValue;
                a.MaxClients = (int)_maxClients.Value;
                break;
            case Server sv:
                sv.OperatingSystem = string.IsNullOrWhiteSpace(_os.Text) ? null : _os.Text.Trim();
                sv.Role = string.IsNullOrWhiteSpace(_role.Text) ? null : _role.Text.Trim();
                break;
        }

        _service.Save(device);
    }
}
