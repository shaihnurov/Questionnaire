using MediatR;

namespace QuizFactory.Application.Features.Quizzes.Commands.MarkQuizReady;

/// <summary>
/// Отмечает викторину готовой к публикации
/// </summary>
public sealed record MarkQuizReadyCommand(Guid Id, long Version) : IRequest<QuizMutationDto>;
