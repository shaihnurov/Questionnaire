namespace QuizFactory.Domain.Services;

/// <summary>
/// Параметры выбора сложности вопросов
/// </summary>
public static class DifficultyRules
{
    /// <summary>
    /// Начальная сложность нового игрока
    /// </summary>
    public const int Initial = 2;

    /// <summary>
    /// Минимальная сложность
    /// </summary>
    public const int Min = 1;

    /// <summary>
    /// Максимальная сложность
    /// </summary>
    public const int Max = 3;

    /// <summary>
    /// Шаг изменения сложности
    /// </summary>
    public const int Step = 1;

    /// <summary>
    /// Включительный порог повышения в процентах
    /// </summary>
    public const int UpPercent = 75;

    /// <summary>
    /// Включительный порог понижения в процентах
    /// </summary>
    public const int DownPercent = 40;
}
