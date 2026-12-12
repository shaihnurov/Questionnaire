using MediatR;

namespace QuizFactory.Application.Features.Play.Queries.GetAttempt;

/// <summary>
/// Читает состояние игровой попытки
/// </summary>
internal sealed class GetAttemptHandler(PlayService play) : IRequestHandler<GetAttemptQuery, AttemptStateDto>
{
    /// <inheritdoc/>
    public Task<AttemptStateDto> Handle(GetAttemptQuery request, CancellationToken token) =>
        play.ReadAsync(request.AttemptId, request.PlayerId, token);
}
