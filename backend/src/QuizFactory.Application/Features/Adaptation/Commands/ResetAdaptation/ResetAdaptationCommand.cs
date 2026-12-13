using MediatR;

namespace QuizFactory.Application.Features.Adaptation.Commands.ResetAdaptation;

/// <summary>
/// Запрашивает сброс адаптации игрока
/// </summary>
public sealed record ResetAdaptationCommand(Guid PlayerId) : IRequest<AdaptationDto>;
