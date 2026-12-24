using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Controls;

/// <summary>
/// Koyu zeminli gezinme menüsü: üstte uygulama adı ve daraltma düğmesi, ortada gruplanmış ekranlar,
/// altta oturumdaki kullanıcı. Fareyle veya ↑ ↓ Enter tuşlarıyla kullanılır.
/// </summary>
[DesignerCategory("Code")]
public class NavSidebar : Control
{
    private sealed class Entry
    {
        public string Text = string.Empty;
        public string? Glyph; // null ise grup başlığıdır
        public Type? Module;
        public int Badge;
        public Rectangle Bounds;
    }

    private const int ExpandedWidth = 236, CollapsedWidth = 68, HeaderHeight = 72, FooterHeight = 68;
    private static readonly Color ItemText = Color.FromArgb(178, 188, 207), HeadingText = Color.FromArgb(108, 121, 146);

    private readonly List<Entry> _entries = [];
    private readonly ToolTip _toolTip = new();
    private readonly string _userName, _role;
    private Rectangle _toggle, _user;
    private object? _hover; // Entry, "toggle" veya "user"
    private Entry? _selected;
    private bool _collapsed;

    public NavSidebar(string userName, string role)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.UserPaint | ControlStyles.Selectable, true);
        (_userName, _role) = (userName, role);
        Dock = DockStyle.Left;
        TabStop = true;
        AccessibleRole = AccessibleRole.MenuBar;
        AccessibleName = "Gezinme menüsü";
        Width = ExpandedWidth;
    }

    public event Action<Type>? ModuleSelected;
    /// <summary>Kullanıcı kartına tıklandı; menünün açılacağı nokta verilir.</summary>
    public event Action<Point>? UserClicked;

    public void AddGroup(string caption) => _entries.Add(new Entry { Text = caption });
    public void AddItem(string text, string glyph, Type module) => _entries.Add(new Entry { Text = text, Glyph = glyph, Module = module });
    public bool Contains(Type module) => _entries.Any(e => e.Module == module);

    public void Select(Type module)
    {
        _selected = _entries.First(e => e.Module == module);
        Invalidate();
    }

    public void SetBadge(Type module, int count)
    {
        if (_entries.FirstOrDefault(e => e.Module == module) is not { } entry || entry.Badge == count) return;
        entry.Badge = count;
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Width = LogicalToDeviceUnits(_collapsed ? CollapsedWidth : ExpandedWidth);
    }

    // ---------------------------------------------------------------- Yerleşim ve etkileşim

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int S(int v) => LogicalToDeviceUnits(v);
        _toggle = new Rectangle(_collapsed ? (Width - S(40)) / 2 : Width - S(50), S(16), S(40), S(40));
        _user = new Rectangle(S(10), Height - S(FooterHeight) + S(6), Width - S(20), S(FooterHeight) - S(16));

        int items = _entries.Count(x => x.Glyph != null), groups = _entries.Count - items;
        int heading = S(_collapsed ? 14 : 30);
        // Alçak pencerede tüm ekranlar görünsün diye satırlar biraz sıkışır.
        int row = items == 0 ? 0 : Math.Clamp((Height - S(HeaderHeight + FooterHeight) - groups * heading) / items, S(26), S(40));
        int y = S(HeaderHeight);
        foreach (var entry in _entries)
        {
            int height = entry.Glyph == null ? heading : row;
            entry.Bounds = new Rectangle(S(10), y, Width - S(20), height);
            y += height;
        }
    }

    private object? HitTest(Point p) =>
        _toggle.Contains(p) ? "toggle" : _user.Contains(p) ? "user" : _entries.FirstOrDefault(x => x.Glyph != null && x.Bounds.Contains(p));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(HitTest(e.Location));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(null);
    }

    private void SetHover(object? target)
    {
        if (Equals(target, _hover)) return;
        _hover = target;
        Cursor = target != null ? Cursors.Hand : Cursors.Default;
        _toolTip.SetToolTip(this, target switch
        {
            "toggle" => _collapsed ? "Menüyü genişlet" : "Menüyü daralt",
            "user" when _collapsed => $"{_userName} · {_role}",
            Entry entry when _collapsed => entry.Text,
            _ => null
        });
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        switch (HitTest(e.Location))
        {
            case "toggle":
                _collapsed = !_collapsed;
                Width = LogicalToDeviceUnits(_collapsed ? CollapsedWidth : ExpandedWidth);
                PerformLayout();
                Invalidate();
                break;
            case "user":
                UserClicked?.Invoke(new Point(_user.Left, _user.Top));
                break;
            case Entry { Module: { } module }:
                ModuleSelected?.Invoke(module);
                break;
        }
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Up or Keys.Down)) return;
        var items = _entries.Where(x => x.Module != null).ToList();
        int index = items.IndexOf(_selected!) + (e.KeyCode == Keys.Down ? 1 : -1);
        if (index >= 0 && index < items.Count) ModuleSelected?.Invoke(items[index].Module!);
        e.Handled = true;
    }

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int S(int v) => LogicalToDeviceUnits(v);
        g.Clear(Theme.SidebarBack);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const TextFormatFlags left = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        if (!_collapsed)
        {
            var logo = new Rectangle(S(18), S(20), S(32), S(32));
            Fill(g, logo, 9, Theme.Accent);
            Glyphs.Draw(g, Glyphs.Topology, logo, S(17), Color.White);
            TextRenderer.DrawText(g, "Ağ Yönetim", Theme.Font(11.5f, semibold: true),
                new Rectangle(logo.Right + S(11), logo.Y, _toggle.Left - logo.Right - S(12), logo.Height), Color.White, left);
        }
        if (Equals(_hover, "toggle")) Fill(g, _toggle, 8, Theme.SidebarHover);
        Glyphs.Draw(g, Glyphs.Menu, _toggle, S(15), ItemText);

        foreach (var entry in _entries)
        {
            if (entry.Glyph == null)
            {
                if (_collapsed)
                {
                    using var pen = new Pen(Theme.SidebarHover);
                    int middle = entry.Bounds.Y + entry.Bounds.Height / 2;
                    if (entry != _entries[0]) g.DrawLine(pen, S(20), middle, Width - S(20), middle);
                }
                else
                {
                    var caption = entry.Bounds with { X = entry.Bounds.X + S(12), Height = entry.Bounds.Height - S(5) };
                    TextRenderer.DrawText(g, entry.Text, Theme.Font(8.25f, semibold: true), caption, HeadingText,
                        TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
                }
                continue;
            }

            bool selected = entry == _selected;
            var pill = Rectangle.Inflate(entry.Bounds, 0, -S(2));
            if (selected) Fill(g, pill, 8, Theme.Accent);
            else if (entry == _hover) Fill(g, pill, 8, Theme.SidebarHover);
            var color = selected ? Color.White : entry == _hover ? Color.White : ItemText;
            var icon = new Rectangle(pill.X + (_collapsed ? 0 : S(6)), pill.Y, _collapsed ? pill.Width : S(34), pill.Height);
            Glyphs.Draw(g, entry.Glyph, icon, S(17), color);

            if (entry.Badge > 0 && _collapsed)
            {
                using var dot = new SolidBrush(Theme.Danger);
                g.FillEllipse(dot, icon.Right - S(16), icon.Y + S(5), S(8), S(8));
            }
            if (_collapsed) continue;

            int right = pill.Right - S(10);
            if (entry.Badge > 0)
            {
                var text = entry.Badge > 99 ? "99+" : entry.Badge.ToString();
                var font = Theme.Font(8.25f, semibold: true);
                int width = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width + S(14);
                var badge = new Rectangle(right - width, pill.Y + (pill.Height - S(20)) / 2, width, S(20));
                Fill(g, badge, 10, selected ? Theme.Blend(Theme.Accent, Color.Black, 0.25) : Theme.Danger);
                TextRenderer.DrawText(g, text, font, badge, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                right = badge.Left - S(6);
            }
            TextRenderer.DrawText(g, entry.Text, Theme.Font(10f, semibold: selected),
                Rectangle.FromLTRB(icon.Right + S(6), pill.Y, right, pill.Bottom), color, left);
        }

        // Kullanıcı kartı
        Fill(g, _user, 10, Equals(_hover, "user") ? Theme.Blend(Theme.SidebarHover, Color.White, 0.06) : Theme.SidebarHover);
        int size = S(32);
        var avatar = new Rectangle(_collapsed ? _user.X + (_user.Width - size) / 2 : _user.X + S(10), _user.Y + (_user.Height - size) / 2, size, size);
        using (var brush = new SolidBrush(Theme.Teal)) g.FillEllipse(brush, avatar);
        TextRenderer.DrawText(g, _userName[..1].ToUpper(), Theme.Font(10.5f, semibold: true), avatar, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (_collapsed) return;
        int x = avatar.Right + S(10), half = _user.Height / 2;
        TextRenderer.DrawText(g, _userName, Theme.Font(9.5f, semibold: true), new Rectangle(x, _user.Y + S(5), _user.Right - x - S(8), half - S(4)), Color.White, left);
        TextRenderer.DrawText(g, _role, Theme.Font(8.5f), new Rectangle(x, _user.Y + half, _user.Right - x - S(8), half - S(6)), ItemText, left);
    }

    private void Fill(Graphics g, Rectangle r, int radius, Color color)
    {
        using var path = Theme.RoundRect(r, LogicalToDeviceUnits(radius));
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }
}
