namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Причина отказа для квиза или отдельного вопроса
/// </summary>
public sealed record QuizFailureReason(string Code, string Message, int? Slot = null);
