using AgYonetim.Business;
using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Helpers;
using DevExpress.Utils;
using DevExpress.XtraCharts;

namespace AgYonetim.UI.Modules;

/// <summary>Özet kartları ve grafiklerle ağın genel durumu.</summary>
public class DashboardModule : ModuleBase
{
    private readonly StatCard _total = new("Toplam cihaz", Theme.Accent, "icon%20builder/electronics_desktopwindows");
    private readonly StatCard _online = new("Çevrimiçi", Theme.Success, "icon%20builder/actions_checkcircled");
    private readonly StatCard _offline = new("Çevrimdışı", Theme.Danger, "icon%20builder/security_warningcircled1");
    private readonly StatCard _incidents = new("Açık olay", Theme.Warning, "icon%20builder/actions_bell");
    private readonly StatCard _latency = new("Ortalama gecikme", Theme.Purple, "icon%20builder/actions_clock");

    private readonly ChartControl _statusChart = new() { Dock = DockStyle.Fill };
    private readonly ChartControl _typeChart = new() { Dock = DockStyle.Fill };
    private readonly ChartControl _severityChart = new() { Dock = DockStyle.Fill };
    private readonly ChartControl _locationChart = new() { Dock = DockStyle.Fill };
    private readonly CardPanel[] _chartCards;

    public DashboardModule(AppServices services) : base(services)
    {
        var tiles = new TableLayoutPanel { Dock = DockStyle.Top, Height = 112, ColumnCount = 5, Margin = Padding.Empty };
        StatCard[] cards = [_total, _online, _offline, _incidents, _latency];
        for (int i = 0; i < cards.Length; i++)
        {
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            cards[i].Margin = new Padding(i == 0 ? 0 : 6, 0, i == cards.Length - 1 ? 0 : 6, 0);
            tiles.Controls.Add(cards[i], i, 0);
        }

        _chartCards =
        [
            Card("Cihaz durumları", _statusChart),
            Card("Cihaz türleri", _typeChart),
            Card("Açık olaylar", _severityChart, "önem derecesine göre"),
            Card("Konumlara göre cihazlar", _locationChart)
        ];
        var charts = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 6, 0, 0) };
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        for (int i = 0; i < _chartCards.Length; i++)
        {
            int col = i % 2, row = i / 2;
            _chartCards[i].Margin = new Padding(col == 0 ? 0 : 6, 6, col == 0 ? 6 : 0, row == 0 ? 6 : 0);
            charts.Controls.Add(_chartCards[i], col, row);
        }

        Body.Controls.Add(charts);
        Body.Controls.Add(tiles);

        AddCommand("Yenile", "icon%20builder/actions_refresh", RefreshData, tooltip: "Panoyu yenile (F5)");
    }

    public override string Title => "Pano";

    private static CardPanel Card(string title, ChartControl chart, string hint = "")
    {
        Theme.StyleChart(chart);
        chart.EmptyChartText.Text = "Henüz veri yok";
        var card = new CardPanel(title) { Dock = DockStyle.Fill, Hint = hint };
        card.Controls.Add(chart);
        return card;
    }

    protected override void ApplyTheme()
    {
        base.ApplyTheme();
        foreach (var chart in new[] { _statusChart, _typeChart, _severityChart, _locationChart })
            Theme.ApplyChartColors(chart);
        foreach (var card in new[] { _total, _online, _offline, _incidents, _latency })
            card.ApplyTheme();
    }

    public override void RefreshData()
    {
        DashboardStats? stats = null;
        if (!Ui.Run(FindForm(), () => stats = Services.Dashboard.GetStats()) || stats == null)
            return;

        Subtitle = $"Ağınızın genel durumu · son güncelleme {DateTime.Now:t}";

        int total = stats.TotalDevices;
        string Percent(int n) => total == 0 ? "-" : $"%{Math.Round(100.0 * n / total)}";
        _total.SetValue(total.ToString(), $"{stats.ByLocation.Count} konumda");
        _online.SetValue(stats.OnlineDevices.ToString(), $"{Percent(stats.OnlineDevices)} erişilebilir");
        _offline.SetValue(stats.OfflineDevices.ToString(), stats.OfflineDevices == 0 ? "Sorun yok" : "Müdahale gerekiyor");
        int critical = stats.OpenIncidentsBySeverity.GetValueOrDefault(IncidentSeverity.Kritik);
        _incidents.SetValue(stats.OpenIncidents.ToString(), critical > 0 ? $"{critical} kritik" : "Kritik olay yok");
        _latency.SetValue(stats.AverageLatencyMs is { } ms ? $"{ms} ms" : "-",
            stats.AverageLatencyMs is null ? "Henüz ölçüm yok" : "Çevrimiçi cihazlar");

        FillDoughnut(_statusChart, stats.ByStatus.ToDictionary(k => Ui.Text(k.Key), v => v.Value),
            stats.ByStatus.Keys.Select(Ui.StatusColor).ToList(), "cihaz");
        FillBars(_typeChart, stats.ByType.OrderByDescending(k => k.Value).ToDictionary());
        var severities = stats.OpenIncidentsBySeverity.OrderByDescending(k => k.Key).ToList();
        FillBars(_severityChart, severities.ToDictionary(k => Ui.Text(k.Key), v => v.Value),
            severities.Select(k => Ui.SeverityColor(k.Key)).ToList());
        FillBars(_locationChart, stats.ByLocation.OrderBy(k => k.Value).ToDictionary(), rotated: true);

        foreach (var chart in new[] { _statusChart, _typeChart, _severityChart, _locationChart })
            Theme.ApplyChartColors(chart);
    }

    private static void FillDoughnut(ChartControl chart, Dictionary<string, int> data, List<Color> colors, string unit)
    {
        chart.Series.Clear();
        if (data.Count == 0) return;

        var series = new Series("Değer", ViewType.Doughnut);
        int i = 0;
        foreach (var (argument, value) in data)
            series.Points.Add(new SeriesPoint(argument, value) { Color = colors[i++] });

        var view = (DoughnutSeriesView)series.View;
        view.HoleRadiusPercent = 68;
        view.Border.Visibility = DefaultBoolean.False;
        view.TotalLabel.Visible = true;
        view.TotalLabel.TextPattern = "{TV}\n" + unit;
        view.TotalLabel.Font = Theme.Font(16f, semibold: true);
        view.TotalLabel.TextColor = Theme.TextColor;
        series.LabelsVisibility = DefaultBoolean.False;
        series.LegendTextPattern = "{A}: {V}";
        chart.Legend.Visibility = DefaultBoolean.True;
        chart.Series.Add(series);
    }

    private static void FillBars(ChartControl chart, Dictionary<string, int> data, List<Color>? colors = null, bool rotated = false)
    {
        chart.Series.Clear();
        if (data.Count == 0) return;

        var series = new Series("Değer", ViewType.Bar);
        int i = 0;
        foreach (var (argument, value) in data)
        {
            var point = new SeriesPoint(argument, value);
            point.Color = colors != null && i < colors.Count ? colors[i] : Theme.ChartColors[i % Theme.ChartColors.Length];
            series.Points.Add(point);
            i++;
        }

        var view = (SideBySideBarSeriesView)series.View;
        view.BarWidth = 0.45;
        view.Border.Visibility = DefaultBoolean.False;
        view.FillStyle.FillMode = FillMode.Solid;
        series.LabelsVisibility = DefaultBoolean.True;
        series.Label.Font = Theme.Font(9f, semibold: true);
        series.Label.Border.Visibility = DefaultBoolean.False;
        series.Label.BackColor = Color.Transparent;
        series.Label.LineVisibility = DefaultBoolean.False;
        ((BarSeriesLabel)series.Label).Position = BarSeriesLabelPosition.Top;
        chart.Legend.Visibility = DefaultBoolean.False;
        chart.Series.Add(series);

        if (chart.Diagram is XYDiagram diagram)
            diagram.Rotated = rotated;
    }
}
