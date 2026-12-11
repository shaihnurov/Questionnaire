namespace QuizFactory.Application.Features.Topics;

/// <summary>
/// Источник тем временно недоступен или вернул неполные данные
/// </summary>
public sealed class TopicSourceException(string message, Exception? innerException = null) : Exception(message, innerException);
