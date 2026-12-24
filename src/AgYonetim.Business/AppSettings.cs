using Microsoft.Extensions.Configuration;

namespace AgYonetim.Business;

/// <summary>
/// Uygulama ayarları. Gizli bilgiler (API anahtarı, bağlantı dizesi) repoya girmeyen
/// appsettings.json dosyasından veya ortam değişkenlerinden okunur.
/// </summary>
public class AppSettings
{
    public const string DefaultConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=AgYonetimDb;Trusted_Connection=True;TrustServerCertificate=True";

    public string ConnectionString { get; init; } = DefaultConnectionString;
    public string? GeminiApiKey { get; init; }
    public string GeminiModel { get; init; } = "gemini-flash-lite-latest";
    public int PingTimeoutMs { get; init; } = 1500;
    public int SnmpTimeoutMs { get; init; } = 2000;
    public int AutoMonitorIntervalSeconds { get; init; } = 60;

    /// <summary>IP adresleri yapay zeka servisine gönderilsin mi? Varsayılan: hayır (gizlenir).</summary>
    public bool ShareIpAddressesWithAi { get; init; }

    /// <summary>Bu kadar dakika işlem yapılmazsa oturum otomatik kapanır (0 = kapalı).</summary>
    public int IdleTimeoutMinutes { get; init; } = 15;

    public static AppSettings Load(string baseDirectory)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(baseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        string? Get(string key) => string.IsNullOrWhiteSpace(config[key]) ? null : config[key];

        return new AppSettings
        {
            ConnectionString = Get("ConnectionStrings:AgYonetim") ?? DefaultConnectionString,
            // Ortam değişkeni GEMINI_API_KEY de kabul edilir.
            GeminiApiKey = Get("Gemini:ApiKey") ?? Get("GEMINI_API_KEY"),
            GeminiModel = Get("Gemini:Model") ?? "gemini-flash-lite-latest",
            PingTimeoutMs = config.GetValue("Monitoring:PingTimeoutMs", 1500),
            SnmpTimeoutMs = config.GetValue("Monitoring:SnmpTimeoutMs", 2000),
            AutoMonitorIntervalSeconds = config.GetValue("Monitoring:AutoMonitorIntervalSeconds", 60),
            ShareIpAddressesWithAi = config.GetValue("Gemini:ShareIpAddresses", false),
            IdleTimeoutMinutes = Math.Clamp(config.GetValue("Security:IdleTimeoutMinutes", 15), 0, 240)
        };
    }
}
