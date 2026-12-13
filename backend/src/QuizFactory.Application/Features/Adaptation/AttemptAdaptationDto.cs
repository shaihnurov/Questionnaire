namespace QuizFactory.Application.Features.Adaptation;

/// <summary>
/// Пояснение к адаптации после попытки
/// </summary>
public sealed record AttemptAdaptationDto(int OldValue, int NewValue, string Reason);
