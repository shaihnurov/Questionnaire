namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Атрибуция изображения после ответа
/// </summary>
public sealed record PlayImageAttributionDto(string Author, string License, Uri FilePage);
