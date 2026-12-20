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

/// <summary>
/// Tüm CRUD servislerinin ortak iş akışı (Template Method):
/// doğrula → iş kurallarını kontrol et → kaydet; veritabanı hatalarını anlaşılır mesajlara çevir.
/// </summary>
public abstract class ServiceBase<T> : ICrudService<T> where T : BaseEntity
{
    protected readonly IRepository<T> Repository;
    private readonly IValidator<T> _validator;

    protected ServiceBase(IRepository<T> repository, IValidator<T> validator)
    {
        Repository = repository;
        _validator = validator;
    }

    /// <summary>Kullanıcıya gösterilen varlık adı, ör. "Cihaz".</summary>
    protected abstract string EntityName { get; }

    public virtual List<T> GetAll() => Execute(() => Repository.GetAll());

    public virtual T? GetById(int id) => Execute(() => Repository.GetById(id));

    public void Save(T entity)
    {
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
    }

    public void Delete(T entity)
    {
        Execute(() =>
        {
            CheckCanDelete(entity);
            Repository.Delete(entity);
        });
    }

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
