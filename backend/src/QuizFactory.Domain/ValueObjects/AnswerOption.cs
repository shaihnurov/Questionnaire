using System.Text.RegularExpressions;

namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Вариант ответа с отметкой правильности
/// </summary>
public sealed record AnswerOption(string Text, bool IsCorrect)
{
    /// <summary>
    /// Проверяет различие вариантов по словам с учётом числа повторов каждого слова
    /// </summary>
    public static bool HaveDistinctWordSets(IReadOnlyCollection<AnswerOption> options)
    {
        var wordSets = options.Select(option => string.Join(' ', Regex.Matches(option.Text.ToLowerInvariant(), @"[\p{L}\p{M}\p{N}]+")
            .Select(word => word.Value).Order(StringComparer.Ordinal)));
        return wordSets.Distinct(StringComparer.Ordinal).Count() == options.Count;
    }
}
