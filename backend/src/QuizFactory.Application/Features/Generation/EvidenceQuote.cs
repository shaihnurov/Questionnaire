using System.Text;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Сопоставляет типографические варианты цитат и восстанавливает исходное написание
/// </summary>
internal static class EvidenceQuote
{
    /// <summary>
    /// Границы найденной подстроки в исходном фрагменте и расстояние до цитаты
    /// </summary>
    internal readonly record struct Match(SourceFragment Fragment, int Start, int Length, int Distance, int LengthDifference)
    {
        /// <summary>
        /// Считает вложенные границы вариантами одной и той же подстроки
        /// </summary>
        public bool IsSamePassage(Match other) => Fragment.Id == other.Fragment.Id
            && (Start <= other.Start && Start + Length >= other.Start + other.Length
                || other.Start <= Start && other.Start + other.Length >= Start + Length);

        /// <summary>
        /// Возвращает исходный текст совпадения с ограничением длины
        /// </summary>
        public string Read(int maxLength = int.MaxValue)
        {
            var length = Math.Min(Length, maxLength);
            if (length < Length && char.IsHighSurrogate(Fragment.Text[Start + length - 1]))
                length--;
            return Fragment.Text.Substring(Start, length);
        }
    }

    /// <summary>
    /// Нормализует пунктуацию и пробелы, при необходимости запоминая позиции исходных символов
    /// </summary>
    public static string Normalize(string text, List<int>? positions = null)
    {
        var result = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var value = text[index];
            if (char.IsWhiteSpace(value))
            {
                if (result.Length > 0 && result[^1] != ' ')
                {
                    result.Append(' ');
                    positions?.Add(index);
                }
                continue;
            }

            if (value == '…')
            {
                result.Append("...");
                positions?.AddRange([index, index, index]);
                continue;
            }

            result.Append(value switch
            {
                '‘' or '’' => '\'',
                '“' or '”' => '"',
                '–' or '—' or '−' => '-',
                _ => value
            });
            positions?.Add(index);
        }
        return result.ToString().TrimEnd(' ');
    }

    /// <summary>
    /// Возвращает исходный отрывок, соответствующий нормализованной цитате
    /// </summary>
    public static string? FindIn(string source, string quote)
    {
        var positions = new List<int>(source.Length);
        var normalized = Normalize(source, positions);
        var start = normalized.IndexOf(quote, StringComparison.Ordinal);
        while (start >= 0)
        {
            var end = start + quote.Length - 1;
            if (IsBoundary(normalized, positions, start) && IsBoundary(normalized, positions, end + 1))
                return source[positions[start]..(positions[end] + 1)];
            start = normalized.IndexOf(quote, start + 1, StringComparison.Ordinal);
        }
        return null;
    }

    /// <summary>
    /// Находит ближайшую подстроку для каждой возможной правой границы в окне
    /// </summary>
    public static IEnumerable<Match> FindNearMatches(SourceFragment fragment, string quote, int maxDistance)
    {
        var positions = new List<int>(fragment.Text.Length);
        var source = Normalize(fragment.Text, positions);
        if (quote.Length - source.Length > maxDistance)
            yield break;

        // Нулевая стоимость пустого префикса позволяет начинать совпадение внутри фрагмента
        var row = new (int Distance, int Start)[quote.Length + 1];
        for (var length = 0; length < row.Length; length++)
            row[length] = (length, 0);

        for (var end = 1; end <= source.Length; end++)
        {
            var diagonal = row[0];
            row[0] = end < source.Length && source[end] != ' ' && IsBoundary(source, positions, end)
                ? (0, end) : (maxDistance + 1, end);
            for (var length = 1; length < row.Length; length++)
            {
                var previous = row[length];
                var best = (Distance: diagonal.Distance + (source[end - 1] == quote[length - 1] ? 0 : 1), diagonal.Start);
                if (previous.Distance + 1 < best.Distance)
                    best = (previous.Distance + 1, previous.Start);
                if (row[length - 1].Distance + 1 < best.Distance)
                    best = (row[length - 1].Distance + 1, row[length - 1].Start);
                row[length] = best;
                diagonal = previous;
            }

            var (distance, start) = row[^1];
            if (distance <= maxDistance && start < end && source[end - 1] != ' ' && IsBoundary(source, positions, end))
                yield return new Match(fragment, positions[start], positions[end - 1] - positions[start] + 1, distance, Math.Abs(end - start - quote.Length));
        }
    }

    /// <summary>
    /// Проверяет, что граница не разрезает исходный символ
    /// </summary>
    private static bool IsBoundary(string normalized, List<int> positions, int index) =>
        index == 0 || index == normalized.Length || positions[index - 1] != positions[index] && !char.IsLowSurrogate(normalized[index]);
}
