using MediatR;

namespace QuizFactory.Application.Features.Generation.Commands.Generate;

/// <summary>
/// Постановка темы в очередь
/// </summary>
public sealed record GenerateCommand(Guid Id) : IRequest<QueuedJobDto>;
