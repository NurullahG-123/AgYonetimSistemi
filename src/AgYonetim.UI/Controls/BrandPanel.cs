using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Controls;

/// <summary>Giriş ekranının sol yarısı: küçük bir ağ topolojisi çizimi ve uygulama adı.</summary>
[DesignerCategory("Code")]
public class BrandPanel : Control
{
    // Düğümler panel boyutuna oranla (x, y); bağlantılar düğüm numaralarıyla.
    private static readonly (float X, float Y, string Glyph)[] Nodes =
    [
        (0.50f, 0.13f, Glyphs.Globe), (0.50f, 0.30f, Glyphs.Shield), (0.22f, 0.44f, Glyphs.Rack),
        (0.78f, 0.44f, Glyphs.Network), (0.14f, 0.61f, Glyphs.Devices), (0.42f, 0.61f, Glyphs.Devices), (0.80f, 0.61f, Glyphs.Wifi)
    ];
    private static readonly (int From, int To)[] Links = [(0, 1), (1, 2), (1, 3), (2, 4), (2, 5), (3, 6)];

    public BrandPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int S(int v) => LogicalToDeviceUnits(v);
        g.Clear(Theme.SidebarBack);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        PointF At(int i) => new(Nodes[i].X * Width, Nodes[i].Y * Height);
        using (var pen = new Pen(Color.FromArgb(70, 92, 140), S(2)))
            foreach (var (from, to) in Links)
            {
                PointF a = At(from), b = At(to);
                float middle = (a.Y + b.Y) / 2;
                g.DrawBezier(pen, a, new PointF(a.X, middle), new PointF(b.X, middle), b);
            }
        for (int i = 0; i < Nodes.Length; i++)
        {
            float size = S(i == 1 ? 54 : 42);
            var box = new RectangleF(At(i).X - size / 2, At(i).Y - size / 2, size, size);
            using var path = Theme.RoundRect(box, S(12));
            using var fill = new SolidBrush(i == 1 ? Theme.Accent : Theme.SidebarHover);
            using var border = new Pen(Color.FromArgb(70, 92, 140));
            g.FillPath(fill, path);
            if (i != 1) g.DrawPath(border, path);
            Glyphs.Draw(g, Nodes[i].Glyph, box, S(i == 1 ? 25 : 19), i == 1 ? Color.White : Color.FromArgb(178, 194, 226));
        }

        int x = S(32), y = Height - S(128);
        TextRenderer.DrawText(g, "Ağ Yönetim Sistemi", Theme.Font(16f, semibold: true), new Point(x, y), Color.White, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "Cihazlarınızı izleyin, arızaları takip edin,\nağınızı tek ekrandan yönetin.", Theme.Font(9.75f),
            new Rectangle(x, y + S(38), Width - x - S(16), S(50)), Color.FromArgb(160, 174, 204), TextFormatFlags.NoPadding);
    }
}
