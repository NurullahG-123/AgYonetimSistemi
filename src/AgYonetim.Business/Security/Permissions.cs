using AgYonetim.Entities;

namespace AgYonetim.Business.Security;

/// <summary>Uygulamadaki yetkiler. Her servis çağrısı ilgili yetkiyi iş katmanında denetler.</summary>
public enum Permission
{
    /// <summary>Panodaki toplu (özet) sayıları görmek.</summary>
    ViewDashboard,
    /// <summary>Cihaz, konum, alt ağ ve bağlantı ayrıntılarını (IP, MAC vb.) görmek.</summary>
    ViewInventory,
    EditInventory,
    ViewIncidents,
    ManageIncidents,
    RunMonitoring,
    UseAi,
    ExportData,
    ManageUsers,
    ViewAuditLog
}

/// <summary>Rol → yetki eşlemesi (tek doğruluk kaynağı).</summary>
public static class RolePermissions
{
    private static readonly IReadOnlyDictionary<UserRole, HashSet<Permission>> Map = new Dictionary<UserRole, HashSet<Permission>>
    {
        // İzleyici cihaz bilgilerini göremez; yalnızca panodaki toplu durumu izler.
        [UserRole.Izleyici] = [Permission.ViewDashboard],
        [UserRole.Operator] =
        [
            Permission.ViewDashboard, Permission.ViewInventory, Permission.EditInventory, Permission.ViewIncidents,
            Permission.ManageIncidents, Permission.RunMonitoring, Permission.UseAi, Permission.ExportData
        ],
        [UserRole.Yonetici] = [.. Enum.GetValues<Permission>()]
    };

    public static bool Has(UserRole role, Permission permission) =>
        Map.TryGetValue(role, out var set) && set.Contains(permission);

    public static IReadOnlyCollection<Permission> For(UserRole role) =>
        Map.TryGetValue(role, out var set) ? set : [];

    public static string DisplayName(UserRole role) => role switch
    {
        UserRole.Yonetici => "Yönetici",
        UserRole.Operator => "Operatör",
        _ => "İzleyici"
    };
}
