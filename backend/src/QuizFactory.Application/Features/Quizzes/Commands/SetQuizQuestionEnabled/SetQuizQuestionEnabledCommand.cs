using MediatR;

namespace QuizFactory.Application.Features.Quizzes.Commands.SetQuizQuestionEnabled;

/// <summary>
/// Включает или отключает вопрос для будущих попыток
/// </summary>
public sealed record SetQuizQuestionEnabledCommand(Guid Id, Guid QuestionId, long Version, bool IsEnabled) : IRequest<QuizMutationDto>;
