using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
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
    /// Сохраняет переходы этапов и атомарно фиксирует результат
    /// </summary>
    public async Task RunAsync(GenerationJob job, Action<QuizKind, int, string> reportValidation, CancellationToken token)
    {
        job.Start();
        await unit.SaveChangesAsync(token);
        if (!status.IsConfigured)
            throw new GenerationException(status.Reason!);
        var topic = await topics.GetAsync(job.TopicId, token) ?? throw new GenerationException("Topic not found.");
        var source = topic.Snapshots.OrderByDescending(item => item.RetrievedAt).ThenBy(item => item.Id).FirstOrDefault()
            ?? throw new GenerationException("No topic snapshot available.");
        if (requirements.GetIneligibilityReason(source) is string reason)
            throw new GenerationException(reason);
        var contexts = Enum.GetValues<QuizKind>().Select(kind => QuizContext.Create(source, kind, options.MaxSourceChars, random)).ToArray();
        job.SourcesFetched(source);
        await unit.SaveChangesAsync(token);

        var responses = new Dictionary<QuizKind, ModelResponse>();
        var accepted = new Dictionary<string, AcceptedQuestion>(StringComparer.Ordinal);
        foreach (var context in contexts)
        {
            responses[context.Kind] = await RequestAsync(topic.Title, context, [], [], token);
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
            ReportValidation(context.Kind, 0, draft);
        }

        var rejected = contexts.Where(context => drafts[context.Kind].Errors.Count > 0);
        for (var round = 0; round < options.MaxRegenerationRounds && rejected.Any(); round++)
        {
            foreach (var context in rejected)
            {
                var draft = drafts[context.Kind];
                var correction = await RequestAsync(topic.Title, context, draft.Errors, accepted.Values, token);
                draft.Accept(correction, source, accepted);
                ReportValidation(context.Kind, round + 1, draft);
            }
        }

        var reasons = new List<string>();
        foreach (var context in rejected)
        {
            var name = QuizContext.GetName(context.Kind);
            foreach (var error in drafts[context.Kind].Errors)
                reasons.Add($"{name}, question {error.Key}: {error.Value.Message}");
        }
        if (reasons.Count > 0)
            throw new GenerationException(string.Join(" ", reasons));

        var batch = drafts.Values.Select(draft => draft.CreateQuiz(source, job.Id, random)).ToArray();
        job.Validated();
        await unit.SaveChangesAsync(token);

        foreach (var quiz in batch)
            quizzes.Add(quiz);
        job.Complete(source, batch);
        await unit.SaveChangesAsync(token);

        void ReportValidation(QuizKind kind, int round, QuizDraft draft)
        {
            var rejected = string.Join(", ", draft.Errors.OrderBy(item => item.Key).Select(item => $"{item.Key}={item.Value.Code}"));
            reportValidation(kind, round, rejected);
        }
    }

    /// <summary>
    /// Проверяет завершение до разбора и до увеличения прогресса
    /// </summary>
    private async Task<ModelResponse> RequestAsync(string title, QuizContext context, Dictionary<int, QuestionRejection> errors, IEnumerable<AcceptedQuestion> accepted,
        CancellationToken token)
    {
        var request = QuestionPrompt.Build(title, options.Language, context, errors, accepted);
        var response = await generator.GenerateAsync(request, token);
        if (response.FinishReason == "length")
            throw new GenerationException("The model reached the output token limit. Increase Llm__MaxTokens or use a non-reasoning model.");
        if (response.FinishReason != "stop" || string.IsNullOrWhiteSpace(response.Content))
            throw new GenerationException("The model did not return a complete response.");
        return response;
    }
}
