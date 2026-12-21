using AgYonetim.Business.Validation;
using AgYonetim.DataAccess;
using AgYonetim.Entities;

namespace AgYonetim.Business.Security;

/// <summary>
/// Giriş/çıkış, ilk yönetici hesabının oluşturulması, parola değiştirme ve kullanıcı yönetimi.
/// Art arda <see cref="MaxFailedAttempts"/> hatalı girişte hesap <see cref="LockoutDuration"/> süreyle kilitlenir.
/// </summary>
public class AuthService
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);
    private const string InvalidCredentials = "Kullanıcı adı veya parola hatalı.";

    private readonly UserRepository _users;
    private readonly UserSession _session;
    private readonly AuditService _audit;
    private readonly UserValidator _validator = new();

    public AuthService(UserRepository users, UserSession session, AuditService audit)
    {
        _users = users;
        _session = session;
        _audit = audit;
    }

    public UserSession Session => _session;

    /// <summary>Hiç kullanıcı yoksa ilk açılışta yönetici hesabı oluşturulmalıdır.</summary>
    public bool HasAnyUser() => Execute(() => _users.Count() > 0);

    // ------------------------------------------------------------------ Giriş / çıkış

    public AppUser Login(string username, string password)
    {
        username = (username ?? string.Empty).Trim();
        if (username.Length == 0 || string.IsNullOrEmpty(password))
            throw new AuthorizationException("Kullanıcı adı ve parola girilmelidir.");

        var user = Execute(() => _users.FindByUsername(username));
        var now = DateTime.Now;

        if (user == null)
        {
            // Kullanıcı yoksa da özet hesaplanır: yanıt süresi kullanıcı adının varlığını ele vermez.
            PasswordHasher.Verify(password, PasswordHasher.DummyHash);
            _audit.Log("Giriş başarısız", "Bilinmeyen kullanıcı adı", username);
            throw new AuthorizationException(InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            _audit.Log("Giriş engellendi", "Hesap kilitli", user.Username);
            var minutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEnd!.Value - now).TotalMinutes));
            throw new AuthorizationException($"Çok sayıda hatalı giriş nedeniyle hesap kilitlendi. {minutes} dakika sonra tekrar deneyin.");
        }

        if (!PasswordHasher.Verify(password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEnd = now.Add(LockoutDuration);
                user.FailedLoginCount = 0;
                _audit.Log("Hesap kilitlendi", $"{MaxFailedAttempts} hatalı giriş", user.Username);
            }
            Execute(() => _users.UpdateLoginState(user));
            _audit.Log("Giriş başarısız", "Hatalı parola", user.Username);
            throw new AuthorizationException(InvalidCredentials);
        }

        if (!user.IsActive)
        {
            _audit.Log("Giriş engellendi", "Hesap devre dışı", user.Username);
            throw new AuthorizationException("Bu hesap devre dışı bırakılmış. Sistem yöneticinize başvurun.");
        }

        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = now;
        Execute(() => _users.UpdateLoginState(user));
        _session.SignIn(user);
        _audit.Log("Giriş", RolePermissions.DisplayName(user.Role));
        return user;
    }

    public void Logout(string reason = "Çıkış")
    {
        if (!_session.IsAuthenticated) return;
        _audit.Log(reason);
        _session.SignOut();
    }

    /// <summary>İlk açılış: henüz hiç kullanıcı yokken yönetici hesabı oluşturur ve oturum açar.</summary>
    public AppUser CreateInitialAdmin(string username, string? fullName, string password)
    {
        if (HasAnyUser())
            throw new AuthorizationException("Sistemde zaten kullanıcı var; ilk yönetici yalnızca kurulumda oluşturulabilir.");

        var user = new AppUser { Username = username, FullName = fullName, Role = UserRole.Yonetici, IsActive = true };
        Normalize(user);
        ValidateUser(user);
        ValidatePassword(password, user.Username);
        user.PasswordHash = PasswordHasher.Hash(password);
        Execute(() => _users.Add(user));
        _audit.Log("İlk yönetici oluşturuldu", user.Username, user.Username);
        return Login(user.Username, password);
    }

    public void ChangeOwnPassword(string currentPassword, string newPassword)
    {
        var user = _session.User ?? throw new AuthorizationException("Bu işlem için oturum açmanız gerekiyor.");
        var stored = Execute(() => _users.GetById(user.Id)) ?? throw new AuthorizationException("Kullanıcı bulunamadı.");
        if (!PasswordHasher.Verify(currentPassword ?? string.Empty, stored.PasswordHash))
        {
            _audit.Log("Parola değiştirilemedi", "Mevcut parola hatalı");
            throw new AuthorizationException("Mevcut parola hatalı.");
        }
        if (currentPassword == newPassword)
            throw new ValidationException(["Yeni parola mevcut paroladan farklı olmalıdır."]);
        ValidatePassword(newPassword, stored.Username);
        Execute(() => _users.UpdatePasswordHash(stored.Id, PasswordHasher.Hash(newPassword)));
        _audit.Log("Parola değiştirildi");
    }

    // ------------------------------------------------------------------ Kullanıcı yönetimi (yalnızca Yönetici)

    public List<AppUser> GetUsers()
    {
        _session.Demand(Permission.ManageUsers);
        return Execute(() => _users.GetAll());
    }

    /// <summary>Kullanıcı ekler/günceller. Yeni kullanıcıda parola zorunludur; düzenlemede boşsa parola değişmez.</summary>
    public void SaveUser(AppUser user, string? newPassword)
    {
        _session.Demand(Permission.ManageUsers);
        bool isNew = user.IsNew;
        Normalize(user);
        ValidateUser(user);
        if (isNew || !string.IsNullOrEmpty(newPassword))
            ValidatePassword(newPassword ?? string.Empty, user.Username);

        Execute(() =>
        {
            if (_users.Any(u => u.Username == user.Username && u.Id != user.Id))
                throw new BusinessException($"'{user.Username}' kullanıcı adı zaten kullanılıyor.");

            if (!user.IsNew)
            {
                var existing = _users.GetById(user.Id) ?? throw new BusinessException("Kullanıcı bulunamadı.");
                bool losesAdmin = existing.Role == UserRole.Yonetici && existing.IsActive &&
                                  (user.Role != UserRole.Yonetici || !user.IsActive);
                if (losesAdmin && ActiveAdminCount() <= 1)
                    throw new BusinessException("Sistemde en az bir etkin yönetici kalmalıdır.");
                if (user.Id == _session.User!.Id && (user.Role != UserRole.Yonetici || !user.IsActive))
                    throw new BusinessException("Kendi yönetici yetkinizi kaldıramaz veya hesabınızı devre dışı bırakamazsınız.");
                user.PasswordHash = existing.PasswordHash;
                user.FailedLoginCount = existing.FailedLoginCount;
                user.LockoutEnd = existing.LockoutEnd;
                user.LastLoginAt = existing.LastLoginAt;
            }

            if (!string.IsNullOrEmpty(newPassword))
            {
                user.PasswordHash = PasswordHasher.Hash(newPassword);
                user.FailedLoginCount = 0;
                user.LockoutEnd = null; // Parola sıfırlama kilidi de kaldırır.
            }

            if (user.IsNew) _users.Add(user);
            else _users.Update(user);
        });

        _audit.Log(isNew ? "Kullanıcı eklendi" : "Kullanıcı güncellendi",
            $"{user.Username} ({RolePermissions.DisplayName(user.Role)}{(user.IsActive ? "" : ", devre dışı")})" +
            (string.IsNullOrEmpty(newPassword) ? "" : ", parola belirlendi"));
    }

    public void DeleteUser(AppUser user)
    {
        _session.Demand(Permission.ManageUsers);
        if (user.Id == _session.User!.Id)
            throw new BusinessException("Kendi hesabınızı silemezsiniz.");
        Execute(() =>
        {
            if (user.Role == UserRole.Yonetici && user.IsActive && ActiveAdminCount() <= 1)
                throw new BusinessException("Sistemde en az bir etkin yönetici kalmalıdır.");
            _users.Delete(user);
        });
        _audit.Log("Kullanıcı silindi", user.Username);
    }

    // ------------------------------------------------------------------ Kurallar

    /// <summary>Parola politikası: en az 8 karakter, harf ve rakam içermeli, kullanıcı adını içermemeli.</summary>
    public static List<string> CheckPasswordPolicy(string password, string username)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            errors.Add("Parola en az 8 karakter olmalıdır.");
        else if (password.Length > 128)
            errors.Add("Parola en fazla 128 karakter olabilir.");
        if (!string.IsNullOrEmpty(password))
        {
            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
                errors.Add("Parola en az bir harf ve bir rakam içermelidir.");
            if (!string.IsNullOrWhiteSpace(username) && password.Contains(username, StringComparison.OrdinalIgnoreCase))
                errors.Add("Parola kullanıcı adını içermemelidir.");
        }
        return errors;
    }

    private static void ValidatePassword(string password, string username)
    {
        var errors = CheckPasswordPolicy(password, username);
        if (errors.Count > 0) throw new ValidationException(errors);
    }

    private void ValidateUser(AppUser user)
    {
        var errors = _validator.Validate(user);
        if (errors.Count > 0) throw new ValidationException(errors);
    }

    private static void Normalize(AppUser user)
    {
        user.Username = (user.Username ?? string.Empty).Trim();
        user.FullName = string.IsNullOrWhiteSpace(user.FullName) ? null : user.FullName.Trim();
    }

    private int ActiveAdminCount() => _users.Count(u => u.Role == UserRole.Yonetici && u.IsActive);

    private static T Execute<T>(Func<T> action)
    {
        try { return action(); }
        catch (BusinessException) { throw; }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            throw new BusinessException("Veritabanına bağlanılamadı: " + ex.Message, ex);
        }
    }

    private static void Execute(Action action) => Execute(() => { action(); return true; });
}
