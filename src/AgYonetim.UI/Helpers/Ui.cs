using AgYonetim.Business;
using AgYonetim.Entities;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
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

    public static Color SeverityColor(IncidentSeverity severity) => severity switch
    {
        IncidentSeverity.Kritik => Theme.Danger,
        IncidentSeverity.Yuksek => Color.FromArgb(234, 88, 12),
        IncidentSeverity.Orta => Theme.Warning,
        _ => Theme.Accent
    };
}
