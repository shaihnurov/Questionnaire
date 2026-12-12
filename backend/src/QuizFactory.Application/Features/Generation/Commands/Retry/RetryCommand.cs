using MediatR;

namespace QuizFactory.Application.Features.Generation.Commands.Retry;

/// <summary>
/// Повтор неудачного задания
/// </summary>
public sealed record RetryCommand(Guid Id) : IRequest<QueuedJobDto>;
