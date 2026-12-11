using Microsoft.EntityFrameworkCore;

namespace QuizFactory.Persistence;

/// <summary>
/// Контекст PostgreSQL приложения
/// </summary>
public sealed class QuizFactoryDbContext(DbContextOptions<QuizFactoryDbContext> options) : DbContext(options);
