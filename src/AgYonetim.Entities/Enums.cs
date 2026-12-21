namespace AgYonetim.Entities;

public enum DeviceStatus
{
    Bilinmiyor = 0,
    Cevrimici = 1,
    Cevrimdisi = 2,
    Bakimda = 3
}

public enum LinkType
{
    Ethernet = 0,
    Fiber = 1,
    Kablosuz = 2,
    Vpn = 3
}

public enum IncidentSeverity
{
    Dusuk = 0,
    Orta = 1,
    Yuksek = 2,
    Kritik = 3
}

public enum IncidentStatus
{
    Acik = 0,
    Inceleniyor = 1,
    Cozuldu = 2
}

public enum WifiBand
{
    GHz24 = 0,
    GHz5 = 1,
    GHz6 = 2,
    CiftBant = 3
}

/// <summary>Kullanıcı rolleri; her rolün yetkileri Business katmanındaki RolePermissions'ta tanımlıdır.</summary>
public enum UserRole
{
    Izleyici = 0,
    Operator = 1,
    Yonetici = 2
}
