using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;
using System.Text.RegularExpressions;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Окно статьи и назначения вопросов одной викторины
/// </summary>
public sealed partial record QuizContext(QuizKind Kind, SourceFragment[] Fragments, ImageContext[] Images, QuestionSlot[] Slots)
{
    /// <summary>
    /// Выделяет слова независимо от языка
    /// </summary>
    [GeneratedRegex(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordsRegex();

    /// <summary>
    /// Определяет границы слов в названии викторины
    /// </summary>
    [GeneratedRegex("(?<!^)[A-Z]")]
    private static partial Regex QuizNameRegex();

    /// <summary>
    /// Название викторины для сообщений об ошибках
    /// </summary>
    public static string GetName(QuizKind kind) => QuizNameRegex().Replace(kind.ToString(), " $0");

    /// <summary>
    /// Выбирает материалы в пределах бюджета запроса
    /// </summary>
    public static QuizContext Create(SourceSnapshot source, QuizKind kind, int budget, Random random)
    {
        var count = kind switch { QuizKind.PictureGuess => 6, QuizKind.MixedChallenge => 2, _ => 0 };
        var chosen = source.GetUsableImages().OrderByDescending(image => image.Description.Length).Take(count).ToArray();

        var remaining = budget - chosen.Sum(image => (long)image.Description.Length);
        var length = source.Fragments.Sum(item => item.Text.Length);

        var reserve = kind == QuizKind.MixedChallenge 
            ? Math.Min(remaining - chosen.Length, Math.Max(Math.Min(4, source.Fragments.Length), Math.Min(remaining / 2, length / 4))) : 0;

        if (remaining < chosen.Length + (kind == QuizKind.PictureGuess ? 0 : 1) || length < 4)
            throw new GenerationException("Insufficient source material or context budget. Check Generation__MaxSourceChars.");

        var maxExcerpt = Math.Min(400, (length - 1) / Math.Max(4, chosen.Length));
        var excerptLength = (int)Math.Min(maxExcerpt, (remaining - reserve) / Math.Max(1, chosen.Length));

        if (chosen.Length > 0 && excerptLength == 0)
            throw new GenerationException("Not enough source text for image excerpts.");

        var images = chosen.Select((item, index) => MatchImage(source, item, index + 1, excerptLength)).ToArray();
        var available = (int)remaining - images.Sum(image => image.FragmentExcerpt.Length);

        SourceFragment[] fragments = kind == QuizKind.PictureGuess ? [] : Window(source, kind, length, available);

        var slots = AssignSlots(kind, images.Length, fragments, random);
        return new QuizContext(kind, fragments, images, slots);
    }

    /// <summary>
    /// Расширяет окно вперёд от начала области в пределах бюджета
    /// </summary>
    private static SourceFragment[] Window(SourceSnapshot source, QuizKind kind, int length, int budget)
    {
        var index = kind switch 
        { 
            QuizKind.QuickFacts => 0, 
            QuizKind.TrueOrFalse => 1, 
            QuizKind.MixedChallenge => 2, 
            _ => 3 
        };

        var boundaries = new List<int>();
        var offset = 0;

        foreach (var fragment in source.Fragments)
        {
            offset += fragment.Text.Length;
            boundaries.Add(offset);
        }

        int Boundary(int quarter)
        {
            var target = (int)((long)length * quarter / 4);
            var nearest = boundaries.MinBy(value => Math.Abs(value - target));

            if (Math.Abs(nearest - target) <= length / 12)
                return nearest;

            var position = boundaries.FindIndex(end => end >= target);
            var text = source.Fragments[position].Text;
            var local = text.Length - (boundaries[position] - target);
            var space = text.IndexOf(' ', local);

            return space >= 0 && space - local < length / 12 ? target + space - local : target;
        }

        var minimum = Math.Min(4, Math.Min(source.Fragments.Length, budget));
        var lastStart = source.Fragments.Length - minimum;
        var start = index == 0 || lastStart == 0 ? 0 : Math.Min(Boundary(index), boundaries[lastStart - 1]);
        var first = boundaries.FindIndex(end => end > start);
        var local = first == 0 ? start : start - boundaries[first - 1];

        var candidates = source.Fragments.Skip(first).Select((fragment, position) =>
        {
            var text = fragment.Text[(position == 0 ? local : 0)..];
            if (position == 0 && local > 0 && !char.IsWhiteSpace(fragment.Text[local - 1]) && !char.IsWhiteSpace(text[0]))
            {
                var space = text.IndexOf(' ');
                if (space >= 0 && space < text.Length - 1)
                    text = text[space..];
            }

            return fragment with { Text = text.Trim() };
        }).Where(fragment => fragment.Text.Length > 0).ToArray();

        var result = new List<SourceFragment>();
        var shareBudget = candidates.Take(minimum).Sum(fragment => fragment.Text.Length) > budget;

        foreach (var fragment in candidates)
        {
            if (budget == 0)
                break;

            var limit = shareBudget && result.Count < minimum ? budget / (minimum - result.Count) : budget;
            var text = fragment.Text;

            if (text.Length > limit)
            {
                text = text[..limit];
                var lastSpace = text.LastIndexOf(' ');

                if (lastSpace > 0 && !char.IsWhiteSpace(fragment.Text[limit]))
                    text = text[..lastSpace];

                text = text.TrimEnd();
            }

            result.Add(fragment with { Text = text });

            if (limit == budget && text.Length < fragment.Text.Length)
                break;

            budget -= text.Length;
        }

        if (result.Count == 0)
            throw new GenerationException("No text fits the source window. Check Generation__MaxSourceChars.");

        return [.. result];
    }

    /// <summary>
    /// Находит максимальное пересечение уникальных слов, сохраняя порядок при равенстве
    /// </summary>
    private static ImageContext MatchImage(SourceSnapshot source, SourceImage image, int number, int limit)
    {
        var words = WordsRegex().Matches(image.Description).Select(match => match.Value.ToLowerInvariant()).ToHashSet();

        var fragment = source.Fragments.MaxBy(item => WordsRegex().Matches(item.Text).Select(match => match.Value.ToLowerInvariant()).Intersect(words).Count())!;
        var first = WordsRegex().Matches(fragment.Text).FirstOrDefault(match => words.Contains(match.Value.ToLowerInvariant()))?.Index ?? 0;

        var size = Math.Min(limit, fragment.Text.Length);
        var start = Math.Clamp(first - size / 2, 0, fragment.Text.Length - size);

        return new ImageContext(number, image, fragment.Id, fragment.Text.Substring(start, size));
    }

    /// <summary>
    /// Задаёт баланс механик, истинности и сложности и распределяет текстовые фрагменты
    /// </summary>
    private static QuestionSlot[] AssignSlots(QuizKind kind, int images, SourceFragment[] fragments, Random random)
    {
        var count = kind == QuizKind.PictureGuess ? images : 6;
        bool[] truths = kind == QuizKind.TrueOrFalse ? [true, true, true, false, false, false] : [true, false];

        random.Shuffle(truths);

        var statement = 0;
        var image = 0;
        var textSlot = 0;
        var textCount = kind == QuizKind.MixedChallenge ? 4 : count;

        Mechanic[] mixed = [Mechanic.MultipleChoice, Mechanic.TrueFalse, Mechanic.ImageReveal];

        return [.. Enumerable.Range(0, count).Select(i =>
        {
            var mechanic = kind switch
            {
                QuizKind.PictureGuess => Mechanic.ImageReveal,
                QuizKind.TrueOrFalse => Mechanic.TrueFalse,
                QuizKind.MixedChallenge => mixed[i % 3],
                _ => Mechanic.MultipleChoice
            };

            var difficulty = count == 6 ? i / 2 + 1 : i % 3 + 1;
            int? fragmentNumber = null;

            if (mechanic != Mechanic.ImageReveal)
            {
                var index = fragments.Length >= textCount ? (int)((long)textSlot * fragments.Length / textCount) : textSlot % fragments.Length;
                fragmentNumber = fragments[index].Number;
                textSlot++;
            }

            return new QuestionSlot(i + 1, mechanic.ToString(), difficulty, mechanic == Mechanic.ImageReveal ? ++image : null,
                mechanic == Mechanic.TrueFalse ? truths[statement++] : null, fragmentNumber);
        })];
    }
}