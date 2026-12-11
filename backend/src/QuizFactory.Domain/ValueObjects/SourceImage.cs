namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Изображение источника с атрибуцией
/// </summary>
public sealed record SourceImage(Guid Id, Uri Url, string Author, string License, Uri FilePage, string Description);
