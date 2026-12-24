using AgYonetim.Entities;

namespace AgYonetim.Business.Validation;

public interface IValidator<in T>
{
    /// <summary>Hata mesajlarını döner; liste boşsa nesne geçerlidir.</summary>
    List<string> Validate(T entity);
}

/// <summary>Ortak yardımcı kuralları barındıran soyut doğrulayıcı.</summary>
public abstract class ValidatorBase<T> : IValidator<T>
{
    public List<string> Validate(T entity)
    {
        var errors = new List<string>();
        Validate(entity, errors);
        return errors;
    }

    protected abstract void Validate(T entity, List<string> errors);

    protected static void Required(string? value, string fieldName, List<string> errors, int maxLength = 100)
    {
        if (string.IsNullOrWhiteSpace(value))
            errors.Add($"{fieldName} boş bırakılamaz.");
        else if (value.Length > maxLength)
            errors.Add($"{fieldName} en fazla {maxLength} karakter olabilir.");
    }

    protected static void MaxLength(string? value, string fieldName, int maxLength, List<string> errors)
    {
        if (value != null && value.Length > maxLength)
            errors.Add($"{fieldName} en fazla {maxLength} karakter olabilir.");
    }
}

public class LocationValidator : ValidatorBase<Location>
{
    protected override void Validate(Location e, List<string> errors)
    {
        Required(e.Name, "Konum adı", errors);
        MaxLength(e.Address, "Adres", 250, errors);
        MaxLength(e.Description, "Açıklama", 500, errors);
    }
}

public class SubnetValidator : ValidatorBase<Subnet>
{
    protected override void Validate(Subnet e, List<string> errors)
    {
        Required(e.Name, "Alt ağ adı", errors);

        if (!IpHelper.IsValidIPv4(e.NetworkAddress))
            errors.Add("Ağ adresi geçerli bir IPv4 adresi olmalıdır (ör. 192.168.1.0).");
        else if (!IpHelper.IsNetworkAddress(e.NetworkAddress, e.PrefixLength))
            errors.Add($"{e.NetworkAddress} adresi /{e.PrefixLength} için bir ağ adresi değil (host bitleri sıfır olmalı).");

        if (e.VlanId is < 1 or > 4094)
            errors.Add("VLAN numarası 1 ile 4094 arasında olmalıdır.");

        if (!string.IsNullOrWhiteSpace(e.Gateway))
        {
            if (!IpHelper.IsValidIPv4(e.Gateway))
                errors.Add("Ağ geçidi geçerli bir IPv4 adresi olmalıdır.");
            else if (IpHelper.IsValidIPv4(e.NetworkAddress) && !IpHelper.IsInSubnet(e.Gateway, e.NetworkAddress, e.PrefixLength))
                errors.Add("Ağ geçidi bu alt ağın içinde olmalıdır.");
        }
    }
}

public class DeviceValidator : ValidatorBase<Device>
{
    protected override void Validate(Device e, List<string> errors)
    {
        Required(e.Name, "Cihaz adı", errors);

        if (!IpHelper.IsValidIPv4(e.IpAddress))
            errors.Add("IP adresi geçerli bir IPv4 adresi olmalıdır (ör. 192.168.1.10).");

        if (!string.IsNullOrWhiteSpace(e.MacAddress) && !IpHelper.IsValidMac(e.MacAddress))
            errors.Add("MAC adresi AA:BB:CC:DD:EE:FF biçiminde olmalıdır.");

        if (e.LocationId <= 0)
            errors.Add("Bir konum seçilmelidir.");

        MaxLength(e.Manufacturer, "Üretici", 60, errors);
        MaxLength(e.Model, "Model", 60, errors);

        if (e.SnmpEnabled)
        {
            Required(e.SnmpCommunity, "SNMP topluluk adı", errors, 64);
            if (e.SnmpPort is < 1 or > 65535)
                errors.Add("SNMP portu 1 ile 65535 arasında olmalıdır.");
        }

        // Türe özgü kurallar (çok biçimlilik: gerçek tipe göre dallanma)
        switch (e)
        {
            case Switch sw when sw.PortCount is < 1 or > 512:
                errors.Add("Switch port sayısı 1 ile 512 arasında olmalıdır.");
                break;
            case Router r when r.WanPortCount is < 0 or > 16:
                errors.Add("WAN port sayısı 0 ile 16 arasında olmalıdır.");
                break;
            case Firewall f when f.PolicyCount < 0:
                errors.Add("Kural sayısı negatif olamaz.");
                break;
            case AccessPoint ap:
                if (ap.MaxClients is < 1 or > 1000) errors.Add("Maksimum istemci 1 ile 1000 arasında olmalıdır.");
                MaxLength(ap.Ssid, "SSID", 32, errors);
                break;
        }
    }
}

public class NetworkLinkValidator : ValidatorBase<NetworkLink>
{
    protected override void Validate(NetworkLink e, List<string> errors)
    {
        if (e.SourceDeviceId <= 0 || e.TargetDeviceId <= 0)
            errors.Add("Kaynak ve hedef cihaz seçilmelidir.");
        else if (e.SourceDeviceId == e.TargetDeviceId)
            errors.Add("Bir cihaz kendisine bağlanamaz.");

        if (e.BandwidthMbps is < 1 or > 400_000)
            errors.Add("Bant genişliği 1 ile 400000 Mbps arasında olmalıdır.");
    }
}

public class IncidentValidator : ValidatorBase<Incident>
{
    protected override void Validate(Incident e, List<string> errors)
    {
        Required(e.Title, "Başlık", errors, 150);
        MaxLength(e.Description, "Açıklama", 2000, errors);
        if (e.DeviceId <= 0)
            errors.Add("Olayın ilgili olduğu cihaz seçilmelidir.");
        if (e.OpenedAt > DateTime.Now.AddMinutes(5))
            errors.Add("Açılış zamanı gelecekte olamaz.");
    }
}

public class UserValidator : ValidatorBase<AppUser>
{
    protected override void Validate(AppUser e, List<string> errors)
    {
        Required(e.Username, "Kullanıcı adı", errors, 50);
        if (!string.IsNullOrWhiteSpace(e.Username) &&
            !e.Username.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
            errors.Add("Kullanıcı adı yalnızca İngilizce harf, rakam, nokta, alt çizgi ve tire içerebilir.");
        if (!string.IsNullOrWhiteSpace(e.Username) && e.Username.Trim().Length < 3)
            errors.Add("Kullanıcı adı en az 3 karakter olmalıdır.");
        MaxLength(e.FullName, "Ad soyad", 100, errors);
        if (!Enum.IsDefined(e.Role))
            errors.Add("Geçerli bir rol seçilmelidir.");
    }
}
