using AgYonetim.Business;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;

namespace AgYonetim.UI.Modules;

/// <summary>Ağ verilerini bilen yapay zeka sohbet asistanı (mesaj balonlu sohbet görünümü).</summary>
public class AiAssistantModule : ModuleBase
{
    private static readonly string[] Suggestions =
    [
        "Çevrimdışı cihazlar hangileri, ne yapmalıyım?",
        "Gecikmesi en yüksek cihazlar hangileri?",
        "Açık olayları önceliğe göre sırala"
    ];

    private readonly ChatView _chat = new() { Dock = DockStyle.Fill };
    private readonly MemoEdit _input = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _send = new() { Text = "Gönder", Dock = DockStyle.Right, Width = 110 };
    private readonly FlowLayoutPanel _chips = new() { Dock = DockStyle.Top, Height = 40, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
    private bool _busy;

    public AiAssistantModule(AppServices services) : base(services)
    {
        Subtitle = services.Ai.IsConfigured
            ? $"{services.Ai.ProviderName} · cihazlar, olaylar ve ping sonuçları her soruda bağlam olarak gönderilir" +
              (services.Ai.SharesIpAddresses ? "" : " · IP adresleri gizlenir")
            : "Gemini API anahtarı tanımlı değil — appsettings.json'a 'Gemini:ApiKey' ekleyin veya GEMINI_API_KEY ortam değişkenini tanımlayın";

        var chatCard = new CardPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        chatCard.Padding = new Padding(8, 8, 8, 10);
        _chat.BackColor = Theme.CardBack;
        chatCard.Controls.Add(_chat);

        // Alt kısım: öneri düğmeleri + mesaj kutusu + Gönder.
        foreach (var text in Suggestions)
        {
            var chip = new SimpleButton { Text = text, AutoSize = true, Height = 30, Margin = new Padding(0, 0, 8, 0) };
            chip.Click += async (_, _) => await SendAsync(text);
            _chips.Controls.Add(chip);
        }

        _input.Properties.NullValuePrompt = "Ağınız hakkında bir soru yazın… (Enter: gönder, Shift+Enter: yeni satır)";
        _input.Properties.ShowNullValuePromptWhenFocused = true;
        _input.Properties.Appearance.Font = Theme.Font(10.5f);
        _input.Properties.ScrollBars = ScrollBars.None;
        _input.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                await SendAsync(_input.Text);
            }
        };

        _send.Appearance.BackColor = Theme.Accent;
        _send.Appearance.ForeColor = Color.White;
        _send.ImageOptions.AllowGlyphSkinning = DevExpress.Utils.DefaultBoolean.True;
        _send.ImageOptions.SvgImage = Theme.Svg("icon%20builder/actions_send");
        _send.ImageOptions.SvgImageSize = new Size(16, 16);
        _send.Click += async (_, _) => await SendAsync(_input.Text);

        var inputRow = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
        inputRow.Controls.Add(_input);
        inputRow.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
        inputRow.Controls.Add(_send);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 116, Padding = new Padding(0, 10, 0, 0) };
        bottom.Controls.Add(inputRow);
        bottom.Controls.Add(_chips);

        Body.Controls.Add(chatCard);
        Body.Controls.Add(bottom);

        AddCommand("Sohbeti temizle", "icon%20builder/actions_clear", ClearChat);
        AddCommand("Ağ sağlık özeti", "icon%20builder/business_idea",
            () => RunAsync("Ağın genel sağlık durumunu özetler misin?", () => Services.Ai.SummarizeHealthAsync()), primary: true)
            .Enabled = services.Ai.IsConfigured;

        _send.Enabled = _chips.Enabled = services.Ai.IsConfigured;
        ShowWelcome();
    }

    public override string Title => "Yapay Zeka Asistanı";

    public override void RefreshData() { }

    protected override void ApplyTheme()
    {
        base.ApplyTheme();
        _chat.ApplyTheme();
    }

    private void ShowWelcome() => _chat.Add(Services.Ai.IsConfigured
            ? "Merhaba! Ağınızdaki cihazlar, bağlantılar ve olaylar hakkında sorularınızı yanıtlayabilirim. " +
              "Aşağıdaki önerilerden birini seçebilir ya da kendi sorunuzu yazabilirsiniz."
            : "Yapay zeka asistanını kullanmak için bir Gemini API anahtarı tanımlayıp uygulamayı yeniden başlatın. Ayrıntılar README dosyasında.",
        ChatRole.Assistant, "Asistan");

    private void ClearChat()
    {
        Services.Ai.ClearHistory();
        _chat.Clear();
        ShowWelcome();
    }

    private Task SendAsync(string question)
    {
        if (string.IsNullOrWhiteSpace(question)) return Task.CompletedTask;
        _input.Text = string.Empty;
        return RunAsync(question.Trim(), () => Services.Ai.AskAsync(question));
    }

    private async Task RunAsync(string displayedQuestion, Func<Task<string>> call)
    {
        if (_busy || !Services.Ai.IsConfigured) return;
        _busy = true;
        _send.Enabled = _chips.Enabled = false;
        _chat.Add(displayedQuestion, ChatRole.User, $"Siz · {DateTime.Now:t}");
        var pending = _chat.Add("Yanıt hazırlanıyor…", ChatRole.Assistant, "Asistan");
        try
        {
            var answer = await call();
            pending.SetText(Markdown.ToPlainText(answer), $"Asistan · {DateTime.Now:t}");
        }
        catch (Exception ex)
        {
            _chat.Remove(pending);
            _chat.Add("Yanıt alınamadı: " + (ex is BusinessException ? ex.Message : ex.GetBaseException().Message), ChatRole.System, "");
        }
        finally
        {
            _busy = false;
            _send.Enabled = _chips.Enabled = true;
            _input.Focus();
        }
    }
}
