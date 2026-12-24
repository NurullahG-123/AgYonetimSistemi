using System.ComponentModel;
using System.Drawing.Drawing2D;
using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Controls;

/// <summary>
/// Ağ haritası: cihazlar kutu, bağlantılar çizgi olarak çizilir. Tekerlek yakınlaştırır, boş alandan
/// sürüklemek haritayı kaydırır, cihazı sürüklemek yerini değiştirir, çift tıklama cihazı açar.
/// </summary>
[DesignerCategory("Code")]
public class TopologyView : Control
{
    private const float NodeWidth = 236, NodeHeight = 52;
    private const int LegendHeight = 34;

    private readonly ToolTip _toolTip = new() { InitialDelay = 300, AutoPopDelay = 15000 };
    private readonly Dictionary<int, PointF> _positions = new(); // düğümlerin sol üst köşesi (harita koordinatı)
    private Dictionary<int, Device> _devices = new();
    private List<NetworkLink> _links = [];

    private float _zoom = 1;
    private PointF _offset;
    private bool _fitPending = true;
    private bool _autoFit = true; // Kullanıcı haritayı kaydırana/yakınlaştırana kadar pencereyle birlikte sığdırılır.

    private Device? _hover, _dragged;
    private bool _panning, _moved;
    private Point _mouseDown;
    private PointF _dragStart;

    public TopologyView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.UserPaint | ControlStyles.Selectable, true);
        Dock = DockStyle.Fill;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AllowMove { get; set; }

    public event Action<Device>? DeviceOpened;
    /// <summary>Cihaz sürüklenip bırakıldığında yeni konumuyla tetiklenir.</summary>
    public event Action<Device, double, double>? DeviceMoved;

    public void SetData(List<Device> devices, List<NetworkLink> links)
    {
        _devices = devices.ToDictionary(d => d.Id);
        _links = links.Where(l => _devices.ContainsKey(l.SourceDeviceId) && _devices.ContainsKey(l.TargetDeviceId)).ToList();
        _hover = null;
        // Otomatik izleme listeyi yenilerse süren sürükleme bozulmasın.
        var draggedPosition = _dragged != null && _devices.ContainsKey(_dragged.Id) ? _positions[_dragged.Id] : (PointF?)null;
        if (draggedPosition == null) _dragged = null;

        _positions.Clear();
        var layout = TopologyLayout.Compute(devices, _links);
        foreach (var d in devices)
            _positions[d.Id] = d is { MapX: { } x, MapY: { } y }
                ? new PointF((float)x, (float)y)
                : new PointF((float)layout[d.Id].X, (float)layout[d.Id].Y);
        if (draggedPosition is { } p) _positions[_dragged!.Id] = p;
        Invalidate();
    }

    /// <summary>Tüm haritayı ekrana sığdırır.</summary>
    public void FitToView()
    {
        _fitPending = false;
        _autoFit = true;
        if (_positions.Count == 0 || Width < 50 || Height < 50) { _fitPending = true; return; }
        const float margin = 24;
        float left = _positions.Values.Min(p => p.X), top = _positions.Values.Min(p => p.Y);
        float width = _positions.Values.Max(p => p.X) + NodeWidth - left, height = _positions.Values.Max(p => p.Y) + NodeHeight - top;
        _zoom = Math.Clamp(Math.Min((Width - 2 * margin) / width, (Height - LegendHeight - 2 * margin) / height), 0.15f, 1.6f);
        _offset = new PointF((Width - width * _zoom) / 2 - left * _zoom, (Height - LegendHeight - height * _zoom) / 2 - top * _zoom);
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_autoFit) _fitPending = true;
    }

    private PointF ToMap(Point p) => new((p.X - _offset.X) / _zoom, (p.Y - _offset.Y) / _zoom);

    private Device? HitTest(Point p)
    {
        var m = ToMap(p);
        return _devices.Values.LastOrDefault(d => new RectangleF(_positions[d.Id], new SizeF(NodeWidth, NodeHeight)).Contains(m));
    }

    // ---------------------------------------------------------------- Fare

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left) return;
        _mouseDown = e.Location;
        _moved = false;
        _toolTip.Hide(this);
        var hit = HitTest(e.Location);
        if (hit != null && AllowMove)
        {
            _dragged = hit;
            _dragStart = _positions[hit.Id];
        }
        else if (hit == null)
        {
            _panning = true;
            _dragStart = _offset;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int dx = e.X - _mouseDown.X, dy = e.Y - _mouseDown.Y;
        if (_dragged != null || _panning)
        {
            // Çift tıklarken oluşan küçük titremeler sürükleme sayılmaz.
            if (!_moved && Math.Abs(dx) < 4 && Math.Abs(dy) < 4) return;
            _moved = true;
            _autoFit = false;
            if (_dragged != null) _positions[_dragged.Id] = new PointF(_dragStart.X + dx / _zoom, _dragStart.Y + dy / _zoom);
            else _offset = new PointF(_dragStart.X + dx, _dragStart.Y + dy);
            Invalidate();
            return;
        }

        var hit = HitTest(e.Location);
        if (hit == _hover) return;
        _hover = hit;
        Cursor = hit != null ? Cursors.Hand : Cursors.Default;
        _toolTip.SetToolTip(this, hit == null ? null : Describe(hit));
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var dragged = _dragged;
        bool moved = _moved;
        _dragged = null;
        _panning = false;
        if (dragged != null && moved)
            DeviceMoved?.Invoke(dragged, _positions[dragged.Id].X, _positions[dragged.Id].Y);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        _dragged = null;
        _panning = false;
        if (e.Button == MouseButtons.Left && HitTest(e.Location) is { } hit) DeviceOpened?.Invoke(hit);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_dragged != null || _panning) return;
        _autoFit = false;
        // İmlecin altındaki nokta sabit kalacak şekilde yakınlaştırılır.
        var anchor = ToMap(e.Location);
        _zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.15f : 1 / 1.15f), 0.15f, 3f);
        _offset = new PointF(e.X - anchor.X * _zoom, e.Y - anchor.Y * _zoom);
        Invalidate();
    }

    private static string Describe(Device d) =>
        $"{d.Name}\n{d.DeviceType} · {d.IpAddress}\nDurum: {Ui.Text(d.Status)}" +
        (d.LastLatencyMs is { } ms ? $" ({ms} ms)" : "") +
        $"\nKonum: {d.LocationName}" + (d.LastSeenAt is { } seen ? $"\nSon görülme: {seen:g}" : "");

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Theme.CardBack);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_fitPending) FitToView();
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

        if (_devices.Count == 0)
        {
            TextRenderer.DrawText(g, "Henüz cihaz yok.", Theme.Font(10.5f), ClientRectangle, Theme.MutedText);
            return;
        }

        DrawDots(g);
        var state = g.Save();
        g.TranslateTransform(_offset.X, _offset.Y);
        g.ScaleTransform(_zoom, _zoom);
        // Yazılar harita birimiyle (piksel) ölçülür; böylece yakınlaştırmayla kutularla birlikte büyür.
        using var nameFont = new Font("Segoe UI Semibold", 14, GraphicsUnit.Pixel);
        using var smallFont = new Font("Segoe UI", 12, GraphicsUnit.Pixel);
        foreach (var link in _links) DrawLink(g, link, smallFont);
        foreach (var device in _devices.Values) DrawNode(g, device, nameFont, smallFont);
        g.Restore(state);
        DrawLegend(g);
    }

    private PointF Center(int id) => new(_positions[id].X + NodeWidth / 2, _positions[id].Y + NodeHeight / 2);

    private void DrawLink(Graphics g, NetworkLink link, Font font)
    {
        var a = Center(link.SourceDeviceId);
        var b = Center(link.TargetDeviceId);
        bool down = _devices[link.SourceDeviceId].Status == DeviceStatus.Cevrimdisi || _devices[link.TargetDeviceId].Status == DeviceStatus.Cevrimdisi;
        bool highlighted = _hover != null && (link.SourceDeviceId == _hover.Id || link.TargetDeviceId == _hover.Id);
        var color = Ui.LinkColor(link.LinkType);
        using var pen = new Pen(down && !highlighted ? Theme.Blend(color, Theme.CardBack, 0.45) : color,
            (link.BandwidthMbps >= 10_000 ? 3f : 1.8f) + (highlighted ? 1.5f : 0));
        if (link.LinkType is LinkType.Kablosuz or LinkType.Vpn) pen.DashStyle = DashStyle.Dash;
        var middle = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        // Yan yana sütunlarda kenardan kenara kavisli, aynı sütunda düz çizgi.
        if (a.X > b.X) (a, b) = (b, a);
        if (b.X - a.X > NodeWidth)
        {
            a.X += NodeWidth / 2;
            b.X -= NodeWidth / 2;
            float bend = Math.Max(20, (b.X - a.X) / 2);
            g.DrawBezier(pen, a, new PointF(a.X + bend, a.Y), new PointF(b.X - bend, b.Y), b);
            // Etiket eğrinin %72'sinde durur; aynı cihazdan çıkan bağlantıların etiketleri böylece ayrışır.
            const float t = 0.72f, s = 1 - t;
            middle = new PointF(
                s * s * s * a.X + 3 * s * s * t * (a.X + bend) + 3 * s * t * t * (b.X - bend) + t * t * t * b.X,
                s * s * (s + 3 * t) * a.Y + t * t * (t + 3 * s) * b.Y);
        }
        else g.DrawLine(pen, a, b);

        var text = link.BandwidthMbps >= 1000 ? $"{link.BandwidthMbps / 1000d:0.#} Gb" : $"{link.BandwidthMbps} Mb";
        var size = g.MeasureString(text, font);
        var box = new RectangleF(middle.X - size.Width / 2, middle.Y - size.Height / 2, size.Width, size.Height);
        using var back = new SolidBrush(Theme.CardBack);
        using var brush = new SolidBrush(Theme.MutedText);
        g.FillRectangle(back, box);
        g.DrawString(text, font, brush, box.Location);
    }

    private void DrawNode(Graphics g, Device device, Font nameFont, Font smallFont)
    {
        var rect = new RectangleF(_positions[device.Id], new SizeF(NodeWidth, NodeHeight));
        var status = Ui.StatusColor(device.Status);
        using (var path = Theme.RoundRect(rect, 10))
        using (var back = new SolidBrush(Theme.CardBack))
        using (var pen = new Pen(device == _hover ? Theme.Accent : Theme.Blend(Theme.TextColor, Theme.CardBack, 0.8), device == _hover ? 2f : 1.2f))
        {
            if (!Theme.IsDark)
            {
                using var shadow = Theme.RoundRect(rect with { Y = rect.Y + 2 }, 10);
                using var shade = new SolidBrush(Color.FromArgb(22, 17, 26, 46));
                g.FillPath(shade, shadow);
            }
            g.FillPath(back, path);
            g.DrawPath(pen, path);
        }

        var badge = new RectangleF(rect.X + 8, rect.Y + 10, 32, 32);
        using (var path = Theme.RoundRect(badge, 8))
        using (var fill = new SolidBrush(Theme.Tint(status)))
            g.FillPath(fill, path);
        Glyphs.Draw(g, Glyphs.For(device), badge, 17, Theme.OnTint(status));
        using (var dot = new SolidBrush(status))
            g.FillEllipse(dot, rect.Right - 17, rect.Y + 10, 8, 8);

        using var line = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter };
        using var text = new SolidBrush(Theme.TextColor);
        using var muted = new SolidBrush(Theme.MutedText);
        g.DrawString(device.Name, nameFont, text, new RectangleF(rect.X + 44, rect.Y + 7, NodeWidth - 64, 19), line);
        g.DrawString(device.IpAddress, smallFont, muted, new RectangleF(rect.X + 44, rect.Y + 27, NodeWidth - 52, 17), line);
    }

    /// <summary>Kaydırma ve yakınlaştırmayı hissettiren soluk nokta ızgarası.</summary>
    private void DrawDots(Graphics g)
    {
        float step = 32 * _zoom;
        while (step < 18) step *= 2;
        using var brush = new SolidBrush(Theme.Blend(Theme.TextColor, Theme.CardBack, 0.87));
        for (float x = _offset.X % step; x < Width; x += step)
            for (float y = _offset.Y % step; y < Height; y += step)
                g.FillRectangle(brush, x, y, 1.5f, 1.5f);
    }

    private void DrawLegend(Graphics g)
    {
        using (var back = new SolidBrush(Theme.CardBack))
            g.FillRectangle(back, 0, Height - LegendHeight, Width, LegendHeight);
        var font = Theme.Font(8.5f);
        int height = TextRenderer.MeasureText(g, "Ag", font).Height;
        int x = 10, y = Height - height - 8;
        void Item(string text, Color color, bool isLine, bool dashed = false)
        {
            if (isLine)
            {
                using var pen = new Pen(color, 2.5f) { DashStyle = dashed ? DashStyle.Dash : DashStyle.Solid };
                g.DrawLine(pen, x, y + height / 2, x + 18, y + height / 2);
                x += 22;
            }
            else
            {
                using var brush = new SolidBrush(color);
                g.FillEllipse(brush, x, y + height / 2 - 4, 8, 8);
                x += 12;
            }
            TextRenderer.DrawText(g, text, font, new Point(x, y), Theme.MutedText, Theme.CardBack, TextFormatFlags.NoPadding);
            x += TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding).Width + 14;
        }
        foreach (var status in Enum.GetValues<DeviceStatus>()) Item(Ui.Text(status), Ui.StatusColor(status), isLine: false);
        foreach (var type in Enum.GetValues<LinkType>())
            Item(Ui.Text(type), Ui.LinkColor(type), isLine: true, dashed: type is LinkType.Kablosuz or LinkType.Vpn);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }
}
