using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;

namespace AgYonetim.UI.Controls;

/// <summary>Sohbet mesajlarını balonlar hâlinde alt alta gösteren kaydırılabilir alan.</summary>
[DesignerCategory("Code")]
public class ChatView : XtraScrollableControl
{
    private const int Gap = 12;
    private const int Side = 20;
    private readonly List<ChatBubble> _bubbles = [];

    public ChatView()
    {
        AlwaysScrollActiveControlIntoView = false;
        Resize += (_, _) => Relayout();
    }

    public ChatBubble Add(string text, ChatRole role, string meta)
    {
        var bubble = new ChatBubble(text, role, meta);
        _bubbles.Add(bubble);
        Controls.Add(bubble);
        Relayout();
        ScrollToEnd();
        return bubble;
    }

    public void Remove(ChatBubble bubble)
    {
        _bubbles.Remove(bubble);
        Controls.Remove(bubble);
        bubble.Dispose();
        Relayout();
    }

    public void Clear()
    {
        foreach (var bubble in _bubbles) bubble.Dispose();
        _bubbles.Clear();
        Controls.Clear();
        Relayout();
    }

    public void ApplyTheme()
    {
        BackColor = Theme.PageBack;
        foreach (var bubble in _bubbles) bubble.Invalidate();
    }

    internal void Relayout()
    {
        int available = ClientSize.Width - 2 * Side - SystemInformation.VerticalScrollBarWidth;
        int maxWidth = Math.Max(200, Math.Min(760, (int)(available * 0.78)));
        int y = Gap + AutoScrollPosition.Y;

        SuspendLayout();
        foreach (var bubble in _bubbles)
        {
            bubble.Measure(bubble.Role == ChatRole.System ? Math.Max(200, available) : maxWidth);
            int x = bubble.Role switch
            {
                ChatRole.User => ClientSize.Width - Side - bubble.Width - SystemInformation.VerticalScrollBarWidth / 2,
                ChatRole.System => (ClientSize.Width - bubble.Width) / 2,
                _ => Side
            };
            bubble.Location = new Point(Math.Max(Side, x), y);
            y += bubble.Height + Gap;
        }
        ResumeLayout();
    }

    internal void ScrollToEnd()
    {
        if (_bubbles.Count > 0) ScrollControlIntoView(_bubbles[^1]);
    }
}

public enum ChatRole { User, Assistant, System }

/// <summary>Tek bir sohbet balonu. Sağ tıkla metin kopyalanabilir.</summary>
[DesignerCategory("Code")]
public class ChatBubble : Control
{
    private const int PadX = 14, PadY = 10, MetaGap = 2;
    private const TextFormatFlags TextFlags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
    private string _meta;
    private Size _textSize, _metaSize;

    public ChatBubble(string text, ChatRole role, string meta)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        Text = text;
        Role = role;
        _meta = meta;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Metni kopyala", null, (_, _) => Clipboard.SetText(Text));
        ContextMenuStrip = menu;
    }

    public ChatRole Role { get; }

    private Font TextFont => Role == ChatRole.System ? Theme.Font(9f) : Theme.Font(10f);
    private static Font MetaFont => Theme.Font(8.25f, semibold: true);

    public void SetText(string text, string meta)
    {
        Text = text;
        _meta = meta;
        (Parent as ChatView)?.Relayout();
        (Parent as ChatView)?.ScrollToEnd();
        Invalidate();
    }

    /// <summary>Verilen en büyük genişliğe göre balon boyutunu hesaplar.</summary>
    public void Measure(int maxWidth)
    {
        int inner = maxWidth - 2 * PadX;
        _textSize = TextRenderer.MeasureText(Text, TextFont, new Size(inner, int.MaxValue), TextFlags);
        _metaSize = string.IsNullOrEmpty(_meta) ? Size.Empty : TextRenderer.MeasureText(_meta, MetaFont);
        int width = Math.Max(_textSize.Width, _metaSize.Width) + 2 * PadX + 2;
        int height = _textSize.Height + 2 * PadY + (_metaSize.IsEmpty ? 0 : _metaSize.Height + MetaGap);
        Size = new Size(Math.Min(maxWidth, width), height);
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Theme.PageBack);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color back, fore, meta;
        switch (Role)
        {
            case ChatRole.User:
                back = Theme.Accent; fore = Color.White; meta = Color.FromArgb(205, 220, 255);
                break;
            case ChatRole.System:
                back = Theme.PageBack; fore = Theme.MutedText; meta = Theme.MutedText;
                break;
            default:
                back = Theme.CardBack; fore = Theme.TextColor; meta = Theme.Accent;
                break;
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.RoundRect(rect, 14))
        using (var brush = new SolidBrush(back))
        {
            g.FillPath(brush, path);
            if (Role == ChatRole.Assistant)
            {
                using var pen = new Pen(Theme.Border);
                g.DrawPath(pen, path);
            }
        }

        int y = PadY;
        if (!_metaSize.IsEmpty)
        {
            TextRenderer.DrawText(g, _meta, MetaFont, new Point(PadX, y), meta, TextFormatFlags.NoPrefix);
            y += _metaSize.Height + MetaGap;
        }
        var textRect = new Rectangle(PadX, y, Width - 2 * PadX, Height - y - PadY + 2);
        var flags = TextFlags | (Role == ChatRole.System ? TextFormatFlags.HorizontalCenter : 0);
        TextRenderer.DrawText(g, Text, TextFont, textRect, fore, flags);
    }
}
