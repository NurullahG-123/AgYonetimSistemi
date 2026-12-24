using System.ComponentModel;
using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.UI.Helpers;
using DevExpress.LookAndFeel;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;

namespace AgYonetim.UI.Modules;

/// <summary>
/// Ana formda gösterilen tüm ekranların (modüllerin) soyut temeli.
/// Üstte başlık + alt başlık ve sağda komut düğmeleri bulunur; içerik <see cref="Body"/> içine yerleşir.
/// </summary>
[DesignerCategory("Code")]
public abstract class ModuleBase : XtraUserControl
{
    protected readonly AppServices Services;

    /// <summary>Oturumdaki kullanıcı; komutlar yetkiye göre gösterilir (asıl denetim iş katmanındadır).</summary>
    protected UserSession Session => Services.Session;

    /// <summary>Ekranın içerik alanı (başlığın altı).</summary>
    protected readonly Panel Body = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0) };

    private readonly LabelControl _title = new();
    private readonly LabelControl _subtitle = new();
    private readonly FlowLayoutPanel _commands = new()
    {
        Dock = DockStyle.Right,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        WrapContents = false,
        Padding = new Padding(0, 14, 0, 0)
    };

    protected ModuleBase(AppServices services)
    {
        Services = services;
        Dock = DockStyle.Fill;
        Padding = new Padding(30, 14, 30, 22);

        _title.Appearance.Font = Theme.Font(20f, semibold: true);
        _title.Location = new Point(0, 4);
        _subtitle.Appearance.Font = Theme.Font(9.75f);
        _subtitle.Location = new Point(2, 46);

        var header = new Panel { Dock = DockStyle.Top, Height = 84 };
        header.Controls.Add(_commands);
        header.Controls.Add(_title);
        header.Controls.Add(_subtitle);

        Controls.Add(Body);
        Controls.Add(header);

        UserLookAndFeel.Default.StyleChanged += OnThemeChanged;
    }

    public abstract string Title { get; }

    /// <summary>Başlığın altındaki açıklama; listeler kayıt sayısı gibi canlı bilgilerle günceller.</summary>
    protected string Subtitle
    {
        get => _subtitle.Text;
        set => _subtitle.Text = value;
    }

    public abstract void RefreshData();

    public virtual void AddNew() { }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _title.Text = Title;
        ApplyTheme();
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (!IsDisposed) ApplyTheme();
    }

    /// <summary>Açık/koyu tema değişince özel çizilen renkleri yeniler.</summary>
    protected virtual void ApplyTheme()
    {
        BackColor = Theme.PageBack;
        foreach (var split in Body.Controls.OfType<SplitContainerControl>())
            split.Appearance.BackColor = split.Panel1.Appearance.BackColor = split.Panel2.Appearance.BackColor = Theme.PageBack;
        _title.Appearance.ForeColor = Theme.TextColor;
        _subtitle.Appearance.ForeColor = Theme.MutedText;
        foreach (var control in Body.Controls.OfType<Control>().SelectMany(Descendants).Prepend(Body))
            control.Invalidate();
    }

    private static IEnumerable<Control> Descendants(Control root) =>
        root.Controls.OfType<Control>().SelectMany(Descendants).Prepend(root);

    // ---------------------------------------------------------------- Komutlar

    /// <summary>Başlığın sağına bir komut düğmesi ekler. Birincil düğme vurgu rengiyle çizilir.</summary>
    protected SimpleButton AddCommand(string text, string icon, Action onClick, bool primary = false, string? tooltip = null)
    {
        var button = new SimpleButton
        {
            Text = text,
            Height = 34,
            Margin = new Padding(8, 0, 0, 0),
            Padding = new Padding(8, 0, 8, 0),
            AutoSize = true,
            MinimumSize = new Size(0, 34), // Metin değişince AutoSize yüksekliği küçültmesin.
            ToolTip = tooltip ?? string.Empty
        };
        button.ImageOptions.SvgImage = Theme.Svg(icon);
        button.ImageOptions.SvgImageSize = new Size(16, 16);
        if (primary)
        {
            button.Appearance.BackColor = Theme.Accent;
            button.Appearance.ForeColor = Color.White;
        }
        button.ImageOptions.AllowGlyphSkinning = DevExpress.Utils.DefaultBoolean.True; // İkonlar yazıyla aynı renkte.
        button.Click += (_, _) => onClick();
        _commands.Controls.Add(button);
        return button;
    }

    protected SimpleButton AddCommand(string text, string icon, Func<Task> onClick, bool primary = false, string? tooltip = null) =>
        AddCommand(text, icon, () => { _ = onClick(); }, primary, tooltip);

    /// <summary>Açılır menülü komut düğmesi (ör. Dışa aktar → Excel / PDF / Yazdır).</summary>
    protected DropDownButton AddMenuCommand(string text, string icon, params (string Text, string Icon, Action OnClick)[] items)
    {
        var menu = new DXPopupMenu();
        foreach (var (itemText, itemIcon, onClick) in items)
        {
            var item = new DXMenuItem(itemText, (_, _) => onClick());
            item.ImageOptions.SvgImage = Theme.Svg(itemIcon);
            item.ImageOptions.SvgImageSize = new Size(16, 16);
            menu.Items.Add(item);
        }
        var button = new DropDownButton
        {
            Text = text,
            Height = 34,
            Margin = new Padding(8, 0, 0, 0),
            AutoSize = true,
            DropDownControl = menu,
            ActAsDropDown = true
        };
        button.ImageOptions.SvgImage = Theme.Svg(icon);
        button.ImageOptions.SvgImageSize = new Size(16, 16);
        button.ImageOptions.AllowGlyphSkinning = DevExpress.Utils.DefaultBoolean.True;
        button.MinimumSize = new Size(0, 34);
        _commands.Controls.Add(button);
        return button;
    }

    /// <summary>Son eklenen düğmeyi komut çubuğunun başına taşır.</summary>
    protected void MoveCommandFirst(Control command) => _commands.Controls.SetChildIndex(command, 0);

    protected override void Dispose(bool disposing)
    {
        if (disposing) UserLookAndFeel.Default.StyleChanged -= OnThemeChanged;
        base.Dispose(disposing);
    }
}
