namespace AgYonetim.Entities;

/// <summary>Cihazların bulunduğu fiziksel konum (bina, kat, sistem odası).</summary>
public class Location : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Description { get; set; }

    public ICollection<Device> Devices { get; set; } = new List<Device>();

    public override string ToString() => Name;
}
