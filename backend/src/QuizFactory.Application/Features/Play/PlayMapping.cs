using QuizFactory.Application.Features.Adaptation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Проецирует снимок попытки в поля каждого игрового ответа API
/// </summary>
internal static class PlayMapping
{
    /// <summary>
    /// Возвращает прогресс и ещё не отвеченный вопрос
    /// </summary>
    public static AttemptStateDto State(Attempt attempt)
    {
        var pending = attempt.Served.SingleOrDefault(item => item.AnswerIndex is null);
        var question = pending is null ? null : Question(pending, Snapshot(attempt, pending));
        var (answered, currentStreak, _) = Progress(attempt);

        return new AttemptStateDto(attempt.Id, attempt.QuizId, attempt.Score, currentStreak, answered, Attempt.QuestionLimit, attempt.IsCompleted, question);
    }

    /// <summary>
    /// Возвращает данные уже принятого ответа
    /// </summary>
    public static AnswerFeedbackDto Feedback(ServedQuestion served, QuestionSnapshot snapshot, Uri sourceUrl)
    {
        var (chosen, correct) = Options(served, snapshot);
        var fragment = snapshot.Fragment;

        return new AnswerFeedbackDto(Question(served, snapshot), chosen == correct, chosen, correct, served.Points, snapshot.EvidenceQuote,
            new PlayFragmentDto(fragment.Id, fragment.Number, fragment.Text), sourceUrl, Attribution(snapshot.Image));
    }

    /// <summary>
    /// Возвращает результат и разбор в порядке выдачи вопросов
    /// </summary>
    public static AttemptResultDto Result(Attempt attempt, Uri sourceUrl, AttemptAdaptationDto? adaptation)
    {
        var questions = attempt.Served.Select(served =>
        {
            var snapshot = Snapshot(attempt, served);
            var (chosen, correct) = Options(served, snapshot);
            return new AttemptReviewDto(served.QuestionId, served.Position, snapshot.Text, chosen, correct, chosen == correct, served.Points,
                served.TargetDifficulty, served.ServedDifficulty, snapshot.EvidenceQuote, sourceUrl, Attribution(snapshot.Image));
        }).ToArray();

        return new AttemptResultDto(attempt.Id, attempt.QuizId, attempt.Score, attempt.GetMaximumScore(), Progress(attempt).BestStreak, questions, adaptation);
    }

    /// <summary>
    /// Возвращает только безопасные до ответа поля вопроса
    /// </summary>
    private static PlayQuestionDto Question(ServedQuestion served, QuestionSnapshot snapshot) =>
        new(served.QuestionId, served.Position, snapshot.Text, snapshot.Mechanic.ToString(), served.TargetDifficulty, served.ServedDifficulty,
            snapshot.Options.Select(option => option.Text).ToArray(), served.RevealCount, snapshot.Image?.Url, snapshot.Image is null ? null : "Image to identify");

    /// <summary>
    /// Считывает выбранный и правильный варианты из снимка
    /// </summary>
    private static (PlayOptionDto Chosen, PlayOptionDto Correct) Options(ServedQuestion served, QuestionSnapshot snapshot)
    {
        var chosen = served.AnswerIndex ?? throw new InvalidOperationException("An answered question is required.");
        var correct = Enumerable.Range(0, snapshot.Options.Length).Single(index => snapshot.Options[index].IsCorrect);

        return (new PlayOptionDto(chosen, snapshot.Options[chosen].Text), new PlayOptionDto(correct, snapshot.Options[correct].Text));
    }

    /// <summary>
    /// Считает принятые ответы и обе серии
    /// </summary>
    private static (int Answered, int CurrentStreak, int BestStreak) Progress(Attempt attempt)
    {
        var answered = 0;
        var current = 0;
        var best = 0;
        foreach (var served in attempt.Served)
        {
            if (served.AnswerIndex is not int answerIndex)
                continue;

            answered++;
            current = Snapshot(attempt, served).Options[answerIndex].IsCorrect ? current + 1 : 0;
            best = Math.Max(best, current);
        }

        return (answered, current, best);
    }

    /// <summary>
    /// Читает вопрос из снимка по сохранённой выдаче
    /// </summary>
    private static QuestionSnapshot Snapshot(Attempt attempt, ServedQuestion served) => attempt.Pool.Single(item => item.QuestionId == served.QuestionId);

    /// <summary>
    /// Выбирает поля атрибуции изображения после ответа
    /// </summary>
    private static PlayImageAttributionDto? Attribution(SourceImage? image) => image is null ? null : new(image.Author, image.License, image.FilePage);
}