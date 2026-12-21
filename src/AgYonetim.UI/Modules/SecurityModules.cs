using AgYonetim.Business;
using AgYonetim.Business.Security;
using AgYonetim.Entities;
using AgYonetim.UI.Editors;
using AgYonetim.UI.Helpers;

namespace AgYonetim.UI.Modules;

/// <summary>Kullanıcı hesapları ve rolleri (yalnızca Yönetici).</summary>
public class UsersModule : GridModuleBase<AppUser>
{
    public UsersModule(AppServices services) : base(services)
    {
        View.RowStyle += (_, e) =>
        {
            if (View.GetRow(e.RowHandle) is AppUser { IsActive: false })
                e.Appearance.ForeColor = Theme.MutedText;
        };
    }

    public override string Title => "Kullanıcılar";
    protected override Permission? EditPermission => Permission.ManageUsers;

    protected override string DescribeList(List<AppUser> items) =>
        $"{items.Count} kullanıcı · {items.Count(u => u.Role == UserRole.Yonetici)} yönetici · " +
        $"{items.Count(u => !u.IsActive)} devre dışı · parolalar PBKDF2 ile özetlenerek saklanır";

    protected override void ConfigureColumns()
    {
        AddColumn(nameof(AppUser.Username), "Kullanıcı adı", 150);
        AddColumn(nameof(AppUser.FullName), "Ad soyad", 180);
        AddBadgeColumn<UserRole>(nameof(AppUser.Role), "Rol", r => r switch
        {
            UserRole.Yonetici => Theme.Purple,
            UserRole.Operator => Theme.Accent,
            _ => Theme.Slate
        }, 120);
        AddColumn(nameof(AppUser.IsActive), "Etkin", 70);
        AddColumn(nameof(AppUser.IsLocked), "Kilitli", 70);
        AddColumn(nameof(AppUser.LastLoginAt), "Son giriş", 140, "g");
        AddColumn(nameof(AppUser.CreatedAt), "Oluşturulma", 140, "g");
    }

    protected override List<AppUser> LoadItems() => Services.Auth.GetUsers();

    protected override bool ShowEditor(AppUser? item)
    {
        using var form = new UserEditForm(Services.Auth, item);
        return form.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override void DeleteItem(AppUser item) => Services.Auth.DeleteUser(item);
    protected override string DescribeItem(AppUser item) => $"'{item.Username}' kullanıcısı";
}

/// <summary>Denetim kaydı: girişler, başarısız denemeler ve kayıt değişiklikleri (salt okunur).</summary>
public class AuditLogModule : GridModuleBase<AuditLog>
{
    public AuditLogModule(AppServices services) : base(services)
    {
        View.RowStyle += (_, e) =>
        {
            if (View.GetRow(e.RowHandle) is AuditLog log &&
                (log.Action.Contains("başarısız", StringComparison.OrdinalIgnoreCase) ||
                 log.Action.Contains("kilit", StringComparison.OrdinalIgnoreCase) ||
                 log.Action.Contains("engellendi", StringComparison.OrdinalIgnoreCase)))
                e.Appearance.ForeColor = Theme.Danger;
        };
    }

    public override string Title => "Denetim Kaydı";
    protected override Permission? EditPermission => null;

    protected override string DescribeList(List<AuditLog> items) =>
        $"Son {items.Count} kayıt · {items.Count(l => l.Action.StartsWith("Giriş başarısız"))} başarısız giriş denemesi";

    protected override void ConfigureColumns()
    {
        AddColumn(nameof(AuditLog.CreatedAt), "Zaman", 150, "G");
        AddColumn(nameof(AuditLog.Username), "Kullanıcı", 120);
        AddColumn(nameof(AuditLog.Action), "İşlem", 180);
        AddColumn(nameof(AuditLog.Details), "Ayrıntı", 420);
    }

    protected override List<AuditLog> LoadItems() => Services.Audit.GetRecent(1000);
    protected override bool ShowEditor(AuditLog? item) => false;
    protected override void DeleteItem(AuditLog item) { }
    protected override string DescribeItem(AuditLog item) => item.Action;
}
