using AgYonetim.Business;
using AgYonetim.Entities;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraSplashScreen;

namespace AgYonetim.UI.Helpers;

/// <summary>Mesaj kutuları, hata gösterimi ve enum görüntü metinleri için ortak yardımcılar.</summary>
public static class Ui
{
    private const string AppTitle = "Ağ Yönetim Sistemi";

    public static void ShowError(IWin32Window? owner, Exception ex)
    {
        if (ex is BusinessException)
            XtraMessageBox.Show(owner, ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        else
            XtraMessageBox.Show(owner, "Beklenmeyen bir hata oluştu:\n\n" + ex.GetBaseException().Message,
                AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    public static void Info(IWin32Window? owner, string message) =>
        XtraMessageBox.Show(owner, message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(IWin32Window? owner, string message) =>
        XtraMessageBox.Show(owner, message, AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>İşlemi çalıştırır; hata olursa kullanıcıya anlamlı mesaj gösterir.</summary>
    public static bool Run(IWin32Window? owner, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            ShowError(owner, ex);
            return false;
        }
    }

    /// <summary>Uzun süren asenkron işlemi, kontrolün üzerinde "yükleniyor" katmanı göstererek çalıştırır.</summary>
    public static async Task<bool> RunAsync(Control owner, Func<Task> action)
    {
        IOverlaySplashScreenHandle? overlay = null;
        try
        {
            overlay = SplashScreenManager.ShowOverlayForm(owner);
            await action();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            if (overlay != null) { SplashScreenManager.CloseOverlayForm(overlay); overlay = null; }
            ShowError(owner.FindForm(), ex);
            return false;
        }
        finally
        {
            if (overlay != null) SplashScreenManager.CloseOverlayForm(overlay);
        }
    }

    // ---- Enum'ların Türkçe görüntü metinleri ----

    private static readonly Dictionary<Enum, string> EnumTexts = new()
    {
        [DeviceStatus.Bilinmiyor] = "Bilinmiyor",
        [DeviceStatus.Cevrimici] = "Çevrimiçi",
        [DeviceStatus.Cevrimdisi] = "Çevrimdışı",
        [DeviceStatus.Bakimda] = "Bakımda",
        [LinkType.Ethernet] = "Ethernet",
        [LinkType.Fiber] = "Fiber",
        [LinkType.Kablosuz] = "Kablosuz",
        [LinkType.Vpn] = "VPN",
        [IncidentSeverity.Dusuk] = "Düşük",
        [IncidentSeverity.Orta] = "Orta",
        [IncidentSeverity.Yuksek] = "Yüksek",
        [IncidentSeverity.Kritik] = "Kritik",
        [IncidentStatus.Acik] = "Açık",
        [IncidentStatus.Inceleniyor] = "İnceleniyor",
        [IncidentStatus.Cozuldu] = "Çözüldü",
        [WifiBand.GHz24] = "2.4 GHz",
        [WifiBand.GHz5] = "5 GHz",
        [WifiBand.GHz6] = "6 GHz",
        [WifiBand.CiftBant] = "Çift bant",
        [UserRole.Izleyici] = "İzleyici",
        [UserRole.Operator] = "Operatör",
        [UserRole.Yonetici] = "Yönetici"
    };

    public static string Text(Enum value) => EnumTexts.TryGetValue(value, out var t) ? t : value.ToString();

    public static void FillEnum<T>(RepositoryItemImageComboBox properties) where T : struct, Enum
    {
        properties.Items.Clear();
        foreach (var value in Enum.GetValues<T>())
            properties.Items.Add(new ImageComboBoxItem(Text(value), value, -1));
    }

    public static ImageComboBoxEdit CreateEnumEditor<T>() where T : struct, Enum
    {
        var edit = new ImageComboBoxEdit();
        FillEnum<T>(edit.Properties);
        return edit;
    }

    public static RepositoryItemImageComboBox CreateEnumRepository<T>() where T : struct, Enum
    {
        var repo = new RepositoryItemImageComboBox();
        FillEnum<T>(repo);
        return repo;
    }

    public static Color StatusColor(DeviceStatus status) => status switch
    {
        DeviceStatus.Cevrimici => Theme.Success,
        DeviceStatus.Cevrimdisi => Theme.Danger,
        DeviceStatus.Bakimda => Theme.Warning,
        _ => Theme.Slate
    };

    public static Color LinkColor(LinkType type) => type switch
    {
        LinkType.Fiber => Theme.Purple,
        LinkType.Kablosuz => Theme.Teal,
        LinkType.Vpn => Theme.Warning,
        _ => Theme.Accent
    };

    /// <summary>GridModuleBase dışında kullanılan listelerin ortak görünümü.</summary>
    public static void StyleListView(GridView view)
    {
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.RowHeight = 40;
        view.ColumnPanelRowHeight = 38;
        view.FocusRectStyle = DrawFocusRectStyle.None;
        view.CustomDrawColumnHeader += DrawFlatHeader;
        view.Appearance.Row.Font = Theme.Font(9.75f);
        view.Appearance.HeaderPanel.Font = Theme.Font(9f, semibold: true);
        view.BorderStyle = BorderStyles.NoBorder;
    }

    /// <summary>Dikey ayraçsız, sade sütun başlığı (sıralama ve filtre simgeleri korunur).</summary>
    public static void DrawFlatHeader(object sender, ColumnHeaderCustomDrawEventArgs e)
    {
        if (e.Column == null) return;
        e.Cache.FillRectangle(e.Cache.GetSolidBrush(Theme.CardBack), e.Bounds);
        e.Cache.FillRectangle(e.Cache.GetSolidBrush(Theme.Border), new Rectangle(e.Bounds.X, e.Bounds.Bottom - 1, e.Bounds.Width, 1));
        TextRenderer.DrawText(e.Cache.Graphics, e.Column.GetCaption(), Theme.Font(9f, semibold: true), e.Info.CaptionRect, Theme.MutedText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        e.Info.InnerElements.DrawObjects(e.Info, e.Info.Cache, Point.Empty);
        e.Handled = true;
    }

    public static Color SeverityColor(IncidentSeverity severity) => severity switch
    {
        IncidentSeverity.Kritik => Theme.Danger,
        IncidentSeverity.Yuksek => Color.FromArgb(234, 88, 12),
        IncidentSeverity.Orta => Theme.Warning,
        _ => Theme.Accent
    };
}
