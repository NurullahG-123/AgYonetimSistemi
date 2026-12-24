using System.IO;
using System.Drawing.Drawing2D;
using DevExpress.LookAndFeel;
using DevExpress.Utils.Svg;
using DevExpress.XtraCharts;

namespace AgYonetim.UI.Helpers;

/// <summary>
/// Arayüzün ortak görsel dili: vurgu renkleri, yazı tipleri, SVG ikonlar ve
/// açık/koyu temaya göre değişen yüzey renkleri.
/// </summary>
public static class Theme
{
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color Success = Color.FromArgb(22, 163, 74);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);
    public static readonly Color Warning = Color.FromArgb(234, 138, 8);
    public static readonly Color Purple = Color.FromArgb(124, 58, 237);
    public static readonly Color Teal = Color.FromArgb(13, 148, 136);
    public static readonly Color Slate = Color.FromArgb(100, 116, 139);

    /// <summary>Grafiklerde sırayla kullanılan uyumlu renkler.</summary>
    public static readonly Color[] ChartColors =
    [
        Accent, Teal, Purple, Warning, Color.FromArgb(219, 39, 119), Success, Slate, Color.FromArgb(14, 165, 233)
    ];

    /// <summary>WXI (Windows 11 görünümlü) temasının renk paletleri; ilki varsayılandır.</summary>
    public static readonly IReadOnlyList<(string Name, string Palette)> Palettes =
    [
        ("Açık (varsayılan)", "DefaultSkinPalette"),
        ("Ferah", "Clearness"),
        ("Sakin", "Calmness"),
        ("Koyu", "Darkness"),
        ("Koyu gri", "Sharpness")
    ];

    public static string CurrentPalette { get; private set; } = Palettes[0].Palette;

    // ---------------------------------------------------------------- Yazı tipleri

    private static readonly Dictionary<(float, FontStyle, bool), Font> Fonts = new();

    public static Font Font(float size, FontStyle style = FontStyle.Regular, bool semibold = false)
    {
        var key = (size, style, semibold);
        if (!Fonts.TryGetValue(key, out var font))
            Fonts[key] = font = new Font(semibold ? "Segoe UI Semibold" : "Segoe UI", size, style);
        return font;
    }

    // ---------------------------------------------------------------- İkonlar

    /// <summary>Uygulama simgesi (exe'ye gömülü app.ico).</summary>
    public static Icon? AppIcon { get; } = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

    /// <summary>DevExpress ikon kütüphanesinden SVG ikon, ör. "icon%20builder/actions_add".</summary>
    public static SvgImage? Svg(string path) =>
        DevExpress.Images.ImageResourceCache.Default.GetSvgImage($"svgimages/{path}.svg");

    /// <summary>SVG ikonu tek renge boyayarak bitmap'e çevirir (özet kartlarındaki ikonlar için).</summary>
    public static Image? RenderSvg(SvgImage? svg, Color color, int size)
    {
        if (svg == null) return null;
        var palette = new SvgPalette();
        foreach (var name in new[] { "Black", "Blue", "Red", "Yellow", "Green", "Gray" })
            palette.Colors.Add(new SvgColor(name, color));
        return SvgBitmap.Create(svg).Render(palette, size / Math.Max(svg.Width, 1));
    }

    // ---------------------------------------------------------------- Tema

    public static bool IsDark => CardBack.GetBrightness() < 0.4f;

    private static readonly string SettingsFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AgYonetim", "tema.txt");

    public static void SetPalette(string palette)
    {
        ApplyPalette(palette);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
            File.WriteAllText(SettingsFile, palette);
        }
        catch (IOException) { /* Tercih kaydedilemezse uygulama yine çalışır. */ }
        catch (UnauthorizedAccessException) { }
    }

    private static void ApplyPalette(string palette)
    {
        CurrentPalette = palette;
        UserLookAndFeel.Default.SetSkinStyle("WXI", palette);
    }

    /// <summary>Son kullanılan temayı geri yükler.</summary>
    public static void LoadSavedTheme()
    {
        string saved = string.Empty;
        try { if (File.Exists(SettingsFile)) saved = File.ReadAllText(SettingsFile).Trim(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (saved == "koyu") saved = "Darkness"; // önceki sürümün kaydı
        ApplyPalette(Palettes.Any(p => p.Palette == saved) ? saved : Palettes[0].Palette);
    }

    /// <summary>Kartların zemini.</summary>
    public static Color CardBack => LookAndFeelHelper.GetSystemColor(UserLookAndFeel.Default, SystemColors.Window);

    /// <summary>Sayfanın (kartların arkasındaki) zemini.</summary>
    public static Color PageBack => IsDark
        ? LookAndFeelHelper.GetSystemColor(UserLookAndFeel.Default, SystemColors.Control)
        : Color.FromArgb(244, 246, 250);

    /// <summary>Gezinme menüsü her temada koyudur.</summary>
    public static Color SidebarBack => IsDark ? Color.FromArgb(22, 25, 33) : Color.FromArgb(17, 26, 46);
    public static Color SidebarHover => IsDark ? Color.FromArgb(38, 43, 55) : Color.FromArgb(32, 44, 70);

    public static Color TextColor => LookAndFeelHelper.GetSystemColor(UserLookAndFeel.Default, SystemColors.WindowText);
    public static Color MutedText => Blend(TextColor, CardBack, 0.45);
    public static Color Border => Blend(TextColor, CardBack, 0.87);

    /// <summary>Rengi zemine doğru açar: amount = 0 → renk, 1 → zemin.</summary>
    public static Color Blend(Color color, Color background, double amount) => Color.FromArgb(
        (int)(color.R + (background.R - color.R) * amount),
        (int)(color.G + (background.G - color.G) * amount),
        (int)(color.B + (background.B - color.B) * amount));

    /// <summary>Durum rozetleri gibi yarı saydam zeminler için.</summary>
    public static Color Tint(Color color) => Blend(color, CardBack, IsDark ? 0.78 : 0.88);

    /// <summary>Tint zemin üzerinde okunaklı kalan ikon/yazı rengi.</summary>
    public static Color OnTint(Color color) => IsDark ? Blend(color, Color.White, 0.4) : Blend(color, Color.Black, 0.12);

    /// <summary>Kartların ortak zemini: yuvarlak köşe, ince kenarlık ve altta hafif gölge.</summary>
    public static void DrawCard(Graphics g, Rectangle bounds, float radius = 14)
    {
        var rect = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1.5f, bounds.Height - 3f);
        if (!IsDark)
        {
            using var shadow = RoundRect(rect with { Y = rect.Y + 1.6f }, radius);
            using var shade = new SolidBrush(Color.FromArgb(20, 17, 26, 46));
            g.FillPath(shade, shadow);
        }
        using var path = RoundRect(rect, radius);
        using var fill = new SolidBrush(CardBack);
        using var pen = new Pen(Blend(TextColor, CardBack, 0.91));
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // ---------------------------------------------------------------- Grafikler

    private static readonly HashSet<ChartControl> TrendCharts = [];

    /// <summary>Grafiği kart içinde sade görünecek şekilde ayarlar. trend: değer ekseni ve kılavuz çizgileri gösterilir.</summary>
    public static void StyleChart(ChartControl chart, bool trend = false)
    {
        if (trend)
        {
            TrendCharts.Add(chart);
            chart.Disposed += (_, _) => TrendCharts.Remove(chart);
        }
        if (!chart.PaletteRepository.ContainsKey("AgYonetim"))
        {
            var palette = new Palette("AgYonetim");
            foreach (var color in ChartColors)
                palette.Add(new PaletteEntry(color));
            chart.PaletteRepository.Add("AgYonetim", palette);
        }
        chart.PaletteName = "AgYonetim";
        chart.BorderOptions.Visibility = DevExpress.Utils.DefaultBoolean.False;
        chart.Legend.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
        chart.Legend.BackColor = Color.Transparent;
        chart.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;
        chart.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;
        chart.Legend.Direction = LegendDirection.LeftToRight;
        chart.Legend.Font = Font(9f);
        chart.EmptyChartText.Font = Font(10f);
        ApplyChartColors(chart);
    }

    /// <summary>Tema değişince grafiğin zemin ve yazı renklerini günceller.</summary>
    public static void ApplyChartColors(ChartControl chart)
    {
        chart.BackColor = CardBack;
        chart.Legend.TextColor = TextColor;
        chart.EmptyChartText.TextColor = MutedText;
        if (chart.Diagram is XYDiagram xy)
        {
            xy.DefaultPane.BackColor = CardBack;
            xy.DefaultPane.BorderVisible = false;
            foreach (var axis in new Axis[] { xy.AxisX, xy.AxisY })
            {
                axis.Label.TextColor = MutedText;
                axis.Label.Font = Font(9f);
                axis.Color = Border;
                axis.GridLines.Color = Border;
            }
            // Değer ekseni yalnızca zaman serisi (trend) grafiklerinde gösterilir.
            bool trend = TrendCharts.Contains(chart);
            xy.AxisY.Visibility = trend ? DevExpress.Utils.DefaultBoolean.True : DevExpress.Utils.DefaultBoolean.False;
            xy.AxisY.GridLines.Visible = trend;
            xy.AxisY.GridLines.LineStyle.DashStyle = DevExpress.XtraCharts.DashStyle.Dash;
            xy.AxisX.Tickmarks.Visible = false;
            xy.AxisX.Tickmarks.MinorVisible = false;
        }
        foreach (Series series in chart.Series)
            series.Label.TextColor = TextColor;
    }
}
