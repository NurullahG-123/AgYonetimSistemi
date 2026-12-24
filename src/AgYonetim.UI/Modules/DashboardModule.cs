using AgYonetim.Business;
using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Modules;

/// <summary>Özet kartları ve dağılımlarla ağın genel durumu.</summary>
public class DashboardModule : ModuleBase
{
    private readonly StatCard _total = new("Toplam cihaz", Theme.Accent, Glyphs.Devices);
    private readonly StatCard _online = new("Çevrimiçi", Theme.Success, Glyphs.Check);
    private readonly StatCard _offline = new("Çevrimdışı", Theme.Danger, Glyphs.Alert);
    private readonly StatCard _incidents = new("Açık olay", Theme.Warning, Glyphs.Bell);
    private readonly StatCard _latency = new("Ortalama gecikme", Theme.Teal, Glyphs.Clock);

    private readonly RingSummary _status = new();
    private readonly BarList _severity = new("Açık olay yok.");
    private readonly BarList _types = new("Henüz cihaz yok.");
    private readonly BarList _locations = new("Henüz cihaz yok.");

    public DashboardModule(AppServices services) : base(services)
    {
        var tiles = new TableLayoutPanel { Dock = DockStyle.Top, Height = 128, ColumnCount = 5, Margin = Padding.Empty };
        StatCard[] cards = [_total, _online, _offline, _incidents, _latency];
        for (int i = 0; i < cards.Length; i++)
        {
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            cards[i].Margin = new Padding(i == 0 ? 0 : 7, 0, i == cards.Length - 1 ? 0 : 7, 0);
            tiles.Controls.Add(cards[i], i, 0);
        }

        // Üst satır "şimdi ne oluyor", alt satır envanterin dağılımı.
        CardPanel[] panels =
        [
            Card("Erişilebilirlik", _status),
            Card("Açık olaylar", _severity, "önem derecesine göre"),
            Card("Cihaz türleri", _types),
            Card("Konumlar", _locations, "cihaz sayısı")
        ];
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 7, 0, 0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        for (int i = 0; i < panels.Length; i++)
        {
            int col = i % 2, row = i / 2;
            panels[i].Margin = new Padding(col == 0 ? 0 : 7, 7, col == 0 ? 7 : 0, row == 0 ? 7 : 0);
            grid.Controls.Add(panels[i], col, row);
        }

        Body.Controls.Add(grid);
        Body.Controls.Add(tiles);
        AddCommand("Yenile", "icon%20builder/actions_refresh", RefreshData, tooltip: "Panoyu yenile (F5)");
    }

    public override string Title => "Pano";

    private static CardPanel Card(string title, Control content, string hint = "")
    {
        var card = new CardPanel(title) { Dock = DockStyle.Fill, Hint = hint };
        card.Controls.Add(content);
        return card;
    }

    public override void RefreshData()
    {
        DashboardStats? stats = null;
        if (!Ui.Run(FindForm(), () => stats = Services.Dashboard.GetStats()) || stats == null)
            return;

        Subtitle = $"Ağınızın genel durumu · son güncelleme {DateTime.Now:t}";

        int total = stats.TotalDevices;
        string online = total == 0 ? "-" : $"%{Math.Round(100.0 * stats.OnlineDevices / total)}";
        _total.SetValue(total.ToString(), $"{stats.ByLocation.Count} konumda");
        _online.SetValue(stats.OnlineDevices.ToString(), total == 0 ? "" : $"erişilebilirlik {online}");
        _offline.SetValue(stats.OfflineDevices.ToString(), stats.OfflineDevices == 0 ? "sorun yok" : "müdahale gerekiyor");
        int critical = stats.OpenIncidentsBySeverity.GetValueOrDefault(IncidentSeverity.Kritik);
        _incidents.SetValue(stats.OpenIncidents.ToString(), critical > 0 ? $"{critical} tanesi kritik" : "kritik olay yok");
        _latency.SetValue(stats.AverageLatencyMs is { } ms ? $"{ms} ms" : "-", stats.AverageLatencyMs is null ? "henüz ölçüm yok" : "çevrimiçi cihazlar");

        DeviceStatus[] order = [DeviceStatus.Cevrimici, DeviceStatus.Cevrimdisi, DeviceStatus.Bakimda, DeviceStatus.Bilinmiyor];
        _status.SetData(online, "çevrimiçi",
            order.Select(s => new ChartItem(Ui.Text(s), stats.ByStatus.GetValueOrDefault(s), Ui.StatusColor(s))).ToList());
        _severity.SetItems(stats.OpenIncidents == 0 ? [] : Enum.GetValues<IncidentSeverity>().Reverse()
            .Select(s => new ChartItem(Ui.Text(s), stats.OpenIncidentsBySeverity.GetValueOrDefault(s), Ui.SeverityColor(s))).ToList());
        _types.SetItems(Ranked(stats.ByType, Theme.Accent));
        _locations.SetItems(Ranked(stats.ByLocation, Theme.Teal));
    }

    private static List<ChartItem> Ranked(Dictionary<string, int> data, Color color) =>
        data.OrderByDescending(k => k.Value).ThenBy(k => k.Key).Select(k => new ChartItem(k.Key, k.Value, color)).ToList();
}
