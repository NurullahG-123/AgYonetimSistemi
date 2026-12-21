using System.Text;
using System.Text.RegularExpressions;
using AgYonetim.Business.Security;
using AgYonetim.Business.Services;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.AI;

/// <summary>
/// Ağın güncel durumunu (envanter, olaylar, ping sonuçları) yapay zekaya bağlam olarak verir.
/// Böylece asistan genel değil, bu ağa özgü cevaplar üretir.
/// </summary>
public partial class NetworkAiService
{
    private const int MaxHistoryMessages = 20;

    private const string SystemPrompt =
        "Sen bir kurumsal ağ yönetim sisteminin içinde çalışan uzman bir ağ yöneticisi asistanısın. " +
        "Her zaman Türkçe, kısa ve uygulanabilir cevaplar ver. Sorun giderme önerilerini numaralı adımlar halinde yaz. " +
        "Sana verilen AĞ DURUMU verilerine dayan; verilerde olmayan cihaz veya IP uydurma. " +
        "Emin olmadığın yerde bunu belirt.";

    private readonly IAiAssistant _assistant;
    private readonly IRepository<Device> _devices;
    private readonly IRepository<NetworkLink> _links;
    private readonly IncidentService _incidents;
    private readonly PingLogRepository _pingLogs;
    private readonly UserSession _session;
    private readonly AuditService _audit;
    private readonly bool _shareIpAddresses;
    private readonly List<ChatMessage> _history = new();

    /// <param name="shareIpAddresses">
    /// false ise (varsayılan) IP adresleri harici yapay zeka servisine gönderilmeden önce gizlenir;
    /// iç ağ adres planı üçüncü taraf bir servise sızdırılmaz.
    /// </param>
    public NetworkAiService(IAiAssistant assistant, IRepository<Device> devices, IRepository<NetworkLink> links,
        IncidentService incidents, PingLogRepository pingLogs, UserSession session, AuditService audit, bool shareIpAddresses)
    {
        _assistant = assistant;
        _devices = devices;
        _links = links;
        _incidents = incidents;
        _pingLogs = pingLogs;
        _session = session;
        _audit = audit;
        _shareIpAddresses = shareIpAddresses;
    }

    public bool SharesIpAddresses => _shareIpAddresses;

    [GeneratedRegex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b")]
    private static partial Regex Ipv4Pattern();

    /// <summary>Harici servise gidecek metindeki IPv4 adreslerini (ayar kapalıysa) gizler.</summary>
    internal string Protect(string text) => _shareIpAddresses ? text : Ipv4Pattern().Replace(text, "[IP gizli]");

    public bool IsConfigured => _assistant.IsConfigured;
    public string ProviderName => _assistant.ProviderName;

    public void ClearHistory() => _history.Clear();

    /// <summary>Sohbet: soruyu ağ bağlamıyla birlikte gönderir, geçmişi korur.</summary>
    public async Task<string> AskAsync(string question, CancellationToken ct = default)
    {
        _session.Demand(Permission.UseAi);
        if (string.IsNullOrWhiteSpace(question))
            throw new BusinessException("Lütfen bir soru yazın.");
        if (question.Length > 2000)
            throw new BusinessException("Soru en fazla 2000 karakter olabilir.");

        var context = await Task.Run(BuildNetworkContext, ct);
        var messages = new List<ChatMessage>(_history)
        {
            new(ChatRole.User, Protect($"{context}\n\nKULLANICI SORUSU:\n{question.Trim()}"))
        };

        var answer = await _assistant.GenerateAsync(SystemPrompt, messages, ct);
        _audit.Log("AI sorusu", question.Trim());

        // Geçmişe bağlamsız hâliyle eklenir ki istekler gereksiz büyümesin.
        _history.Add(new ChatMessage(ChatRole.User, Protect(question.Trim())));
        _history.Add(new ChatMessage(ChatRole.Assistant, answer));
        if (_history.Count > MaxHistoryMessages)
            _history.RemoveRange(0, _history.Count - MaxHistoryMessages);

        return answer;
    }

    /// <summary>Bir olayı analiz eder, öneriyi olaya kaydeder ve döner.</summary>
    public async Task<string> AnalyzeIncidentAsync(Incident incident, CancellationToken ct = default)
    {
        _session.Demand(Permission.UseAi);
        _session.Demand(Permission.ManageIncidents);
        var device = await Task.Run(() => _devices.GetById(incident.DeviceId), ct)
                     ?? throw new BusinessException("Olayın bağlı olduğu cihaz bulunamadı.");
        var pings = await Task.Run(() => _pingLogs.GetForDevice(device.Id, 10), ct);
        var neighbours = await Task.Run(() => _links.Find(l => l.SourceDeviceId == device.Id || l.TargetDeviceId == device.Id), ct);

        var sb = new StringBuilder();
        sb.AppendLine("Aşağıdaki ağ olayını analiz et. Şu başlıklarla cevap ver:");
        sb.AppendLine("1) Olası kök nedenler (en olasıdan başla)  2) Adım adım kontrol/çözüm önerisi  3) Tekrarlanmaması için öneri.");
        sb.AppendLine();
        sb.AppendLine($"OLAY: {incident.Title}");
        sb.AppendLine($"Açıklama: {incident.Description ?? "-"}");
        sb.AppendLine($"Önem: {incident.Severity}, Durum: {incident.Status}, Açılış: {incident.OpenedAt:g}, Otomatik: {(incident.IsAutomatic ? "evet" : "hayır")}");
        sb.AppendLine();
        sb.AppendLine($"CİHAZ: {device.DeviceType} - {device.Name} ({device.IpAddress}), konum: {device.LocationName}, alt ağ: {device.SubnetName}");
        sb.AppendLine($"Detay: {device.GetDetails()}");
        sb.AppendLine($"Durum: {device.Status}, son görülme: {device.LastSeenAt?.ToString("g") ?? "hiç"}, son gecikme: {device.LastLatencyMs?.ToString() ?? "-"} ms");
        sb.AppendLine("Bağlı olduğu cihazlar: " + (neighbours.Count == 0 ? "yok" :
            string.Join(", ", neighbours.Select(l => $"{(l.SourceDeviceId == device.Id ? l.TargetName : l.SourceName)} ({l.LinkType} {l.BandwidthMbps} Mbps)"))));
        sb.AppendLine("Son ping sonuçları: " + (pings.Count == 0 ? "yok" :
            string.Join(", ", pings.Select(p => p.Success ? $"{p.RoundtripMs}ms" : "YANIT YOK"))));

        var answer = await _assistant.GenerateAsync(SystemPrompt, [new ChatMessage(ChatRole.User, Protect(sb.ToString()))], ct);
        _audit.Log("AI olay analizi", incident.Title);

        incident.AiSuggestion = answer;
        await Task.Run(() => _incidents.Save(incident), ct);
        return answer;
    }

    /// <summary>Tüm ağ için kısa bir sağlık raporu üretir.</summary>
    public Task<string> SummarizeHealthAsync(CancellationToken ct = default) =>
        AskAsync("Ağın genel sağlık durumunu 5-8 maddede özetle: riskli cihazlar, açık olaylar, " +
                 "gecikmesi yüksek cihazlar ve öncelikli yapılması gerekenler.", ct);

    internal string BuildNetworkContext()
    {
        var devices = _devices.GetAll();
        var links = _links.GetAll();
        var openIncidents = _incidents.GetOpen();

        var sb = new StringBuilder();
        sb.AppendLine($"AĞ DURUMU ({DateTime.Now:g})");
        sb.AppendLine($"Toplam cihaz: {devices.Count}, çevrimiçi: {devices.Count(d => d.Status == DeviceStatus.Cevrimici)}, " +
                      $"çevrimdışı: {devices.Count(d => d.Status == DeviceStatus.Cevrimdisi)}");
        sb.AppendLine("CİHAZLAR:");
        foreach (var d in devices)
            sb.AppendLine($"- [{d.DeviceType}] {d.Name} | {d.IpAddress} | {d.LocationName} | {d.SubnetName} | durum: {d.Status}" +
                          $" | gecikme: {d.LastLatencyMs?.ToString() ?? "-"} ms | {d.GetDetails()}");
        sb.AppendLine("BAĞLANTILAR:");
        foreach (var l in links)
            sb.AppendLine($"- {l.SourceName} <-> {l.TargetName} ({l.LinkType}, {l.BandwidthMbps} Mbps)");
        sb.AppendLine("AÇIK OLAYLAR:");
        if (openIncidents.Count == 0) sb.AppendLine("- yok");
        foreach (var i in openIncidents)
            sb.AppendLine($"- [{i.Severity}] {i.Title} (cihaz: {i.DeviceName}, açılış: {i.OpenedAt:g})");
        return sb.ToString();
    }
}
