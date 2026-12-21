using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Editors;
using AgYonetim.UI.Helpers;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;

namespace AgYonetim.UI.Modules;

/// <summary>Cihaz listesi + seçili cihazın ping gecikme geçmişi grafiği.</summary>
public class DevicesModule : GridModuleBase<Device>
{
    private readonly ChartControl _historyChart = new() { Dock = DockStyle.Fill };
    private readonly CardPanel _historyCard = new("Gecikme geçmişi") { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly SimpleButton? _pingButton;

    public DevicesModule(AppServices services) : base(services)
    {
        _historyChart.Legend.Visibility = DefaultBoolean.False;
        _historyChart.EmptyChartText.Text = "Seçili cihaz için henüz ölçüm yok. 'Ping at' ile ölçüm yapabilirsiniz.";
        Theme.StyleChart(_historyChart, trend: true);
        _historyCard.Controls.Add(_historyChart);

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = false,
            FixedPanel = SplitFixedPanel.Panel2,
            SplitterPosition = 260
        };
        split.Panel1.Padding = new Padding(0, 0, 0, 6);
        split.Panel2.Padding = new Padding(0, 6, 0, 0);
        Body.Controls.Remove(GridCard);
        split.Panel1.Controls.Add(GridCard);
        split.Panel2.Controls.Add(_historyCard);
        Body.Controls.Add(split);

        if (Session.Can(Permission.RunMonitoring))
        {
            _pingButton = AddCommand("Ping at", "icon%20builder/actions_send", CheckSelectedAsync,
                tooltip: "Seçili cihazın erişilebilirliğini hemen kontrol et");
            MoveCommandFirst(_pingButton);
        }
    }

    public override string Title => "Cihazlar";

    protected override string DescribeList(List<Device> items) =>
        $"{items.Count} cihaz · {items.Count(d => d.Status == DeviceStatus.Cevrimici)} çevrimiçi · " +
        $"{items.Count(d => d.Status == DeviceStatus.Cevrimdisi)} çevrimdışı";

    protected override void ConfigureColumns()
    {
        AddColumn(nameof(Device.Name), "Ad", 170);
        AddColumn(nameof(Device.DeviceType), "Tür", 100);
        AddColumn(nameof(Device.IpAddress), "IP adresi", 110);
        AddBadgeColumn<DeviceStatus>(nameof(Device.Status), "Durum", Ui.StatusColor, 120);
        AddColumn(nameof(Device.LastLatencyMs), "Gecikme", 80, "{0} ms");
        AddColumn(nameof(Device.LastSeenAt), "Son görülme", 120, "g");
        AddColumn(nameof(Device.LocationName), "Konum", 150);
        AddColumn(nameof(Device.SubnetName), "Alt ağ", 110);
        AddColumn(nameof(Device.MacAddress), "MAC", 130).Visible = false;
        AddColumn(nameof(Device.Summary), "Özellikler", 260);
    }

    protected override List<Device> LoadItems() => Services.Devices.GetAll();

    protected override bool ShowEditor(Device? item)
    {
        using var form = new DeviceEditForm(Services.Devices, Services.Locations.GetAll(), Services.Subnets.GetAll(), item);
        return form.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override void DeleteItem(Device item) => Services.Devices.Delete(item);

    protected override string DescribeItem(Device item) =>
        $"'{item.Name}' ({item.IpAddress}) cihazı\n(Cihaza ait bağlantılar, olaylar ve ping kayıtları da silinir.)";

    protected override void ApplyTheme()
    {
        base.ApplyTheme();
        Theme.ApplyChartColors(_historyChart);
    }

    protected override void OnSelectionChanged(Device? item)
    {
        if (_pingButton != null) _pingButton.Enabled = item != null;
        _historyChart.Series.Clear();
        _historyCard.Title = item == null ? "Gecikme geçmişi" : $"{item.Name} · gecikme geçmişi";
        _historyCard.Hint = string.Empty;
        if (item == null) return;

        List<PingLog> history = [];
        if (!Ui.Run(FindForm(), () => history = Services.Monitoring.GetHistory(item.Id)))
            return;
        if (history.Count == 0) return;

        var series = new Series(item.Name, ViewType.SplineArea) { ArgumentScaleType = ScaleType.DateTime };
        foreach (var log in history.Where(l => l.Success))
            series.Points.Add(new SeriesPoint(log.CheckedAt, (double)(log.RoundtripMs ?? 0)));
        if (series.Points.Count == 0) return;

        var view = (SplineAreaSeriesView)series.View;
        view.Color = Theme.Accent;
        view.Transparency = 200;
        view.Border.Visibility = DefaultBoolean.True;
        view.Border.Color = Theme.Accent;
        view.Border.Thickness = 2;
        series.CrosshairLabelPattern = "{A:g}  —  {V} ms";
        _historyChart.Series.Add(series);
        if (_historyChart.Diagram is XYDiagram diagram)
        {
            // Ölçümler gün bazında birleştirilmesin; her ölçüm kendi saatinde gösterilsin.
            diagram.AxisX.DateTimeScaleOptions.ScaleMode = ScaleMode.Continuous;
            diagram.AxisX.Label.TextPattern = "{A:dd.MM HH:mm}";
            diagram.AxisX.Label.ResolveOverlappingOptions.AllowStagger = false;
            diagram.AxisY.Label.TextPattern = "{V} ms";
            diagram.AxisY.WholeRange.AlwaysShowZeroLevel = true;
        }
        Theme.ApplyChartColors(_historyChart);

        int failed = history.Count(l => !l.Success);
        _historyCard.Hint = $"{history.Count} ölçüm" + (failed > 0 ? $" · {failed} yanıtsız" : " · hepsi yanıt verdi");
    }

    /// <summary>Seçili cihaza hemen ping atar.</summary>
    public async Task CheckSelectedAsync()
    {
        if (Selected is not { } device)
        {
            Ui.Info(FindForm(), "Lütfen kontrol edilecek cihazı seçin.");
            return;
        }
        await Ui.RunAsync(this, () => Services.Monitoring.CheckDeviceAsync(device));
        RefreshData();
    }
}
