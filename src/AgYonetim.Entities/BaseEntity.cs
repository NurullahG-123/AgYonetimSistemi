namespace AgYonetim.Entities;

/// <summary>
/// Tüm varlıkların ortak atası. Kimlik ve oluşturulma zamanını tutar.
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>Kayıt henüz veritabanına eklenmemiş mi?</summary>
    public bool IsNew => Id == 0;
}
