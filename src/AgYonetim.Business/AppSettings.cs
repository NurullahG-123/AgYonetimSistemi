using Microsoft.Extensions.Configuration;

namespace AgYonetim.Business;

/// <summary>
/// Uygulama ayarları. Gizli bilgiler (bağlantı dizesi) repoya girmeyen
/// appsettings.json dosyasından veya ortam değişkenlerinden okunur.
/// </summary>
public class AppSettings
{
    public const string DefaultConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=AgYonetimDb;Trusted_Connection=True;TrustServerCertificate=True";

    public string ConnectionString { get; init; } = DefaultConnectionString;
    public int PingTimeoutMs { get; init; } = 1500;
    public int AutoMonitorIntervalSeconds { get; init; } = 60;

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
            PingTimeoutMs = config.GetValue("Monitoring:PingTimeoutMs", 1500),
            AutoMonitorIntervalSeconds = config.GetValue("Monitoring:AutoMonitorIntervalSeconds", 60)
        };
    }
}
