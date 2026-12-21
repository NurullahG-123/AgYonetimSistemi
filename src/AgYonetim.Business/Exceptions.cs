namespace AgYonetim.Business;

/// <summary>İş kuralı ihlallerinde fırlatılır; mesajı kullanıcıya gösterilebilir.</summary>
public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
    public BusinessException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Girdi doğrulaması başarısız olduğunda tüm hataları birlikte taşır.</summary>
public class ValidationException : BusinessException
{
    public IReadOnlyList<string> Errors { get; }

    public ValidationException(IEnumerable<string> errors)
        : this(errors.ToList()) { }

    private ValidationException(List<string> errors)
        : base("Lütfen aşağıdaki hataları düzeltin:\n\n• " + string.Join("\n• ", errors))
    {
        Errors = errors;
    }
}

/// <summary>Kullanıcının oturumu yoksa veya işlem için yetkisi yoksa fırlatılır.</summary>
public class AuthorizationException : BusinessException
{
    public AuthorizationException(string message) : base(message) { }
}
