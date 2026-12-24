using System.Net.NetworkInformation;
using System.Net.Sockets;
using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AgYonetim.UI.Modules;

/// <summary>Bir alt ağı tarar, yanıt veren cihazları listeler ve seçilenleri envantere ekler.</summary>
public class NetworkScanModule : ModuleBase
{
    private const string DefaultSubtitle = "Alt ağdaki cihazları bulup envantere ekleyin. Yalnızca yönetme yetkiniz olan ağları tarayın.";

    private readonly LookUpEdit _subnet = new() { Width = 270 };
    private readonly LookUpEdit _location = new() { Width = 230 };
    private readonly TextEdit _community = new() { Width = 220 };
    private readonly ProgressBarControl _progress = new() { Dock = DockStyle.Top, Height = 16, Visible = false };
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
    private readonly GridView _view;
    private readonly SimpleButton _scanButton;
    private readonly SimpleButton? _addButton;
    private CancellationTokenSource? _cancel;
    private List<ScanResult> _results = [];
    private Subnet? _scannedSubnet;
    private string? _scannedCommunity;

    public NetworkScanModule(AppServices services) : base(services)
    {
        ConfigureLookup(_subnet, "(alt ağ seçin)", (nameof(Subnet.Name), "Ad"), (nameof(Subnet.Cidr), "CIDR"));
        ConfigureLookup(_location, "(konum seçin)", (nameof(Entities.Location.Name), "Konum"));
        _community.Properties.UseSystemPasswordChar = true;
        _community.Properties.NullValuePrompt = "boşsa SNMP sorulmaz";

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 68, WrapContents = false };
        void Field(string caption, Control editor)
        {
            var panel = new Panel { Size = new Size(editor.Width + 16, 62), Margin = Padding.Empty };
            var label = new LabelControl { Text = caption, Location = new Point(0, 2) };
            editor.Location = new Point(0, 24);
            panel.Controls.Add(label);
            panel.Controls.Add(editor);
            bar.Controls.Add(panel);
        }
        Field("Taranacak alt ağ", _subnet);
        Field("SNMP topluluk adı (isteğe bağlı)", _community);
        Field("Eklenecek cihazların konumu", _location);

        _view = new GridView(_grid);
        _grid.MainView = _view;
        Ui.StyleListView(_view);
        _view.ShowingEditor += (_, e) => e.Cancel = _view.GetFocusedRow() is not ScanResult { IsNew: true };
        var types = new RepositoryItemComboBox { TextEditStyle = TextEditStyles.DisableTextEditor };
        types.Items.AddRange(DeviceService.DeviceFactories.Keys.ToArray());
        _grid.RepositoryItems.Add(types);
        bool canAdd = Session.Can(Permission.EditInventory);
        void Column(string field, string caption, int width, bool editable = false, RepositoryItem? editor = null)
        {
            var column = _view.Columns.AddVisible(field, caption);
            column.Width = width;
            column.OptionsColumn.AllowEdit = editable && canAdd;
            if (editor != null) column.ColumnEdit = editor;
        }
        Column(nameof(ScanResult.Selected), "Ekle", 50, editable: true);
        Column(nameof(ScanResult.IpAddress), "IP adresi", 110);
        Column(nameof(ScanResult.Name), "Ad (düzenlenebilir)", 200, editable: true);
        Column(nameof(ScanResult.DeviceType), "Tür (düzenlenebilir)", 130, editable: true, types);
        Column(nameof(ScanResult.MacAddress), "MAC", 130);
        Column(nameof(ScanResult.RoundtripMs), "Gecikme (ms)", 105);
        Column(nameof(ScanResult.State), "Durum", 170);
        Column(nameof(ScanResult.Description), "SNMP açıklaması", 260);

        var card = new CardPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        card.Controls.Add(_grid);
        Body.Controls.Add(card);
        Body.Controls.Add(_progress);
        Body.Controls.Add(bar);

        if (canAdd)
        {
            _addButton = AddCommand("Seçilenleri ekle", "icon%20builder/actions_add", AddSelected, tooltip: "İşaretli cihazları envantere ekle");
            _addButton.Enabled = false;
        }
        _scanButton = AddCommand("Taramayı başlat", "icon%20builder/actions_send", ToggleScanAsync, primary: true);
        _scanButton.MinimumSize = new Size(165, 34); // "Durdur" ile metin değişirken boyut sabit kalsın.
        Subtitle = DefaultSubtitle;
    }

    public override string Title => "Ağ Taraması";

    private static void ConfigureLookup(LookUpEdit lookup, string nullText, params (string Field, string Caption)[] columns)
    {
        lookup.Properties.DisplayMember = columns[^1].Field;
        lookup.Properties.ValueMember = nameof(BaseEntity.Id);
        lookup.Properties.NullText = nullText;
        foreach (var (field, caption) in columns)
            lookup.Properties.Columns.Add(new LookUpColumnInfo(field, caption));
    }

    public override void RefreshData()
    {
        List<Subnet> subnets = [];
        List<Location> locations = [];
        if (!Ui.Run(FindForm(), () => { subnets = Services.Subnets.GetAll(); locations = Services.Locations.GetAll(); })) return;
        _subnet.Properties.DataSource = subnets;
        _location.Properties.DataSource = locations;
        if (subnets.All(s => s.Id != _subnet.EditValue as int?))
            _subnet.EditValue = FindOwnSubnet(subnets)?.Id;
        if (locations.All(l => l.Id != _location.EditValue as int?))
            _location.EditValue = locations.FirstOrDefault()?.Id;
    }

    /// <summary>Bu bilgisayarın bağlı olduğu alt ağ envanterde tanımlıysa varsayılan olarak o seçilir.</summary>
    private static Subnet? FindOwnSubnet(List<Subnet> subnets)
    {
        try
        {
            var own = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString()).ToList();
            return subnets.FirstOrDefault(s => own.Any(ip => IpHelper.IsInSubnet(ip, s.NetworkAddress, s.PrefixLength)));
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }

    private async Task ToggleScanAsync()
    {
        if (_cancel != null)
        {
            _cancel.Cancel();
            return;
        }
        if (_subnet.GetSelectedDataRow() is not Subnet subnet)
        {
            Ui.Info(FindForm(), "Lütfen taranacak alt ağı seçin. Kendi ağınız listede yoksa önce Alt Ağlar ekranından ekleyin.");
            return;
        }

        using var cancel = _cancel = new CancellationTokenSource();
        var community = string.IsNullOrWhiteSpace(_community.Text) ? null : _community.Text.Trim();
        try
        {
            int total = NetworkScanService.HostAddresses(subnet.NetworkAddress, subnet.PrefixLength).Count;
            _progress.Properties.Maximum = total;
            _progress.EditValue = 0;
            _progress.Visible = true;
            _scanButton.Text = "Durdur";
            if (_addButton != null) _addButton.Enabled = false;
            Subtitle = $"{subnet.Cidr} taranıyor ({total} adres)…";
            var progress = new Progress<int>(n => { if (!IsDisposed) _progress.EditValue = Math.Max(n, _progress.EditValue as int? ?? 0); });

            var results = await Services.Scanner.ScanAsync(subnet, community, progress, cancel.Token);
            if (IsDisposed) return;
            (_results, _scannedSubnet, _scannedCommunity) = (results, subnet, community);
            _grid.DataSource = _results;
            Subtitle = $"{subnet.Cidr} · {results.Count} cihaz bulundu · {results.Count(r => r.IsNew)} tanesi envanterde yok";
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed) Subtitle = "Tarama durduruldu.";
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            Subtitle = DefaultSubtitle;
            Ui.ShowError(FindForm(), ex);
        }
        finally
        {
            _cancel = null;
            if (!IsDisposed)
            {
                _progress.Visible = false;
                _scanButton.Text = "Taramayı başlat";
                if (_addButton != null) _addButton.Enabled = _results.Any(r => r.IsNew);
            }
        }
    }

    private void AddSelected()
    {
        _view.CloseEditor();
        _view.UpdateCurrentRow();
        if (_scannedSubnet == null || !_results.Any(r => r.Selected && r.IsNew))
        {
            Ui.Info(FindForm(), "Lütfen eklenecek cihazları işaretleyin.");
            return;
        }
        if (_location.EditValue is not int locationId)
        {
            Ui.Info(FindForm(), "Lütfen cihazların ekleneceği konumu seçin.");
            return;
        }

        (int Added, List<string> Errors) outcome = (0, []);
        bool ok = Ui.Run(FindForm(), () => outcome = Services.Scanner.AddToInventory(_results, _scannedSubnet, locationId, _scannedCommunity));
        _grid.RefreshDataSource();
        if (_addButton != null) _addButton.Enabled = _results.Any(r => r.IsNew);
        if (!ok) return;
        Ui.Info(FindForm(), $"{outcome.Added} cihaz envantere eklendi." +
                            (outcome.Errors.Count > 0 ? "\n\nEklenemeyenler:\n• " + string.Join("\n• ", outcome.Errors) : ""));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cancel?.Cancel();
        base.Dispose(disposing);
    }
}
