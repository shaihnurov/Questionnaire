namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Текст ответа и режим генерации
/// </summary>
public sealed record ModelResponse(string Content, string? FinishReason, bool UsedSchema);
