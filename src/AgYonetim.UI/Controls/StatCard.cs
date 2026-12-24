using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Controls;

/// <summary>Özet kutucuğu: başlık, büyük değer, kısa açıklama ve sağ üstte ikon.</summary>
[DesignerCategory("Code")]
public class StatCard : Control
{
    private readonly string _glyph;
    private string _value = "-";
    private string _hint = string.Empty;

    public StatCard(string caption, Color accent, string glyph)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Caption = caption;
        Accent = accent;
        _glyph = glyph;
        Margin = new Padding(8);
        Dock = DockStyle.Fill;
    }

    public string Caption { get; }
    public Color Accent { get; }

    public void SetValue(string value, string hint)
    {
        _value = value;
        _hint = hint;
        AccessibleName = $"{Caption}: {value} {hint}";
        Invalidate();
    }

    public void ApplyTheme() => Invalidate();

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Theme.PageBack);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int S(int v) => LogicalToDeviceUnits(v);
        Theme.DrawCard(g, ClientRectangle);

        int chip = S(36), pad = S(18);
        var chipRect = new Rectangle(Width - pad - chip, S(16), chip, chip);
        using (var path = Theme.RoundRect(chipRect, S(10)))
        using (var tint = new SolidBrush(Theme.Tint(Accent)))
            g.FillPath(tint, path);
        Glyphs.Draw(g, _glyph, chipRect, S(18), Theme.OnTint(Accent));

        const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        var valueFont = Theme.Font(21f, semibold: true);
        var hintFont = Theme.Font(9f);
        int valueHeight = TextRenderer.MeasureText(g, "0", valueFont).Height, hintHeight = TextRenderer.MeasureText(g, "Ag", hintFont).Height;
        int bottom = Height - S(14);
        TextRenderer.DrawText(g, Caption, Theme.Font(9.5f), new Rectangle(pad, S(16), chipRect.Left - pad - S(6), S(22)), Theme.MutedText, flags);
        TextRenderer.DrawText(g, _value, valueFont, new Rectangle(pad, bottom - hintHeight - valueHeight + S(2), Width - 2 * pad, valueHeight), Theme.TextColor, flags);
        TextRenderer.DrawText(g, _hint, hintFont, new Rectangle(pad, bottom - hintHeight, Width - 2 * pad, hintHeight), Theme.MutedText, flags);
    }
}
