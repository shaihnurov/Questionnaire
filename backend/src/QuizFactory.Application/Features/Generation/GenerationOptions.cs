namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Язык, бюджет исходных материалов и лимит раундов исправления
/// </summary>
public sealed record GenerationOptions(string Language = "English", int MaxSourceChars = 8000, int MaxRegenerationRounds = 2);
