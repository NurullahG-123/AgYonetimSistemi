using AgYonetim.Business;
using AgYonetim.Business.Snmp;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Helpers;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AgYonetim.UI.Modules;

/// <summary>Seçilen cihazın SNMP ile okunan CPU, çalışma süresi, port durumu ve bant genişliği.</summary>
public class SnmpModule : ModuleBase
{
    private readonly LookUpEdit _device = new() { Width = 300 };
    private readonly ToggleSwitch _live = new() { Width = 190 };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 10_000 };
    private readonly StatCard _cpu = new("CPU kullanımı", Theme.Accent, Glyphs.Chip);
    private readonly StatCard _ports = new("Bağlı port", Theme.Success, Glyphs.Check);
    private readonly StatCard _traffic = new("En yoğun port", Theme.Purple, Glyphs.Pulse);
    private readonly StatCard _uptime = new("Çalışma süresi", Theme.Teal, Glyphs.Clock);
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
    private readonly GridView _gridView;
    private readonly ChartControl _chart = new() { Dock = DockStyle.Fill };
    private readonly CardPanel _portCard = new("Portlar") { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly CardPanel _chartCard = new("CPU geçmişi") { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private bool _reading, _loadingDevices;

    public SnmpModule(AppServices services) : base(services)
    {
        _device.Properties.DisplayMember = nameof(Device.Name);
        _device.Properties.ValueMember = nameof(Device.Id);
        _device.Properties.NullText = "(SNMP açık cihaz yok)";
        _device.Properties.Columns.Add(new LookUpColumnInfo(nameof(Device.Name), "Ad"));
        _device.Properties.Columns.Add(new LookUpColumnInfo(nameof(Device.IpAddress), "IP adresi"));
        _device.EditValueChanged += async (_, _) => { if (!_loadingDevices) { ClearReading(); await ReadAsync(showErrors: true); } };
        _live.Properties.OnText = _live.Properties.OffText = "Canlı izle (10 sn)";
        _live.Toggled += (_, _) => _timer.Enabled = _live.IsOn;
        // Ekran kapalıyken (başka modüldeyken) cihaz boşuna sorgulanmaz.
        _timer.Tick += async (_, _) => { if (Parent != null) await ReadAsync(showErrors: false); };

        var bar = new Panel { Dock = DockStyle.Top, Height = 44 };
        _device.Location = new Point(0, 6);
        _live.Location = new Point(320, 6);
        bar.Controls.Add(_device);
        bar.Controls.Add(_live);

        var tiles = new TableLayoutPanel { Dock = DockStyle.Top, Height = 122, ColumnCount = 4, Margin = Padding.Empty };
        StatCard[] cards = [_cpu, _ports, _traffic, _uptime];
        for (int i = 0; i < cards.Length; i++)
        {
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            cards[i].Margin = new Padding(i == 0 ? 0 : 6, 0, i == cards.Length - 1 ? 0 : 6, 0);
            tiles.Controls.Add(cards[i], i, 0);
        }

        _gridView = new GridView(_grid);
        _grid.MainView = _gridView;
        Ui.StyleListView(_gridView);
        _gridView.OptionsBehavior.Editable = false;
        void Column(string field, string caption, int width, string? format = null)
        {
            var column = _gridView.Columns.AddVisible(field, caption);
            column.Width = width;
            if (format == null) return;
            column.DisplayFormat.FormatType = FormatType.Numeric;
            column.DisplayFormat.FormatString = format;
        }
        Column(nameof(SnmpInterface.Index), "No", 45);
        Column(nameof(SnmpInterface.Name), "Port", 220);
        Column(nameof(SnmpInterface.Alias), "Açıklama", 160);
        Column(nameof(SnmpInterface.State), "Durum", 100);
        Column(nameof(SnmpInterface.SpeedMbps), "Hız (Mbps)", 90, "n0");
        Column(nameof(SnmpInterface.InMbps), "Gelen (Mbps)", 100, "n2");
        Column(nameof(SnmpInterface.OutMbps), "Giden (Mbps)", 100, "n2");
        Column(nameof(SnmpInterface.UtilizationPercent), "Doluluk (%)", 90, "n1");
        _gridView.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName != nameof(SnmpInterface.State) || _gridView.GetRow(e.RowHandle) is not SnmpInterface port) return;
            e.Appearance.ForeColor = !port.IsAdminUp ? Theme.Slate : port.IsUp ? Theme.Success : Theme.Danger;
        };
        _portCard.Controls.Add(_grid);

        Theme.StyleChart(_chart, trend: true);
        _chart.Legend.Visibility = DefaultBoolean.False;
        _chart.EmptyChartText.Text = "Henüz CPU ölçümü yok.";
        _chartCard.Controls.Add(_chart);

        var split = new SplitContainerControl { Dock = DockStyle.Fill, Horizontal = false, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = 230 };
        split.Panel1.Padding = new Padding(0, 12, 0, 6);
        split.Panel2.Padding = new Padding(0, 6, 0, 0);
        split.Panel1.Controls.Add(_portCard);
        split.Panel2.Controls.Add(_chartCard);

        Body.Controls.Add(split);
        Body.Controls.Add(tiles);
        Body.Controls.Add(bar);
        AddCommand("Şimdi oku", "icon%20builder/actions_refresh", () => ReadAsync(showErrors: true), primary: true, tooltip: "Seçili cihazı SNMP ile oku");
        ClearReading();
    }

    public override string Title => "SNMP İzleme";

    private Device? Selected => _device.GetSelectedDataRow() as Device;

    /// <summary>Cihaz listesini ve geçmişi yeniler; ekran ilk açıldığında cihaz da okunur.</summary>
    public override void RefreshData()
    {
        List<Device> devices = [];
        if (!Ui.Run(FindForm(), () => devices = Services.Devices.GetAll().Where(d => d.SnmpEnabled).ToList())) return;

        var selected = _device.EditValue as int?;
        _loadingDevices = true;
        _device.Properties.DataSource = devices;
        _device.EditValue = devices.Any(d => d.Id == selected) ? selected : devices.FirstOrDefault()?.Id;
        _loadingDevices = false;

        Subtitle = devices.Count == 0
            ? "SNMP'yi açmak için Cihazlar ekranında bir cihazı düzenleyip SNMP bölümünü doldurun."
            : $"{devices.Count} cihazda SNMP açık · trafik hızı ikinci okumadan itibaren hesaplanır";
        if (_device.EditValue as int? != selected)
        {
            ClearReading();
            if (Selected != null) _ = ReadAsync(showErrors: false);
        }
        ShowHistory();
    }

    private void ClearReading()
    {
        foreach (var card in new[] { _cpu, _ports, _traffic, _uptime }) card.SetValue("-", "");
        _grid.DataSource = null;
        _portCard.Hint = string.Empty;
    }

    private async Task ReadAsync(bool showErrors)
    {
        if (Selected is not { } device || _reading) return;
        _reading = true;
        try
        {
            SnmpReading? reading = null;
            if (showErrors)
            {
                if (!await Ui.RunAsync(this, async () => reading = await Services.Snmp.ReadAsync(device))) return;
            }
            else
            {
                try { reading = await Services.Snmp.ReadAsync(device); }
                catch (Exception ex)
                {
                    // Canlı izlemede her 10 saniyede bir hata penceresi açılmasın.
                    if (!IsDisposed && Selected?.Id == device.Id) { ClearReading(); _portCard.Hint = ex.GetBaseException().Message; }
                    return;
                }
            }
            // Okuma sürerken başka cihaz seçilmiş veya oturum kapanmış olabilir.
            if (!IsDisposed && reading != null && Selected?.Id == device.Id) Show(reading);
        }
        finally
        {
            _reading = false;
        }
        if (!IsDisposed && Selected is { } current && current.Id != device.Id) await ReadAsync(showErrors: false);
    }

    private void Show(SnmpReading reading)
    {
        _cpu.SetValue(reading.CpuPercent is { } cpu ? $"%{cpu:0.#}" : "-", reading.CpuPercent == null ? "cihaz bildirmiyor" : "tüm çekirdeklerin ortalaması");
        _ports.SetValue($"{reading.Interfaces.Count(i => i.IsUp)}/{reading.Interfaces.Count}", "bağlı / toplam");
        var busiest = reading.BusiestInterface;
        _traffic.SetValue(busiest == null ? "-" : $"{busiest.InMbps + busiest.OutMbps:0.##} Mbps", busiest?.Name ?? "bir sonraki okumada hesaplanır");
        _uptime.SetValue(reading.System.Uptime is { } up ? $"{(int)up.TotalDays}g {up.Hours}sa {up.Minutes}dk" : "-", "son yeniden başlatmadan beri");

        int top = _gridView.TopRowIndex, focused = _gridView.FocusedRowHandle;
        _grid.DataSource = reading.Interfaces;
        _gridView.FocusedRowHandle = focused;
        _gridView.TopRowIndex = top;
        var description = reading.System.Description.ReplaceLineEndings(" ");
        _portCard.Hint = $"{reading.System.Name} · {(description.Length > 90 ? description[..90] + "…" : description)}";
        ShowHistory();
    }

    private void ShowHistory()
    {
        _chart.Series.Clear();
        if (Selected is not { } device) return;
        List<SnmpLog> logs = [];
        if (!Ui.Run(FindForm(), () => logs = Services.Snmp.GetHistory(device.Id))) return;
        logs = logs.Where(l => l.CpuPercent.HasValue).ToList();
        if (logs.Count == 0) return;

        var series = new Series(device.Name, ViewType.SplineArea) { ArgumentScaleType = ScaleType.DateTime, CrosshairLabelPattern = "{A:g}  —  %{V:0.#}" };
        foreach (var log in logs) series.Points.Add(new SeriesPoint(log.CheckedAt, log.CpuPercent!.Value));
        var view = (SplineAreaSeriesView)series.View;
        view.Color = view.Border.Color = Theme.Accent;
        view.Transparency = 200;
        view.Border.Visibility = DefaultBoolean.True;
        view.Border.Thickness = 2;
        _chart.Series.Add(series);
        if (_chart.Diagram is XYDiagram diagram)
        {
            diagram.AxisX.DateTimeScaleOptions.ScaleMode = ScaleMode.Continuous;
            diagram.AxisX.Label.TextPattern = "{A:dd.MM HH:mm}";
            diagram.AxisY.Label.TextPattern = "%{V}";
            diagram.AxisY.WholeRange.SetMinMaxValues(0, 100);
        }
        Theme.ApplyChartColors(_chart);
    }

    protected override void ApplyTheme()
    {
        base.ApplyTheme();
        Theme.ApplyChartColors(_chart);
        foreach (var card in new[] { _cpu, _ports, _traffic, _uptime }) card.ApplyTheme();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
