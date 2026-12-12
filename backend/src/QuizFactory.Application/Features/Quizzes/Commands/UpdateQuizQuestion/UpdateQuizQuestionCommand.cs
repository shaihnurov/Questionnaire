using MediatR;

namespace QuizFactory.Application.Features.Quizzes.Commands.UpdateQuizQuestion;

/// <summary>
/// Заменяет текст и варианты ответа вопроса викторины
/// </summary>
public sealed record UpdateQuizQuestionCommand(Guid Id, Guid QuestionId, long Version, string Text, IReadOnlyList<AnswerOptionDto> Options)
    : IRequest<QuizMutationDto>;
