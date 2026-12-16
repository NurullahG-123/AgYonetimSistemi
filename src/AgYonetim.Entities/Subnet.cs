namespace AgYonetim.Entities;

/// <summary>Bir IPv4 alt ağı / VLAN tanımı.</summary>
public class Subnet : BaseEntity
{
    private int _prefixLength = 24;

    public string Name { get; set; } = string.Empty;

    /// <summary>Ağ adresi, örn. 192.168.1.0</summary>
    public string NetworkAddress { get; set; } = string.Empty;

    /// <summary>CIDR önek uzunluğu (0-32).</summary>
    public int PrefixLength
    {
        get => _prefixLength;
        set
        {
            if (value is < 0 or > 32)
                throw new ArgumentOutOfRangeException(nameof(PrefixLength), "Önek uzunluğu 0 ile 32 arasında olmalıdır.");
            _prefixLength = value;
        }
    }

    public int? VlanId { get; set; }
    public string? Gateway { get; set; }
    public string? Description { get; set; }

    public ICollection<Device> Devices { get; set; } = new List<Device>();

    /// <summary>192.168.1.0/24 biçiminde gösterim.</summary>
    public string Cidr => $"{NetworkAddress}/{PrefixLength}";

    /// <summary>Kullanılabilir host sayısı (ağ ve yayın adresleri hariç).</summary>
    public long UsableHostCount => PrefixLength switch
    {
        32 => 1,
        31 => 2,
        _ => (1L << (32 - PrefixLength)) - 2
    };

    public override string ToString() => $"{Name} ({Cidr})";
}
