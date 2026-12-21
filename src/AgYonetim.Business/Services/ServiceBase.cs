using AgYonetim.Business.Security;
using AgYonetim.Business.Validation;
using AgYonetim.DataAccess;
using AgYonetim.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.Business.Services;

public interface ICrudService<T> where T : BaseEntity
{
    List<T> GetAll();
    T? GetById(int id);
    void Save(T entity);
    void Delete(T entity);
}

/// <summary>Servislerin ortak güvenlik bağımlılıkları: oturum (yetki denetimi) ve denetim kaydı.</summary>
public sealed record SecurityContext(UserSession Session, AuditService Audit);

/// <summary>
/// Tüm CRUD servislerinin ortak iş akışı (Template Method):
/// yetkiyi denetle → doğrula → iş kurallarını kontrol et → kaydet → denetim kaydı yaz;
/// veritabanı hatalarını anlaşılır mesajlara çevir.
/// </summary>
public abstract class ServiceBase<T> : ICrudService<T> where T : BaseEntity
{
    protected readonly IRepository<T> Repository;
    protected readonly SecurityContext Security;
    private readonly IValidator<T> _validator;
    private readonly Permission _readPermission;
    private readonly Permission _writePermission;

    protected ServiceBase(IRepository<T> repository, IValidator<T> validator, SecurityContext security,
        Permission readPermission, Permission writePermission)
    {
        Repository = repository;
        _validator = validator;
        Security = security;
        _readPermission = readPermission;
        _writePermission = writePermission;
    }

    /// <summary>Kullanıcıya gösterilen varlık adı, ör. "Cihaz".</summary>
    protected abstract string EntityName { get; }

    /// <summary>Denetim kaydında kaydı tanıtan kısa metin.</summary>
    protected virtual string Describe(T entity) => $"#{entity.Id}";

    public virtual List<T> GetAll()
    {
        Security.Session.Demand(_readPermission);
        return Execute(() => Repository.GetAll());
    }

    public virtual T? GetById(int id)
    {
        Security.Session.Demand(_readPermission);
        return Execute(() => Repository.GetById(id));
    }

    public void Save(T entity)
    {
        Security.Session.Demand(_writePermission);
        SaveCore(entity);
    }

    /// <summary>Yetki denetimi olmadan kaydeder; yalnızca sistemin kendi işlemleri (ör. otomatik olay) içindir.</summary>
    internal void SaveAsSystem(T entity) => SaveCore(entity);

    private void SaveCore(T entity)
    {
        bool isNew = entity.IsNew;
        Normalize(entity);
        var errors = _validator.Validate(entity);
        if (errors.Count > 0)
            throw new ValidationException(errors);

        Execute(() =>
        {
            CheckBusinessRules(entity);
            if (entity.IsNew) Repository.Add(entity);
            else Repository.Update(entity);
        });
        Security.Audit.Log($"{EntityName} {(isNew ? "eklendi" : "güncellendi")}", Describe(entity));
    }

    public void Delete(T entity)
    {
        Security.Session.Demand(_writePermission);
        Execute(() =>
        {
            CheckCanDelete(entity);
            Repository.Delete(entity);
        });
        Security.Audit.Log($"{EntityName} silindi", Describe(entity));
    }

    protected void DemandRead() => Security.Session.Demand(_readPermission);

    /// <summary>Kaydetmeden önce boşlukları kırpma gibi düzeltmeler.</summary>
    protected virtual void Normalize(T entity) { }

    /// <summary>Veritabanı gerektiren kurallar (benzersizlik vb.).</summary>
    protected virtual void CheckBusinessRules(T entity) { }

    protected virtual void CheckCanDelete(T entity) { }

    protected TResult Execute<TResult>(Func<TResult> action)
    {
        try
        {
            return action();
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new BusinessException($"Aynı bilgilere sahip başka bir {EntityName.ToLower()} zaten kayıtlı.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            throw new BusinessException($"Bu {EntityName.ToLower()} başka kayıtlar tarafından kullanıldığı için işlem yapılamıyor.", ex);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new BusinessException($"{EntityName} kaydı bu sırada silinmiş veya değiştirilmiş. Listeyi yenileyin.", ex);
        }
        catch (SqlException ex)
        {
            throw new BusinessException("Veritabanına bağlanılamadı: " + ex.Message, ex);
        }
    }

    protected void Execute(Action action) => Execute(() => { action(); return true; });

    protected static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
