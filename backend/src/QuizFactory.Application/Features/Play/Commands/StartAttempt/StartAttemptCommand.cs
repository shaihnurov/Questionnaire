using MediatR;

namespace QuizFactory.Application.Features.Play.Commands.StartAttempt;

/// <summary>
/// Запускает новую игровую попытку
/// </summary>
public sealed record StartAttemptCommand(Guid QuizId, Guid PlayerId) : IRequest<AttemptStateDto>;
