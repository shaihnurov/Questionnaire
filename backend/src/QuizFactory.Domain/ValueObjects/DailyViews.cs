namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Дневное наблюдение популярности
/// </summary>
public sealed record DailyViews(DateOnly Day, int? Rank, long Views);
