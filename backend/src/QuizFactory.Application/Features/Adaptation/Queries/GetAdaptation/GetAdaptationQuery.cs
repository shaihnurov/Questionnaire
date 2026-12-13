using MediatR;

namespace QuizFactory.Application.Features.Adaptation.Queries.GetAdaptation;

/// <summary>
/// Запрашивает стартовую сложность и журнал игрока
/// </summary>
public sealed record GetAdaptationQuery(Guid PlayerId) : IRequest<AdaptationDto>;
