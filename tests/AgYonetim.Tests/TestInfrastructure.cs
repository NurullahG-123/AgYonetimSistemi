using AgYonetim.Business;
using AgYonetim.Business.AI;
using AgYonetim.DataAccess;
using AgYonetim.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.Tests;

/// <summary>
/// Testler için ayrı bir LocalDB veritabanı oluşturur (gerçek veritabanına dokunulmaz) ve
/// test bitince siler. Tüm veritabanı testleri aynı koleksiyonda sırayla çalışır.
/// </summary>
public sealed class DatabaseFixture : IDisposable
{
    public const string AdminUser = "admin.test";
    public const string AdminPassword = "Yonetici123";
    public const string OperatorUser = "operator.test";
    public const string OperatorPassword = "Operator123";
    public const string ViewerUser = "izleyici.test";
    public const string ViewerPassword = "Izleyici123";

    public string ConnectionString { get; }
    public AppServices Services { get; }
    public FakeAssistant Ai { get; } = new();

    public DatabaseFixture()
    {
        ConnectionString = $@"Server=(localdb)\MSSQLLocalDB;Database=AgYonetimDb_Test_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
        Services = Create(ConnectionString, Ai);
        Services.InitializeDatabase(seedDemoData: true);

        Services.Auth.CreateInitialAdmin(AdminUser, "Test Yönetici", AdminPassword);
        Services.Auth.SaveUser(new AppUser { Username = OperatorUser, FullName = "Test Operatör", Role = UserRole.Operator }, OperatorPassword);
        Services.Auth.SaveUser(new AppUser { Username = ViewerUser, FullName = "Test İzleyici", Role = UserRole.Izleyici }, ViewerPassword);
    }

    public static AppServices Create(string connectionString, IAiAssistant? ai = null) =>
        new(new AppSettings { ConnectionString = connectionString, PingTimeoutMs = 400 }, ai ?? new FakeAssistant());

    public void LoginAs(UserRole role)
    {
        Services.Auth.Logout();
        var (user, password) = role switch
        {
            UserRole.Yonetici => (AdminUser, AdminPassword),
            UserRole.Operator => (OperatorUser, OperatorPassword),
            _ => (ViewerUser, ViewerPassword)
        };
        Services.Auth.Login(user, password);
    }

    public AgYonetimContext NewContext() => new DbContextFactory(ConnectionString).Create();

    public void Dispose()
    {
        SqlConnectionPoolClear();
        using var context = NewContext();
        context.Database.EnsureDeleted();
    }

    internal static void SqlConnectionPoolClear() => Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
}

[CollectionDefinition("Veritabanı")]
public class DatabaseCollection : ICollectionFixture<DatabaseFixture>;

/// <summary>Gerçek Gemini'ye gitmeden yapay zeka çağrılarını kaydeden sahte asistan.</summary>
public sealed class FakeAssistant : IAiAssistant
{
    public string ProviderName => "Sahte AI";
    public bool IsConfigured => true;
    public List<string> Prompts { get; } = [];
    public string Answer { get; set; } = "**1.** Kabloyu kontrol edin.\n* Switch portunu yeniden başlatın.";

    public Task<string> GenerateAsync(string systemPrompt, IReadOnlyList<ChatMessage> messages, CancellationToken ct = default)
    {
        Prompts.Add(messages[^1].Text);
        return Task.FromResult(Answer);
    }
}

/// <summary>Testlerde benzersiz IP / ad üretmek için.</summary>
public static class Unique
{
    private static int _counter = Random.Shared.Next(1, 200);
    public static int Next() => Interlocked.Increment(ref _counter);
    public static string Name(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(40, prefix.Length + 9)];
}
