using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Controls;

public record ChartItem(string Label, int Value, Color Color);

/// <summary>Her satırı ad, yuvarlatılmış çubuk ve değerden oluşan sade dağılım listesi.</summary>
[DesignerCategory("Code")]
public class BarList : Control
{
    private IReadOnlyList<ChartItem> _items = [];
    private readonly string _emptyText;

    public BarList(string emptyText)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        _emptyText = emptyText;
        Dock = DockStyle.Fill;
    }

    public void SetItems(IReadOnlyList<ChartItem> items)
    {
        _items = items;
        AccessibleDescription = string.Join(", ", items.Select(i => $"{i.Label}: {i.Value}"));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.CardBack);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_items.Count == 0)
        {
            TextRenderer.DrawText(g, _emptyText, Theme.Font(10f), ClientRectangle, Theme.MutedText);
            return;
        }

        int S(int v) => LogicalToDeviceUnits(v);
        int max = Math.Max(1, _items.Max(i => i.Value)), total = Math.Max(1, _items.Sum(i => i.Value));
        // Sığmayan satırlar yerine kaç kaydın gösterilmediği yazılır.
        // Alçak pencerede ad ve çubuk aynı satıra alınır.
        bool compact = _items.Count * S(34) > Height;
        int capacity = Math.Max(1, Height / S(compact ? 20 : 34)), shown = _items.Count <= capacity ? _items.Count : Math.Max(1, capacity - 1);
        int row = Math.Min(S(52), Height / Math.Max(shown + (shown < _items.Count ? 1 : 0), 1));
        for (int i = 0; i < shown; i++)
        {
            var item = _items[i];
            int y = i * row, text = compact ? Math.Min(row, S(24)) : S(20);
            var value = $"{item.Value}";
            var percent = $"%{Math.Round(100.0 * item.Value / total)}";
            var valueFont = Theme.Font(9.75f, semibold: true);
            int percentWidth = S(42), valueWidth = S(36);
            TextRenderer.DrawText(g, item.Label, Theme.Font(9.5f), new Rectangle(0, y, compact ? (int)(Width * 0.4) : Width - percentWidth - valueWidth, text), Theme.TextColor,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, value, valueFont, new Rectangle(Width - percentWidth - valueWidth, y, valueWidth, text), Theme.TextColor,
                TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, percent, Theme.Font(9f), new Rectangle(Width - percentWidth, y, percentWidth, text), Theme.MutedText,
                TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);

            var track = compact
                ? new RectangleF(Width * 0.42f, y + (text - S(7)) / 2f, Width * 0.58f - percentWidth - valueWidth, S(7))
                : new RectangleF(0, y + text + S(3), Width - 1, S(7));
            using (var path = Theme.RoundRect(track, track.Height / 2))
            using (var brush = new SolidBrush(Theme.Border)) g.FillPath(brush, path);
            if (item.Value == 0) continue;
            using (var path = Theme.RoundRect(track with { Width = Math.Max(track.Height, track.Width * item.Value / max) }, track.Height / 2))
            using (var brush = new SolidBrush(item.Color)) g.FillPath(brush, path);
        }
        if (shown < _items.Count)
            TextRenderer.DrawText(g, $"ve {_items.Count - shown} tane daha", Theme.Font(9f), new Point(0, shown * row), Theme.MutedText, TextFormatFlags.NoPadding);
    }
}

/// <summary>Ortasında tek bir oran, sağında dökümü bulunan halka.</summary>
[DesignerCategory("Code")]
public class RingSummary : Control
{
    private IReadOnlyList<ChartItem> _items = [];
    private string _center = "-", _caption = string.Empty;

    public RingSummary()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Dock = DockStyle.Fill;
    }

    public void SetData(string center, string caption, IReadOnlyList<ChartItem> items)
    {
        (_center, _caption, _items) = (center, caption, items);
        AccessibleDescription = $"{center} {caption}. " + string.Join(", ", items.Select(i => $"{i.Label}: {i.Value}"));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.CardBack);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int S(int v) => LogicalToDeviceUnits(v);

        int diameter = Math.Max(S(60), Math.Min(Math.Min(Height - S(8), (int)(Width * 0.5)), S(230))), thickness = Math.Max(S(8), diameter / 13);
        var ring = new RectangleF(S(6) + thickness / 2f, (Height - diameter + thickness) / 2f, diameter - thickness, diameter - thickness);
        using (var track = new Pen(Theme.Border, thickness)) g.DrawEllipse(track, ring);

        var filled = _items.Where(i => i.Value > 0).ToList();
        float total = Math.Max(1, filled.Sum(i => i.Value)), angle = -90, gap = filled.Count > 1 ? 2.5f : 0;
        foreach (var item in filled)
        {
            float sweep = 360 * item.Value / total;
            using var pen = new Pen(item.Color, thickness);
            g.DrawArc(pen, ring, angle + gap / 2, Math.Max(1, sweep - gap));
            angle += sweep;
        }

        const TextFormatFlags middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding;
        bool small = diameter < S(140);
        var valueFont = Theme.Font(small ? 14f : 23f, semibold: true);
        var captionFont = Theme.Font(9f);
        int valueHeight = TextRenderer.MeasureText(g, "0", valueFont).Height, captionHeight = small ? 0 : TextRenderer.MeasureText(g, "A", captionFont).Height;
        int top = (Height - valueHeight - captionHeight) / 2;
        TextRenderer.DrawText(g, _center, valueFont, new Rectangle((int)ring.X, top, (int)ring.Width, valueHeight), Theme.TextColor, middle);
        if (!small) TextRenderer.DrawText(g, _caption, captionFont, new Rectangle((int)ring.X, top + valueHeight - S(2), (int)ring.Width, captionHeight), Theme.MutedText, middle);

        int x = (int)ring.Right + thickness / 2 + S(34), row = Math.Min(S(36), Height / Math.Max(1, _items.Count)), y = (Height - _items.Count * row) / 2;
        int right = Math.Min(Width - S(4), x + S(230));
        foreach (var item in _items)
        {
            using (var brush = new SolidBrush(item.Color)) g.FillEllipse(brush, x, y + row / 2 - S(5), S(10), S(10));
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, item.Label, Theme.Font(10f), Rectangle.FromLTRB(x + S(20), y, right - S(36), y + row), Theme.TextColor, flags);
            TextRenderer.DrawText(g, item.Value.ToString(), Theme.Font(11f, semibold: true), Rectangle.FromLTRB(right - S(36), y, right, y + row), Theme.TextColor, flags | TextFormatFlags.Right);
            y += row;
        }
    }
}
