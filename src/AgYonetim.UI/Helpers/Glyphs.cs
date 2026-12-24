using AgYonetim.Entities;

namespace AgYonetim.UI.Helpers;

/// <summary>Windows'un Fluent ikon yazı tipindeki tek renkli çizgi ikonlar (Windows 10'da MDL2 karşılıkları kullanılır).</summary>
public static class Glyphs
{
    public const string Home = "\uE80F", Devices = "\uE977", Location = "\uE707", Globe = "\uE774", Link = "\uE71B",
        Topology = "\uF003", Warning = "\uE7BA", Pulse = "\uE9D9", Search = "\uE721", Robot = "\uE99A", Users = "\uE716",
        Audit = "\uF0E3", Menu = "\uE700", Check = "\uE930", Alert = "\uE783", Clock = "\uE917", Chip = "\uE950",
        User = "\uE77B", Bell = "\uEA8F", Network = "\uE968", Shield = "\uEA18", Wifi = "\uE701", Rack = "\uEDA2";

    private static readonly string Family =
        FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    private static readonly Dictionary<float, Font> Fonts = new();
    private static readonly StringFormat Centered = new(StringFormat.GenericTypographic)
    {
        Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoClip | StringFormatFlags.NoWrap
    };

    public static void Draw(Graphics g, string glyph, RectangleF bounds, float pixelSize, Color color)
    {
        if (!Fonts.TryGetValue(pixelSize, out var font))
            Fonts[pixelSize] = font = new Font(Family, pixelSize, GraphicsUnit.Pixel);
        var hint = g.TextRenderingHint;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using var brush = new SolidBrush(color);
        g.DrawString(glyph, font, brush, bounds, Centered);
        g.TextRenderingHint = hint;
    }

    public static string For(Device device) => device switch
    {
        Router => Network,
        Switch => Rack,
        Firewall => Shield,
        AccessPoint => Wifi,
        _ => Devices
    };
}
