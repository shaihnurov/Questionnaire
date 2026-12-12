namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Язык и бюджет исходных материалов
/// </summary>
public sealed record GenerationOptions(string Language = "English", int MaxSourceChars = 8000);
