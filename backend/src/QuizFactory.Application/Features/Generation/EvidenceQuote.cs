using System.Text;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Сопоставляет типографические варианты цитат и восстанавливает исходное написание
/// </summary>
internal static class EvidenceQuote
{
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
            if ((start == 0 || positions[start - 1] != positions[start])
                && (end == normalized.Length - 1 || positions[end] != positions[end + 1]))
                return source[positions[start]..(positions[end] + 1)];
            start = normalized.IndexOf(quote, start + 1, StringComparison.Ordinal);
        }
        return null;
    }
}
