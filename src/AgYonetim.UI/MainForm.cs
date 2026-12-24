using System.ComponentModel;
using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Business.Services;
using AgYonetim.Entities;
using AgYonetim.UI.Controls;
using AgYonetim.UI.Editors;
using AgYonetim.UI.Helpers;
using AgYonetim.UI.Modules;
using DevExpress.Utils;
using DevExpress.Utils.Menu;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Alerter;
using DevExpress.XtraBars.FluentDesignSystem;

namespace AgYonetim.UI;

/// <summary>
/// Uygulamanın ana penceresi: solda daraltılabilir gezinme menüsü, üstte izleme komutları ve
/// durum bilgisi bulunan başlık çubuğu, ortada seçili modül.
/// </summary>
[DesignerCategory("Code")]
public class MainForm : FluentDesignForm, IMessageFilter
{
    private const string AppTitle = "Ağ Yönetim Sistemi";

    private readonly AppServices _services;
    private readonly FluentDesignFormControl _titleBar = new();
    private readonly NavSidebar _nav;
    private readonly FluentDesignFormContainer _container = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<Type, ModuleBase> _modules = new();
    private readonly System.Windows.Forms.Timer _monitorTimer = new();
    private readonly AlertControl _alerts = new() { AutoFormDelay = 6000 };

    private readonly System.Windows.Forms.Timer _idleTimer = new() { Interval = 5000 };
    private DateTime _lastActivity = DateTime.Now;

    private ModuleBase? _current;
    private bool _monitoring;
    private List<PingResult>? _pendingAlerts; // Toplu kontrol sırasında biriken durum değişiklikleri

    /// <summary>Doluysa form oturum kapatıldığı için kapandı (giriş ekranına dönülür); mesaj giriş ekranında gösterilir.</summary>
    public string? SignOutReason { get; private set; }

    private BarButtonItem _checkAll = null!;
    private BarToggleSwitchItem _autoMonitor = null!;
    private BarStaticItem _monitorStatus = null!;

    public MainForm(AppServices services)
    {
        _services = services;
        Text = AppTitle;
        Size = new Size(1400, 860);
        MinimumSize = new Size(1100, 680);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        KeyPreview = true;
        IconOptions.Icon = Theme.AppIcon;

        SuspendLayout();
        _titleBar.FluentDesignForm = this;
        _nav = BuildNavigation();
        BuildTitleBar();
        Controls.Add(_container);
        Controls.Add(_nav);
        Controls.Add(_titleBar);
        FluentDesignFormControl = _titleBar;
        ControlContainer = _container;
        ResumeLayout(false);

        _monitorTimer.Interval = Math.Max(10, services.Settings.AutoMonitorIntervalSeconds) * 1000;
        _monitorTimer.Tick += async (_, _) => await CheckAllAsync(showProgress: false);
        _services.Monitoring.DeviceStatusChanged += OnDeviceStatusChanged;

        Shown += (_, _) => ShowModule(typeof(DashboardModule));
        FormClosing += (_, _) =>
        {
            _monitorTimer.Stop();
            _idleTimer.Stop();
            Application.RemoveMessageFilter(this);
            _services.Monitoring.DeviceStatusChanged -= OnDeviceStatusChanged;
        };

        // Hareketsizlik zaman aşımı: belirli süre klavye/fare kullanılmazsa oturum kapanır.
        if (services.Settings.IdleTimeoutMinutes > 0)
        {
            Application.AddMessageFilter(this);
            _idleTimer.Tick += (_, _) => CheckIdle();
            _idleTimer.Start();
        }
    }

    private UserSession Session => _services.Session;

    // ------------------------------------------------------------------ Gezinme menüsü

    private NavSidebar BuildNavigation()
    {
        var user = Session.User!;
        var nav = new NavSidebar(user.DisplayName, RolePermissions.DisplayName(user.Role));

        // Menüde yalnızca kullanıcının yetkisi olan ekranlar görünür.
        void Group(string caption, params (string Text, string Glyph, Type Module, Permission Permission)[] items)
        {
            var allowed = items.Where(i => Session.Can(i.Permission)).ToList();
            if (allowed.Count == 0) return;
            nav.AddGroup(caption);
            foreach (var (text, glyph, module, _) in allowed) nav.AddItem(text, glyph, module);
        }
        Group("Genel", ("Pano", Glyphs.Home, typeof(DashboardModule), Permission.ViewDashboard));
        Group("Envanter",
            ("Cihazlar", Glyphs.Devices, typeof(DevicesModule), Permission.ViewInventory),
            ("Topoloji", Glyphs.Topology, typeof(TopologyModule), Permission.ViewInventory),
            ("Bağlantılar", Glyphs.Link, typeof(LinksModule), Permission.ViewInventory),
            ("Alt Ağlar", Glyphs.Globe, typeof(SubnetsModule), Permission.ViewInventory),
            ("Konumlar", Glyphs.Location, typeof(LocationsModule), Permission.ViewInventory));
        Group("Operasyon",
            ("Olaylar", Glyphs.Warning, typeof(IncidentsModule), Permission.ViewIncidents),
            ("SNMP İzleme", Glyphs.Pulse, typeof(SnmpModule), Permission.RunMonitoring),
            ("Ağ Taraması", Glyphs.Search, typeof(NetworkScanModule), Permission.RunMonitoring),
            ("AI Asistan", Glyphs.Robot, typeof(AiAssistantModule), Permission.UseAi));
        Group("Yönetim",
            ("Kullanıcılar", Glyphs.Users, typeof(UsersModule), Permission.ManageUsers),
            ("Denetim Kaydı", Glyphs.Audit, typeof(AuditLogModule), Permission.ViewAuditLog));

        nav.ModuleSelected += ShowModule;
        nav.UserClicked += ShowUserMenu;
        return nav;
    }

    private void ShowUserMenu(Point location)
    {
        var menu = new DXPopupMenu();
        var changePassword = new DXMenuItem("Parolamı değiştir", (_, _) =>
        {
            using var form = new ChangePasswordForm(_services.Auth);
            if (form.ShowDialog(this) == DialogResult.OK)
                Ui.Info(this, "Parolanız değiştirildi.");
        });
        var signOut = new DXMenuItem("Çıkış yap (Ctrl+L)", (_, _) => BeginInvoke(() => SignOut("Oturumunuz kapatıldı.", "Çıkış")));
        menu.Items.Add(changePassword);
        menu.Items.Add(signOut);
        MenuManagerHelper.ShowMenu(menu, DevExpress.LookAndFeel.UserLookAndFeel.Default, null, _nav, location);
    }

    // ------------------------------------------------------------------ Başlık çubuğu

    private void BuildTitleBar()
    {
        _monitorStatus = new BarStaticItem { Caption = "Henüz kontrol yapılmadı", Alignment = BarItemLinkAlignment.Right };
        _monitorStatus.ImageOptions.SvgImage = Theme.Svg("icon%20builder/actions_clock");
        _monitorStatus.ImageOptions.SvgImageSize = new Size(16, 16);
        _monitorStatus.PaintStyle = BarItemPaintStyle.CaptionGlyph;

        _checkAll = new BarButtonItem { Caption = "Tümünü kontrol et", Alignment = BarItemLinkAlignment.Right };
        _checkAll.ImageOptions.SvgImage = Theme.Svg("icon%20builder/actions_refresh");
        _checkAll.ImageOptions.SvgImageSize = new Size(16, 16);
        _checkAll.PaintStyle = BarItemPaintStyle.CaptionGlyph;
        _checkAll.Hint = "Tüm cihazlara şimdi ping at";
        _checkAll.ItemClick += async (_, _) => await CheckAllAsync(showProgress: true);

        _autoMonitor = new BarToggleSwitchItem
        {
            Caption = "Otomatik izleme\u00A0\u00A0\u00A0", // Durum metni uzayınca başlık çubuğu yazının sonunu kırpıyor; boşluklar pay bırakır.
            Hint = $"Tüm cihazları {_services.Settings.AutoMonitorIntervalSeconds} saniyede bir kontrol eder",
            Alignment = BarItemLinkAlignment.Right
        };
        _autoMonitor.CheckedChanged += (_, _) => ToggleAutoMonitor(_autoMonitor.Checked);

        var themeMenu = BuildThemeMenu();

        // Başlık çubuğundaki öğeler de yetkiye göre eklenir.
        var items = new List<BarItem>();
        if (Session.Can(Permission.RunMonitoring)) items.AddRange([_monitorStatus, _checkAll, _autoMonitor]);
        items.Add(themeMenu);
        foreach (var item in items) item.ImageOptions.AllowGlyphSkinning = DefaultBoolean.True;
        _titleBar.Items.AddRange(items.ToArray());
        foreach (var item in items)
            _titleBar.TitleItemLinks.Add(item, beginGroup: item == _checkAll || item == _autoMonitor);
    }

    // ------------------------------------------------------------------ Oturum

    private void SignOut(string reason, string auditAction)
    {
        if (SignOutReason != null) return;
        _monitorTimer.Stop();
        _services.Auth.Logout(auditAction);
        SignOutReason = reason;
        Close();
    }

    public bool PreFilterMessage(ref Message m)
    {
        // Klavye ve fare mesajları kullanıcı etkinliği sayılır.
        const int WM_KEYDOWN = 0x0100, WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204, WM_MOUSEWHEEL = 0x020A;
        if (m.Msg is WM_KEYDOWN or WM_MOUSEMOVE or WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MOUSEWHEEL)
            _lastActivity = DateTime.Now;
        return false;
    }

    private void CheckIdle()
    {
        if (DateTime.Now - _lastActivity < TimeSpan.FromMinutes(_services.Settings.IdleTimeoutMinutes))
            return;

        // Açık bir düzenleme penceresi varsa önce o kapatılır; oturum bir sonraki kontrolde kapanır.
        var dialogs = Application.OpenForms.Cast<Form>().Where(f => f != this && f.Modal).ToList();
        if (dialogs.Count > 0)
        {
            foreach (var dialog in dialogs) dialog.Close();
            return;
        }
        SignOut($"Oturumunuz {_services.Settings.IdleTimeoutMinutes} dakika işlem yapılmadığı için güvenlik amacıyla kapatıldı.",
            "Oturum zaman aşımı");
    }

    /// <summary>WXI temasının renk paletleri; seçili olan işaretli görünür.</summary>
    private BarSubItem BuildThemeMenu()
    {
        var menu = new BarSubItem { Caption = "Tema", Alignment = BarItemLinkAlignment.Right, PaintStyle = BarItemPaintStyle.CaptionGlyph };
        menu.ImageOptions.SvgImageSize = new Size(16, 16);
        void UpdateIcon() => menu.ImageOptions.SvgImage = Theme.Svg(Theme.IsDark ? "icon%20builder/weather_moon" : "icon%20builder/weather_sunny");
        foreach (var (name, palette) in Theme.Palettes)
        {
            var item = new BarCheckItem { Caption = name, GroupIndex = 1, Checked = palette == Theme.CurrentPalette };
            item.ItemClick += (_, _) =>
            {
                Theme.SetPalette(palette);
                UpdateIcon();
            };
            _titleBar.Items.Add(item);
            menu.AddItem(item);
        }
        UpdateIcon();
        return menu;
    }

    // ------------------------------------------------------------------ Modüller

    private void ShowModule(Type moduleType)
    {
        if (!_modules.TryGetValue(moduleType, out var module))
        {
            module = (ModuleBase)Activator.CreateInstance(moduleType, _services)!;
            _modules[moduleType] = module;
        }

        if (_current != module)
        {
            _container.SuspendLayout();
            _container.Controls.Clear();
            _container.Controls.Add(module);
            _container.ResumeLayout();
            _current = module;
        }
        module.RefreshData();
        _nav.Select(moduleType);
        Text = $"{module.Title} — {AppTitle}";
        UpdateIncidentBadge();
    }

    /// <summary>Menüdeki "Olaylar" öğesinde açık olay sayısını gösterir.</summary>
    private void UpdateIncidentBadge()
    {
        if (!_nav.Contains(typeof(IncidentsModule))) return;
        int open = 0;
        try { open = _services.Dashboard.GetStats().OpenIncidents; }
        catch { /* Rozet yalnızca bilgi amaçlı; hata ana akışı bozmasın. */ }
        _nav.SetBadge(typeof(IncidentsModule), open);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.L:
                SignOut("Oturumunuz kapatıldı.", "Çıkış");
                return true;
            case Keys.Control | Keys.N:
                _current?.AddNew();
                return true;
            case Keys.F5:
                _current?.RefreshData();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ------------------------------------------------------------------ İzleme

    private void ToggleAutoMonitor(bool enabled)
    {
        if (enabled)
        {
            _monitorTimer.Start();
            _ = CheckAllAsync(showProgress: false);
        }
        else
        {
            _monitorTimer.Stop();
        }
    }

    private async Task CheckAllAsync(bool showProgress)
    {
        if (_monitoring || !Session.Can(Permission.RunMonitoring)) return;
        _monitoring = true;
        _checkAll.Enabled = false;
        _monitorStatus.Caption = "Cihazlar kontrol ediliyor…";
        _pendingAlerts = [];
        try
        {
            List<PingResult> results = [];
            async Task Work() => results = await _services.Monitoring.CheckAllAsync();

            bool ok;
            if (showProgress)
                ok = await Ui.RunAsync(_container, Work);
            else
            {
                try { await Work(); ok = true; }
                catch (Exception ex) { _monitorStatus.Caption = "İzleme hatası: " + ex.GetBaseException().Message; ok = false; }
            }

            if (ok)
            {
                int online = results.Count(r => r.Success);
                _monitorStatus.Caption = $"Son kontrol {DateTime.Now:t} · {online}/{results.Count} yanıt verdi";
                _current?.RefreshData();
                UpdateIncidentBadge();
            }
        }
        finally
        {
            _monitoring = false;
            _checkAll.Enabled = true;
            ShowPendingAlerts();
        }
    }

    /// <summary>Toplu kontrolde değişen cihazları bildirir: birkaç değişiklik tek tek, fazlası tek bir özet olarak gösterilir.</summary>
    private void ShowPendingAlerts()
    {
        var changes = _pendingAlerts ?? [];
        _pendingAlerts = null;
        if (changes.Count <= 3)
        {
            foreach (var change in changes) ShowAlert(change);
            return;
        }
        int down = changes.Count(c => c.Device.Status == DeviceStatus.Cevrimdisi);
        int up = changes.Count - down;
        var parts = new List<string>();
        if (down > 0) parts.Add($"{down} cihaz erişilemiyor");
        if (up > 0) parts.Add($"{up} cihaz yeniden çevrimiçi");
        _alerts.Show(this, "Cihaz durumları değişti", string.Join(", ", parts) + ".");
    }

    private void OnDeviceStatusChanged(object? sender, PingResult result)
    {
        if (result.OldStatus == DeviceStatus.Bilinmiyor && result.Device.Status == DeviceStatus.Cevrimici)
            return; // İlk kontrolde çevrimiçi çıkan cihazlar için bildirim gösterme.

        if (_pendingAlerts != null)
            _pendingAlerts.Add(result);
        else
            ShowAlert(result);
    }

    private void ShowAlert(PingResult result)
    {
        bool down = result.Device.Status == DeviceStatus.Cevrimdisi;
        var text = down
            ? $"{result.Device.Name} ({result.Device.IpAddress}) erişilemiyor. Otomatik olay kaydı açıldı."
            : $"{result.Device.Name} yeniden çevrimiçi ({result.RoundtripMs} ms).";
        _alerts.Show(this, down ? "Cihaz erişilemiyor" : "Cihaz yeniden çevrimiçi", text);
    }
}
