namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Результат записи сброса или завершения попытки с адаптацией
/// </summary>
public enum AdaptationWriteResult
{
    Saved,
    AdaptationConflict,
    AttemptConflict
}
