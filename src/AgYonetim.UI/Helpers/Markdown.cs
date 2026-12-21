using System.Text.RegularExpressions;

namespace AgYonetim.UI.Helpers;

/// <summary>Yapay zeka yanıtlarındaki basit Markdown işaretlerini düz, okunaklı metne çevirir.</summary>
public static partial class Markdown
{
    public static string ToPlainText(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').Select(line =>
        {
            line = Heading().Replace(line, "");             // "## Başlık" → "Başlık"
            line = Bullet().Replace(line, "$1• ");          // "* madde" / "- madde" → "• madde"
            line = Bold().Replace(line, "$1");              // **kalın** → kalın
            line = Code().Replace(line, "$1");              // `kod` → kod
            return line.TrimEnd();
        });
        return Regex.Replace(string.Join(Environment.NewLine, lines), @"(\r?\n){3,}", Environment.NewLine + Environment.NewLine).Trim();
    }

    [GeneratedRegex(@"^\s{0,3}#{1,6}\s+")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(\s*)[\*\-]\s+")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex Code();
}
