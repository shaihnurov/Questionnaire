namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Изображение вопроса с описанием и атрибуцией
/// </summary>
public sealed record QuizImageDto(Guid Id, Uri Url, string Description, string Author, string License, Uri FilePage);
