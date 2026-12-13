using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Последовательное выполнение одного задания
/// </summary>
public sealed class GenerationPipeline(ITopicRepository topics, IQuizRepository quizzes, IUnitOfWork unit, IQuestionGenerator generator,
    GenerationRequirements requirements, GenerationOptions options, GenerationStatusDto status, Random random)
{
    /// <summary>
    /// Генерирует недостающие типы и сохраняет квизы независимо друг от друга
    /// </summary>
    public async Task RunAsync(GenerationJob job, Action<QuizKind, int, string, int> reportValidation, CancellationToken token)
    {
        var saved = await quizzes.GetByGenerationJobAsync(job.Id, token);
        job.Start(saved.Count);

        await unit.SaveChangesAsync(token);

        var topic = await topics.GetAsync(job.TopicId, token) ?? throw new GenerationException("Topic not found.");
        var source = GenerationQueue.SelectSource(topic, saved) ?? throw new GenerationException("No topic snapshot available.");
        var missing = Enum.GetValues<QuizKind>().Except(saved.Select(quiz => quiz.Kind)).ToArray();

        if (missing.Length == 0)
        {
            job.Complete(source, saved);
            await unit.SaveChangesAsync(token);
            return;
        }

        if (!status.IsConfigured)
            throw new GenerationException(status.Reason!);

        if (requirements.GetIneligibilityReason(source) is string reason)
            throw new GenerationException(reason);

        var contexts = missing.Select(kind => QuizContext.Create(source, kind, options.MaxSourceChars, random)).ToArray();
        job.SourcesFetched(source);

        await unit.SaveChangesAsync(token);

        var responses = new Dictionary<QuizKind, ModelResponse>();
        var accepted = saved.SelectMany(quiz => quiz.Questions.Select(question =>
            new AcceptedQuestion(quiz.Kind, question.Position + 1, question.Content.Mechanic, question.Content.Text))).ToList();

        foreach (var context in contexts)
        {
            responses[context.Kind] = await RequestAsync(QuestionPrompt.Build(topic.Title, options.Language, context, [], []), token);
            job.RecordQuiz();
            await unit.SaveChangesAsync(token);
        }

        job.Generated();
        await unit.SaveChangesAsync(token);

        var drafts = contexts.ToDictionary(context => context.Kind, context => new QuizDraft(context));
        foreach (var context in contexts)
        {
            var draft = drafts[context.Kind];
            draft.Accept(responses[context.Kind], source, accepted);
            ReportValidation(context.Kind, 0, draft, draft.RepairedQuoteCount);
        }

        var rejected = drafts.Where(pair => pair.Value.Errors.Count > 0);
        for (var round = 1; round <= options.MaxRegenerationRounds && rejected.Any(); round++)
        {
            foreach (var (kind, draft) in rejected)
            {
                var repairs = 0;
                foreach (var (slot, error) in draft.Errors.OrderBy(item => item.Key).ToArray())
                {
                    var context = draft.CorrectionContext(slot);
                    var request = QuestionPrompt.Build(topic.Title, options.Language, context, new Dictionary<int, QuestionRejection> { [slot] = error }, accepted, round);
                    try
                    {
                        var correction = await RequestAsync(request, token);
                        draft.Accept(correction, source, accepted, context);
                        repairs += draft.RepairedQuoteCount;
                    }
                    catch (GenerationException failure)
                    {
                        draft.Errors[slot] = new(failure.ReasonCode ?? "regeneration_failed", failure.Message);
                    }
                }
                ReportValidation(kind, round, draft, repairs);
            }
        }

        var failures = rejected.Select(pair => new FailedQuiz(pair.Key,
            [.. pair.Value.Errors.OrderBy(item => item.Key).Select(item => new QuizFailureReason(item.Value.Code, item.Value.Message, item.Key))])).ToList();
        job.Validated();

        await unit.SaveChangesAsync(token);

        foreach (var draft in drafts.Values.Where(draft => draft.Errors.Count == 0))
        {
            var quiz = draft.CreateQuiz(source, job.Id, random);
            if (!await quizzes.TrySaveGeneratedAsync(quiz, token))
                failures.Add(new(quiz.Kind, [new("save_failed", "The quiz could not be saved. Please retry.")]));
        }

        var persisted = await quizzes.GetByGenerationJobAsync(job.Id, token);
        var persistedKinds = persisted.Select(quiz => quiz.Kind).ToHashSet();

        if (persistedKinds.Count == Enum.GetValues<QuizKind>().Length)
            job.Complete(source, persisted);
        else
        {
            var outstanding = failures.Where(failure => !persistedKinds.Contains(failure.Kind)).OrderBy(failure => failure.Kind).ToArray();
            job.FailQuizzes([.. outstanding], outstanding.Any(failure => failure.Reasons.Any(reason => reason.Code == "save_failed")));
        }

        await unit.SaveChangesAsync(token);

        void ReportValidation(QuizKind kind, int round, QuizDraft draft, int repairs)
        {
            var rejected = string.Join(", ", draft.Errors.OrderBy(item => item.Key).Select(item => $"{item.Key}={item.Value.Code}"));
            reportValidation(kind, round, rejected, repairs);
        }
    }

    /// <summary>
    /// Проверяет завершение до разбора и до увеличения прогресса
    /// </summary>
    private async Task<ModelResponse> RequestAsync(QuestionRequest request, CancellationToken token)
    {
        var response = await generator.GenerateAsync(request, token);

        if (response.FinishReason == "length")
            throw new GenerationException("The model reached the output token limit. Increase Llm__MaxTokens or use a non-reasoning model.");
        if (response.FinishReason != "stop" || string.IsNullOrWhiteSpace(response.Content))
            throw new GenerationException("The model did not return a complete response.");

        return response;
    }
}