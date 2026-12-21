using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Editors;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;

namespace AgYonetim.UI.Modules;

/// <summary>Olay (arıza) kayıtları + sağda seçili olayın ayrıntısı ve yapay zeka önerisi.</summary>
public class IncidentsModule : GridModuleBase<Incident>
{
    private readonly CardPanel _detailCard = new("Olay ayrıntısı") { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly LabelControl _details = new();
    private readonly XtraScrollableControl _detailScroll = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0) };
    private readonly SimpleButton? _resolveButton, _aiButton;
    private Incident? _shown;

    public IncidentsModule(AppServices services) : base(services)
    {
        _details.AllowHtmlString = true;
        _details.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _details.Appearance.Font = Theme.Font(10f);
        _details.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _details.Dock = DockStyle.Top;

        _detailScroll.Controls.Add(_details);
        _detailCard.Controls.Add(_detailScroll);

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = true,
            FixedPanel = SplitFixedPanel.Panel2,
            SplitterPosition = 420
        };
        split.Panel1.Padding = new Padding(0, 0, 6, 0);
        split.Panel2.Padding = new Padding(6, 0, 0, 0);
        Body.Controls.Remove(GridCard);
        split.Panel1.Controls.Add(GridCard);
        split.Panel2.Controls.Add(_detailCard);
        Body.Controls.Add(split);

        if (CanEdit)
        {
            _resolveButton = AddCommand("Çözüldü", "icon%20builder/actions_checkcircled", ResolveSelected,
                tooltip: "Seçili olayı çözüldü olarak işaretle");
            MoveCommandFirst(_resolveButton);
            if (Session.Can(Permission.UseAi))
            {
                _aiButton = AddCommand("AI ile analiz et", "miscellaneous/ai", AnalyzeSelectedWithAiAsync,
                    tooltip: "Kök neden ve çözüm önerisi için yapay zekaya gönder");
                MoveCommandFirst(_aiButton);
            }
        }

        View.RowStyle += (_, e) =>
        {
            if (View.GetRow(e.RowHandle) is Incident { IsOpen: false })
                e.Appearance.ForeColor = Theme.MutedText;
        };
    }

    public override string Title => "Olaylar";
    protected override Permission? EditPermission => Permission.ManageIncidents;

    protected override string DescribeList(List<Incident> items)
    {
        int open = items.Count(i => i.IsOpen);
        int critical = items.Count(i => i.IsOpen && i.Severity == IncidentSeverity.Kritik);
        return $"{items.Count} olay · {open} açık" + (critical > 0 ? $" · {critical} kritik" : "");
    }

    protected override void ConfigureColumns()
    {
        AddBadgeColumn<IncidentSeverity>(nameof(Incident.Severity), "Önem", Ui.SeverityColor, 100);
        AddBadgeColumn<IncidentStatus>(nameof(Incident.Status), "Durum", s => s switch
        {
            IncidentStatus.Acik => Theme.Danger,
            IncidentStatus.Inceleniyor => Theme.Warning,
            _ => Theme.Success
        }, 115);
        AddColumn(nameof(Incident.Title), "Başlık", 260);
        AddColumn(nameof(Incident.DeviceName), "Cihaz", 150);
        AddColumn(nameof(Incident.OpenedAt), "Açılış", 120, "g");
        AddColumn(nameof(Incident.ResolvedAt), "Çözülme", 120, "g").Visible = false;
        AddColumn(nameof(Incident.IsAutomatic), "Otomatik", 70);
    }

    protected override List<Incident> LoadItems() => Services.Incidents.GetAll();

    protected override bool ShowEditor(Incident? item)
    {
        using var form = new IncidentEditForm(Services.Incidents, Services.Devices.GetAll(), item);
        return form.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override void DeleteItem(Incident item) => Services.Incidents.Delete(item);
    protected override string DescribeItem(Incident item) => $"'{item.Title}' olayı";

    protected override void ApplyTheme()
    {
        base.ApplyTheme();
        _detailScroll.Appearance.BackColor = Theme.CardBack;
        _details.Appearance.BackColor = Theme.CardBack;
        ShowDetails(_shown);
    }

    protected override void OnSelectionChanged(Incident? item)
    {
        if (_resolveButton != null) _resolveButton.Enabled = item is { IsOpen: true };
        if (_aiButton != null) _aiButton.Enabled = item != null;
        ShowDetails(item);
    }

    private void ShowDetails(Incident? item)
    {
        _shown = item;
        _details.Appearance.ForeColor = Theme.TextColor;
        if (item == null)
        {
            _details.Text = $"<color={Hex(Theme.MutedText)}>Ayrıntılarını görmek için listeden bir olay seçin.</color>";
            return;
        }

        string muted = Hex(Theme.MutedText);
        string Badge(string text, Color color) => $"<b><color={Hex(color)}>● {text}</color></b>";
        var duration = item.Duration;
        var html =
            $"<size=+3><b>{Escape(item.Title)}</b></size><br>" +
            $"{Badge(Ui.Text(item.Severity), Ui.SeverityColor(item.Severity))}    " +
            $"{Badge(Ui.Text(item.Status), item.IsOpen ? Theme.Danger : Theme.Success)}<br><br>" +
            $"<color={muted}>Cihaz</color><br>{Escape(item.DeviceName)}<br><br>" +
            $"<color={muted}>Açılış</color><br>{item.OpenedAt:g}" +
            (item.IsAutomatic ? $"  <color={muted}>(izleme tarafından otomatik)</color>" : "") + "<br><br>" +
            $"<color={muted}>{(item.IsOpen ? "Açık kalma süresi" : "Çözülme süresi")}</color><br>" +
            $"{(int)duration.TotalHours} sa {duration.Minutes} dk<br><br>";
        if (!string.IsNullOrWhiteSpace(item.Description))
            html += $"<color={muted}>Açıklama</color><br>{Escape(item.Description)}<br><br>";

        html += string.IsNullOrWhiteSpace(item.AiSuggestion)
            ? (_aiButton != null ? $"<color={muted}>Yapay zeka önerisi için üstteki 'AI ile analiz et' düğmesini kullanın.</color>" : "")
            : $"<b><color={Hex(Theme.Purple)}>✦ Yapay zeka önerisi</color></b><br>{Escape(Markdown.ToPlainText(item.AiSuggestion))}";
        _details.Text = html;
    }

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    // LabelControl'ün HTML biçimlendirmesi için metindeki etiket karakterlerini etkisizleştirir.
    private static string Escape(string? text) =>
        (text ?? string.Empty).Replace('<', '‹').Replace('>', '›').Replace("\r\n", "\n").Replace("\n", "<br>");

    public void ResolveSelected()
    {
        if (Selected is not { } incident)
        {
            Ui.Info(FindForm(), "Lütfen bir olay seçin.");
            return;
        }
        Ui.Run(FindForm(), () => Services.Incidents.Resolve(incident));
        RefreshData();
    }

    public async Task AnalyzeSelectedWithAiAsync()
    {
        if (Selected is not { } incident)
        {
            Ui.Info(FindForm(), "Lütfen analiz edilecek olayı seçin.");
            return;
        }
        if (await Ui.RunAsync(this, () => Services.Ai.AnalyzeIncidentAsync(incident)))
            RefreshData();
    }
}
