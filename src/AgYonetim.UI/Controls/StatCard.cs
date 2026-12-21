using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;
using DevExpress.Utils.Svg;

namespace AgYonetim.UI.Controls;

/// <summary>Panodaki özet kutucuğu: renkli ikon, büyük değer, başlık ve kısa açıklama.</summary>
[DesignerCategory("Code")]
public class StatCard : Control
{
    private readonly SvgImage? _icon;
    private Image? _iconImage;
    private string _value = "-";
    private string _hint = string.Empty;

    public StatCard(string caption, Color accent, string iconPath)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Caption = caption;
        Accent = accent;
        _icon = Theme.Svg(iconPath);
        Margin = new Padding(8);
        Dock = DockStyle.Fill;
    }

    public string Caption { get; }
    public Color Accent { get; }

    public void SetValue(string value, string hint)
    {
        _value = value;
        _hint = hint;
        Invalidate();
    }

    public void ApplyTheme()
    {
        _iconImage?.Dispose();
        _iconImage = null;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Theme.PageBack);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.RoundRect(rect, 12))
        using (var fill = new SolidBrush(Theme.CardBack))
        using (var pen = new Pen(Theme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        // İkon: vurgu renginin açık tonunda yuvarlak zemin üzerinde.
        const int circle = 44;
        int top = (Height - circle) / 2;
        var circleRect = new Rectangle(18, top, circle, circle);
        using (var path = Theme.RoundRect(circleRect, 12))
        using (var tint = new SolidBrush(Theme.Tint(Accent)))
            g.FillPath(tint, path);
        _iconImage ??= Theme.RenderSvg(_icon, Accent, 22);
        if (_iconImage != null)
            g.DrawImage(_iconImage, circleRect.X + (circle - _iconImage.Width) / 2, circleRect.Y + (circle - _iconImage.Height) / 2);

        int x = circleRect.Right + 14;
        int width = Math.Max(10, Width - x - 12);
        var captionFont = Theme.Font(9.5f);
        var valueFont = Theme.Font(20f, semibold: true);
        var hintFont = Theme.Font(8.75f);
        int captionH = TextRenderer.MeasureText(g, "Ag", captionFont).Height;
        int valueH = TextRenderer.MeasureText(g, "0", valueFont).Height;
        int hintH = string.IsNullOrEmpty(_hint) ? 0 : TextRenderer.MeasureText(g, "Ag", hintFont).Height;
        int y = (Height - captionH - valueH - hintH + 6) / 2;

        const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, Caption, captionFont, new Rectangle(x, y, width, captionH), Theme.MutedText, flags);
        y += captionH - 3;
        TextRenderer.DrawText(g, _value, valueFont, new Rectangle(x - 1, y, width, valueH), Theme.TextColor, flags);
        y += valueH - 3;
        if (hintH > 0)
            TextRenderer.DrawText(g, _hint, hintFont, new Rectangle(x, y, width, hintH),
                Theme.IsDark ? Theme.Blend(Accent, Color.White, 0.3) : Accent, flags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _iconImage?.Dispose();
        base.Dispose(disposing);
    }
}
