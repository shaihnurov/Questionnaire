using MediatR;

namespace QuizFactory.Application.Features.Generation.Queries.GetStatus;

/// <summary>
/// Проверка настроек
/// </summary>
public sealed record GetStatusQuery() : IRequest<GenerationStatusDto>;
