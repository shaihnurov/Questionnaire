namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Доступность генерации
/// </summary>
public sealed record GenerationStatusDto(bool IsConfigured, string? Reason);
