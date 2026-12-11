namespace QuizFactory.Application.Common.Interfaces;

/// <summary>
/// Атомарно фиксирует изменения всех репозиториев текущей области
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Сохраняет добавленные и изменённые агрегаты
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
