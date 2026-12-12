using MediatR;

namespace QuizFactory.Application.Features.Generation.Queries.GetJob;

/// <summary>
/// Получение задания
/// </summary>
public sealed record GetJobQuery(Guid Id) : IRequest<GenerationJobDto>;
