using System.Linq.Expressions;
using AgYonetim.Entities;

namespace AgYonetim.DataAccess;

/// <summary>Generic CRUD sözleşmesi. T yalnızca BaseEntity'den türeyen sınıflar olabilir.</summary>
public interface IRepository<T> where T : BaseEntity
{
    List<T> GetAll();
    T? GetById(int id);
    List<T> Find(Expression<Func<T, bool>> predicate);
    bool Any(Expression<Func<T, bool>> predicate);
    int Count(Expression<Func<T, bool>>? predicate = null);
    void Add(T entity);
    void Update(T entity);
    void Delete(T entity);
}
