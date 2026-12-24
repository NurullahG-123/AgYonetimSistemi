using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Controls;

/// <summary>Köşeleri yuvarlatılmış, isteğe bağlı başlıklı kart. İçeriği Padding alanının içine yerleşir.</summary>
[DesignerCategory("Code")]
public class CardPanel : Panel
{
    private string _title = string.Empty;

    public CardPanel(string title = "")
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Margin = new Padding(8);
        Title = title;
    }

    /// <summary>Kartın sol üstünde gösterilen başlık; boşsa başlık alanı ayrılmaz.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            Padding = string.IsNullOrEmpty(value) ? new Padding(6, 6, 6, 8) : new Padding(20, 54, 20, 16);
            Invalidate();
        }
    }

    /// <summary>Başlığın sağında gösterilen soluk açıklama (ör. "son 24 saat").</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Hint
    {
        get => _hint;
        set { _hint = value; Invalidate(new Rectangle(0, 0, Width, Padding.Top)); }
    }
    private string _hint = string.Empty;

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Theme.PageBack);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.DrawCard(g, ClientRectangle);

        if (string.IsNullOrEmpty(_title)) return;
        var titleFont = Theme.Font(11f, semibold: true);
        TextRenderer.DrawText(g, _title, titleFont, new Point(17, 16), Theme.TextColor);
        if (!string.IsNullOrEmpty(Hint))
        {
            int x = 17 + TextRenderer.MeasureText(_title, titleFont).Width + 4;
            TextRenderer.DrawText(g, Hint, Theme.Font(9f), new Point(x, 19), Theme.MutedText);
        }
    }

    /// <summary>İçerideki düz paneli her temada kart zeminiyle boyar.</summary>
    public void PaintSurface(Panel panel) => panel.Paint += (_, e) => e.Graphics.Clear(Theme.CardBack);

    public void ApplyTheme() => Invalidate();
}
