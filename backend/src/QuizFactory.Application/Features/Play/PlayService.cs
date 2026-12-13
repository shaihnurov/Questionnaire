using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Выполняет игровые сценарии над снимком попытки
/// </summary>
internal sealed class PlayService(IAttemptRepository attempts, IQuizRepository quizzes, ITopicRepository topics, IPlayQuizQueries quizQueries,
    IStartingDifficultyProvider startingDifficulty, IPlayerAdaptationRepository adaptations, TimeProvider clock)
{
    /// <summary>
    /// Читает каталог опубликованных викторин
    /// </summary>
    public Task<IReadOnlyList<PlayQuizDto>> ListAsync(CancellationToken token) => quizQueries.ListReadyAsync(token);

    /// <summary>
    /// Сохраняет новую попытку с первым вопросом
    /// </summary>
    public async Task<AttemptStateDto> StartAsync(Guid quizId, Guid playerId, CancellationToken token)
    {
        var quiz = await quizzes.GetAsync(quizId, token) ?? throw new PlayException(404, "quiz_not_found", "Quiz not found.");
        if (quiz.Status != QuizStatus.ReadyForPublication)
            throw new PlayException(409, "quiz_not_ready", "This quiz is not ready to play.");

        var source = await topics.GetSnapshotAsync(quiz.TopicId, quiz.SourceSnapshotId, token)
            ?? throw new InvalidOperationException("The original quiz snapshot is missing.");

        var attempt = new Attempt(playerId, quiz, source, await startingDifficulty.GetAsync(playerId, token));
        var first = attempt.ServeNext();
        attempts.Add(attempt);

        await SaveAsync(attempt, first.QuestionId, token);
        return PlayMapping.State(attempt);
    }

    /// <summary>
    /// Читает текущее состояние попытки игрока
    /// </summary>
    public async Task<AttemptStateDto> ReadAsync(Guid attemptId, Guid playerId, CancellationToken token) =>
        PlayMapping.State(await LoadAsync(attemptId, playerId, false, token));

    /// <summary>
    /// Сохраняет раскрытие для ожидаемого вопроса и уровня
    /// </summary>
    public async Task<AttemptStateDto> RevealAsync(Guid attemptId, Guid playerId, Guid questionId, int expectedRevealCount, CancellationToken token)
    {
        var attempt = await LoadAsync(attemptId, playerId, true, token);
        var pending = RequireCurrentQuestion(attempt, questionId);
        if (pending.RevealCount != expectedRevealCount)
            throw new PlayException(409, "reveal_conflict", "This reveal is no longer available.");

        try
        {
            attempt.RevealImage(questionId);
        }
        catch (InvalidOperationException error)
        {
            throw new PlayException(409, "reveal_unavailable", error.Message);
        }

        await SaveAsync(attempt, questionId, token);
        return PlayMapping.State(attempt);
    }

    /// <summary>
    /// Атомарно сохраняет ответ и выдачу следующего вопроса
    /// </summary>
    public async Task<AnswerResponseDto> AnswerAsync(Guid attemptId, Guid playerId, Guid questionId, int optionIndex, CancellationToken token)
    {
        for (var write = 0; write < 2; write++)
        {
            var attempt = await LoadAsync(attemptId, playerId, true, token);
            var served = RequireCurrentQuestion(attempt, questionId);

            var snapshot = attempt.Pool.Single(item => item.QuestionId == questionId);
            if (optionIndex < 0 || optionIndex >= snapshot.Options.Length)
                throw new PlayException(400, "invalid_option_index", "Choose an available answer option.");

            attempt.Answer(questionId, optionIndex);
            Uri sourceUrl;
            if (attempt.IsCompleted)
            {
                var completion = await quizQueries.GetCompletionDetailsAsync(attempt.QuizId, token);
                sourceUrl = completion.SourceUrl;
                var result = await SaveCompletionAsync(attempt, completion.QuizKind, completion.TopicTitle, token);
                if (result == AdaptationWriteResult.AttemptConflict)
                    throw await AttemptConflictAsync(attempt, questionId, token);
                if (result == AdaptationWriteResult.AdaptationConflict)
                    continue;
            }
            else
            {
                sourceUrl = await quizQueries.GetOriginalSourceUrlAsync(attempt.QuizId, token);
                attempt.ServeNext();
                await SaveAsync(attempt, questionId, token);
            }

            return new AnswerResponseDto(PlayMapping.Feedback(served, snapshot, sourceUrl), PlayMapping.State(attempt));
        }

        throw PlayException.AdaptationConflict();
    }

    /// <summary>
    /// Читает результат только после последнего ответа
    /// </summary>
    public async Task<AttemptResultDto> ResultAsync(Guid attemptId, Guid playerId, CancellationToken token)
    {
        var attempt = await LoadAsync(attemptId, playerId, false, token);
        if (!attempt.IsCompleted)
            throw new PlayException(409, "result_not_ready", "This attempt is still in progress.");

        var sourceUrl = await quizQueries.GetOriginalSourceUrlAsync(attempt.QuizId, token);
        var adaptation = await adaptations.GetAttemptAdaptationAsync(playerId, attemptId, token);
        return PlayMapping.Result(attempt, sourceUrl, adaptation);
    }

    /// <summary>
    /// Сохраняет последний ответ и адаптацию одной транзакцией
    /// </summary>
    private async Task<AdaptationWriteResult> SaveCompletionAsync(Attempt attempt, QuizKind quizKind, string topicTitle, CancellationToken token)
    {
        var adaptation = await adaptations.GetAsync(attempt.PlayerId, token);
        if (adaptation is null)
        {
            adaptation = new PlayerAdaptation(attempt.PlayerId);
            adaptations.Add(adaptation);
        }

        adaptation.ApplyAttempt(attempt, quizKind, topicTitle, clock.GetUtcNow());
        return await adaptations.TrySaveChangesAsync(token);
    }

    /// <summary>
    /// Загружает только попытку указанного игрока
    /// </summary>
    private async Task<Attempt> LoadAsync(Guid attemptId, Guid playerId, bool trackChanges, CancellationToken token) =>
        await attempts.GetOwnedAsync(attemptId, playerId, trackChanges, token)
        ?? throw new PlayException(404, "attempt_not_found", "Attempt not found.");

    /// <summary>
    /// Проверяет, что команда относится к текущему неотвеченному вопросу
    /// </summary>
    private static ServedQuestion RequireCurrentQuestion(Attempt attempt, Guid questionId) =>
        attempt.Served.SingleOrDefault(item => item.AnswerIndex is null && item.QuestionId == questionId)
        ?? throw new PlayException(409, "question_not_current", "This question is not current.");

    /// <summary>
    /// Сохраняет игровое изменение без адаптации
    /// </summary>
    private async Task SaveAsync(Attempt attempt, Guid questionId, CancellationToken token)
    {
        if (await attempts.TrySaveChangesAsync(token))
            return;

        throw await AttemptConflictAsync(attempt, questionId, token);
    }

    /// <summary>
    /// При конфликте записи определяет, остался ли вопрос текущим
    /// </summary>
    private async Task<PlayException> AttemptConflictAsync(Attempt attempt, Guid questionId, CancellationToken token)
    {
        var persisted = await attempts.GetOwnedAsync(attempt.Id, attempt.PlayerId, false, token);
        if (persisted is not null)
            RequireCurrentQuestion(persisted, questionId);

        return new PlayException(409, "attempt_version_conflict", "This attempt changed. Reload its current state.");
    }
}
