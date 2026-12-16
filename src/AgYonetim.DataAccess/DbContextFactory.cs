namespace AgYonetim.DataAccess;

public interface IDbContextFactory
{
    AgYonetimContext Create();
}

public class DbContextFactory : IDbContextFactory
{
    private readonly string _connectionString;

    public DbContextFactory(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Bağlantı dizesi boş olamaz.", nameof(connectionString));
        _connectionString = connectionString;
    }

    public AgYonetimContext Create() => new(_connectionString);
}
