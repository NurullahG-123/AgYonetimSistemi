using System.Security.Cryptography;

namespace AgYonetim.Business.Security;

/// <summary>
/// Parolaları PBKDF2 (HMAC-SHA512, 210.000 iterasyon, 16 bayt rastgele tuz) ile özetler.
/// Özet, algoritma ve iterasyon sayısıyla birlikte saklanır; böylece ileride iterasyon artırılabilir.
/// </summary>
public static class PasswordHasher
{
    private const string Prefix = "PBKDF2-SHA512";
    private const int SaltSize = 16;
    private const int HashSize = 32;
    public const int DefaultIterations = 210_000;

    public static string Hash(string password, int iterations = DefaultIterations)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA512, HashSize);
        return $"{Prefix}${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>Parolayı saklanan özetle karşılaştırır. Karşılaştırma sabit sürelidir (zamanlama saldırısına karşı).</summary>
    public static bool Verify(string password, string storedHash)
    {
        if (password == null || string.IsNullOrEmpty(storedHash)) return false;
        var parts = storedHash.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], out var iterations) || iterations < 1)
            return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA512, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// Bilinmeyen kullanıcı adında da aynı süre harcansın diye kullanılan sahte özet
    /// (kullanıcı adının var olup olmadığı yanıt süresinden anlaşılamaz).
    /// </summary>
    internal static readonly string DummyHash = Hash(Guid.NewGuid().ToString());
}
