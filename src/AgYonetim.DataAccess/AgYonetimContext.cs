using AgYonetim.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.DataAccess;

public class AgYonetimContext : DbContext
{
    private readonly string _connectionString;

    public AgYonetimContext(string connectionString)
    {
        _connectionString = connectionString;
    }

    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Subnet> Subnets => Set<Subnet>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<NetworkLink> NetworkLinks => Set<NetworkLink>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<PingLog> PingLogs => Set<PingLog>();
    public DbSet<SnmpLog> SnmpLogs => Set<SnmpLog>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlServer(_connectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Location>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Address).HasMaxLength(250);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Subnet>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.NetworkAddress).HasMaxLength(15).IsRequired();
            e.Property(x => x.Gateway).HasMaxLength(15);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => new { x.NetworkAddress, x.PrefixLength }).IsUnique();
        });

        // Kalıtım: tüm cihaz türleri tek tabloda, DeviceKind sütunu ile ayrılır (TPH).
        modelBuilder.Entity<Device>(e =>
        {
            e.ToTable("Devices");
            e.HasDiscriminator<string>("DeviceKind")
                .HasValue<Router>("Router")
                .HasValue<Switch>("Switch")
                .HasValue<Firewall>("Firewall")
                .HasValue<AccessPoint>("AccessPoint")
                .HasValue<Server>("Server");
            e.Property("DeviceKind").HasMaxLength(20);

            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(15).IsRequired();
            e.Property(x => x.MacAddress).HasMaxLength(17);
            e.Property(x => x.Manufacturer).HasMaxLength(60);
            e.Property(x => x.Model).HasMaxLength(60);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.SnmpCommunity).HasMaxLength(64);
            e.HasIndex(x => x.IpAddress).IsUnique();

            e.HasOne(x => x.Location).WithMany(l => l.Devices)
                .HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Subnet).WithMany(s => s.Devices)
                .HasForeignKey(x => x.SubnetId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Router>().Property(x => x.RoutingProtocol).HasMaxLength(30);
        modelBuilder.Entity<AccessPoint>().Property(x => x.Ssid).HasMaxLength(32);
        modelBuilder.Entity<Server>().Property(x => x.OperatingSystem).HasMaxLength(60);
        modelBuilder.Entity<Server>().Property(x => x.Role).HasMaxLength(60);

        modelBuilder.Entity<NetworkLink>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(250);
            // SQL Server birden fazla cascade yolunu desteklemez; bağlantılar servis katmanında silinir.
            e.HasOne(x => x.SourceDevice).WithMany()
                .HasForeignKey(x => x.SourceDeviceId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.TargetDevice).WithMany()
                .HasForeignKey(x => x.TargetDeviceId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Incident>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.HasOne(x => x.Device).WithMany(d => d.Incidents)
                .HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PingLog>(e =>
        {
            e.HasOne(x => x.Device).WithMany(d => d.PingLogs)
                .HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.DeviceId, x.CheckedAt });
        });

        // Not: SNMP ve harita sütunları ile bu tablo DatabaseInitializer.MonitoringSchemaSql ile aynı olmalıdır.
        modelBuilder.Entity<SnmpLog>(e =>
        {
            e.ToTable("SnmpLogs");
            e.HasOne(x => x.Device).WithMany()
                .HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.DeviceId, x.CheckedAt });
        });

        // Not: Bu iki tablonun şeması DatabaseInitializer.SecuritySchemaSql ile aynı olmalıdır
        // (eski sürümden yükseltilen veritabanlarında tablolar o betikle eklenir).
        modelBuilder.Entity<AppUser>(e =>
        {
            e.ToTable("AppUsers");
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(100);
            e.Property(x => x.PasswordHash).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.Property(x => x.Action).HasMaxLength(60).IsRequired();
            e.Property(x => x.Details).HasMaxLength(500);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
