using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces;

namespace QuizFactory.Persistence.Context;

/// <summary>
/// Контекст PostgreSQL приложения
/// </summary>
public sealed class QuizFactoryDbContext(DbContextOptions<QuizFactoryDbContext> options) : DbContext(options), IUnitOfWork
{
    /// <summary>
    /// Подключает карты агрегатов PostgreSQL
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuizFactoryDbContext).Assembly);
}
