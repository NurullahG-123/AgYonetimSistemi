namespace AgYonetim.Entities;

/// <summary>Uygulamaya giriş yapabilen kullanıcı. Parola yalnızca tuzlanmış özet (hash) olarak saklanır.</summary>
public class AppUser : BaseEntity
{
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }

    /// <summary>"PBKDF2-SHA512$iterasyon$tuz$özet" biçiminde parola özeti; düz parola asla saklanmaz.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Izleyici;
    public bool IsActive { get; set; } = true;

    /// <summary>Art arda yapılan hatalı giriş sayısı (başarılı girişte sıfırlanır).</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>Dolu ise hesap bu zamana kadar kilitlidir.</summary>
    public DateTime? LockoutEnd { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public bool IsLockedOut(DateTime now) => LockoutEnd is { } end && end > now;

    /// <summary>Listede gösterim için: hesap şu an kilitli mi?</summary>
    public bool IsLocked => IsLockedOut(DateTime.Now);

    public string DisplayName => string.IsNullOrWhiteSpace(FullName) ? Username : FullName;
}
