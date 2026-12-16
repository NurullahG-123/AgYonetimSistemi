using System.Linq.Expressions;
using AgYonetim.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgYonetim.DataAccess;

/// <summary>
/// EF Core tabanlı generic repository. Masaüstü uygulamasında eski verinin önbellekte
/// kalmaması için her işlem kısa ömürlü yeni bir DbContext ile yapılır.
/// </summary>
public class Repository<T> : IRepository<T> where T : BaseEntity
{
    protected readonly IDbContextFactory ContextFactory;

    public Repository(IDbContextFactory contextFactory)
    {
        ContextFactory = contextFactory;
    }

    /// <summary>Listelemede yüklenecek ilişkiler. Alt sınıflar ezerek Include ekler.</summary>
    protected virtual IQueryable<T> Query(AgYonetimContext context) => context.Set<T>().AsNoTracking();

    public virtual List<T> GetAll()
    {
        using var context = ContextFactory.Create();
        return Query(context).OrderBy(x => x.Id).ToList();
    }

    public virtual T? GetById(int id)
    {
        using var context = ContextFactory.Create();
        return Query(context).FirstOrDefault(x => x.Id == id);
    }

    public virtual List<T> Find(Expression<Func<T, bool>> predicate)
    {
        using var context = ContextFactory.Create();
        return Query(context).Where(predicate).ToList();
    }

    public bool Any(Expression<Func<T, bool>> predicate)
    {
        using var context = ContextFactory.Create();
        return context.Set<T>().Any(predicate);
    }

    public int Count(Expression<Func<T, bool>>? predicate = null)
    {
        using var context = ContextFactory.Create();
        return predicate == null ? context.Set<T>().Count() : context.Set<T>().Count(predicate);
    }

    // Entry(...).State yalnızca kök nesneyi işaretler; bağlı navigation nesneleri
    // (ör. Device.Location) yeniden eklenmeye/güncellenmeye çalışılmaz.
    public virtual void Add(T entity)
    {
        using var context = ContextFactory.Create();
        context.Entry(entity).State = EntityState.Added;
        context.SaveChanges();
    }

    public virtual void Update(T entity)
    {
        using var context = ContextFactory.Create();
        context.Entry(entity).State = EntityState.Modified;
        context.Entry(entity).Property(x => x.CreatedAt).IsModified = false;
        context.SaveChanges();
    }

    public virtual void Delete(T entity)
    {
        using var context = ContextFactory.Create();
        context.Entry(entity).State = EntityState.Deleted;
        context.SaveChanges();
    }
}
