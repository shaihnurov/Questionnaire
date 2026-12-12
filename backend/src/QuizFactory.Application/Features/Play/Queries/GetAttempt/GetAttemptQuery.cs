using MediatR;

namespace QuizFactory.Application.Features.Play.Queries.GetAttempt;

/// <summary>
/// Читает состояние игровой попытки
/// </summary>
public sealed record GetAttemptQuery(Guid AttemptId, Guid PlayerId) : IRequest<AttemptStateDto>;
