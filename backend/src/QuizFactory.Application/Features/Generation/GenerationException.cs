namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Безопасное сообщение об ошибке генерации
/// </summary>
public sealed class GenerationException(string message) : Exception(message);
