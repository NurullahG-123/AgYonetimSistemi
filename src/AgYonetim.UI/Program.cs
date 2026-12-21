using AgYonetim.Business;
using AgYonetim.UI.Helpers;
using DevExpress.XtraEditors;
using DevExpress.XtraSplashScreen;

namespace AgYonetim.UI;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.75f);
        WindowsFormsSettings.ScrollUIMode = ScrollUIMode.Fluent;
        WindowsFormsSettings.AllowRoundedWindowCorners = DevExpress.Utils.DefaultBoolean.True;
        Theme.LoadSavedTheme();

        Application.ThreadException += (_, e) => Ui.ShowError(null, e.Exception);

        AppServices services;
        try
        {
            SplashScreenManager.ShowSkinSplashScreen(title: "Ağ Yönetim Sistemi", subtitle: "Ağ izleme ve envanter yönetimi",
                footer: "Nesne Tabanlı Programlama Dönem Projesi", loading: "Veritabanı hazırlanıyor...");
            var settings = AppSettings.Load(AppContext.BaseDirectory);
            services = new AppServices(settings);
            services.InitializeDatabase();
        }
        catch (Exception ex)
        {
            SplashScreenManager.CloseForm(false);
            Ui.ShowError(null, ex);
            return;
        }
        SplashScreenManager.CloseForm(false);

        // Oturum döngüsü: çıkış yapılırsa veya oturum zaman aşımına uğrarsa yeniden giriş ekranı açılır.
        string? notice = null;
        while (true)
        {
            using (var login = new LoginForm(services, notice))
            {
                if (login.ShowDialog() != DialogResult.OK)
                    return;
            }

            using var main = new MainForm(services);
            Application.Run(main);
            if (main.SignOutReason == null)
            {
                services.Auth.Logout();
                return;
            }
            notice = main.SignOutReason;
        }
    }
}
