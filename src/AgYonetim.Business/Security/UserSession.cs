using AgYonetim.Entities;

namespace AgYonetim.Business.Security;

/// <summary>Oturum açmış kullanıcıyı tutar ve yetki denetimi yapar.</summary>
public sealed class UserSession
{
    public AppUser? User { get; private set; }

    public bool IsAuthenticated => User != null;

    /// <summary>Denetim kaydında görünen ad.</summary>
    public string Username => User?.Username ?? "sistem";

    public bool Can(Permission permission) =>
        User is { IsActive: true } user && RolePermissions.Has(user.Role, permission);

    /// <summary>Yetki yoksa <see cref="AuthorizationException"/> fırlatır.</summary>
    public void Demand(Permission permission)
    {
        if (!IsAuthenticated)
            throw new AuthorizationException("Bu işlem için oturum açmanız gerekiyor.");
        if (!Can(permission))
            throw new AuthorizationException("Bu işlem için yetkiniz yok. Yetki için sistem yöneticinize başvurun.");
    }

    internal void SignIn(AppUser user) => User = user;

    internal void SignOut() => User = null;
}
