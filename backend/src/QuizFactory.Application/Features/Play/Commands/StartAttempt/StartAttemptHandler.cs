using MediatR;

namespace QuizFactory.Application.Features.Play.Commands.StartAttempt;

/// <summary>
/// Запускает новую игровую попытку
/// </summary>
internal sealed class StartAttemptHandler(PlayService play) : IRequestHandler<StartAttemptCommand, AttemptStateDto>
{
    /// <inheritdoc/>
    public Task<AttemptStateDto> Handle(StartAttemptCommand request, CancellationToken token) =>
        play.StartAsync(request.QuizId, request.PlayerId, token);
}
