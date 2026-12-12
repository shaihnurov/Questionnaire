using MediatR;

namespace QuizFactory.Application.Features.Play.Queries.GetAttemptResult;

/// <summary>
/// Читает итог игровой попытки
/// </summary>
public sealed record GetAttemptResultQuery(Guid AttemptId, Guid PlayerId) : IRequest<AttemptResultDto>;
