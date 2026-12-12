using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Tests.Domain;

/// <summary>
/// Подготавливает тему с источником и корректный пул вопросов для тестов
/// </summary>
internal static class DomainFixture
{
    /// <summary>
    /// Фиксированное время записи для воспроизводимых проверок
    /// </summary>
    public static DateTimeOffset Now { get; } = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Создаёт тему с наблюдением, фрагментом и при необходимости изображением
    /// </summary>
    public static (Topic Topic, SourceSnapshot Source) CreateTopic(bool withImage = true)
    {
        var topic = new Topic("Тестовая тема", 3);
        topic.RecordViews(new DateOnly(2026, 12, 11), 3, 500);
        var fragment = new SourceFragment(Guid.NewGuid(), 1, "Тестовый фрагмент с проверяемой цитатой.");
        var image = new SourceImage(Guid.NewGuid(), new Uri("https://example.test/image.jpg"), "Автор", "CC BY 4.0", new Uri("https://example.test/file"), "Описание");
        var source = topic.AddSnapshot(new Uri("https://example.test/article"), Now, [fragment], withImage ? Enumerable.Range(0, 6).Select(i => image with { Id = Guid.NewGuid(), Url = new Uri($"https://example.test/{i}.jpg") }) : []);
        return (topic, source);
    }

    /// <summary>
    /// Создаёт пул с двумя вопросами каждой сложности
    /// </summary>
    public static QuestionContent[] Pool(SourceSnapshot source, QuizKind kind = QuizKind.QuickFacts) =>
        [.. Enumerable.Range(0, 6).Select(index =>
        {
            var mechanic = kind switch
            {
                QuizKind.TrueOrFalse => Mechanic.TrueFalse,
                QuizKind.PictureGuess => Mechanic.ImageReveal,
                QuizKind.MixedChallenge => (Mechanic)(index % 3),
                _ => Mechanic.MultipleChoice
            };
            return new QuestionContent($"Вопрос {index + 1}", mechanic, index / 2 + 1, source.Fragments[0].Id, mechanic == Mechanic.ImageReveal ? "Описание" : "проверяемой цитатой",
                mechanic == Mechanic.TrueFalse
                    ? [new("True", index % 2 == 0), new("False", index % 2 != 0)]
                    : [new("A", true), new("B", false), new("C", false), new("D", false)],
                mechanic == Mechanic.ImageReveal ? source.Images[index].Id : null);
        })];

    /// <summary>
    /// Создаёт черновик заданного типа
    /// </summary>
    public static Quiz CreateQuiz(SourceSnapshot source, QuizKind kind = QuizKind.QuickFacts, Guid? jobId = null) => new(source, kind, Pool(source, kind), jobId);
}
