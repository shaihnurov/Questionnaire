namespace QuizFactory.Domain.Enums;

/// <summary>
/// Результат записи сброса или завершения попытки с адаптацией
/// </summary>
public enum AdaptationWriteResult
{
    Saved,
    AdaptationConflict,
    AttemptConflict
}
