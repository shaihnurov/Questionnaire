using MediatR;

namespace QuizFactory.Application.Features.Play.Queries.GetAttemptResult;

/// <summary>
/// Читает итог игровой попытки
/// </summary>
internal sealed class GetAttemptResultHandler(PlayService play) : IRequestHandler<GetAttemptResultQuery, AttemptResultDto>
{
    /// <inheritdoc/>
    public Task<AttemptResultDto> Handle(GetAttemptResultQuery request, CancellationToken token) =>
        play.ResultAsync(request.AttemptId, request.PlayerId, token);
}
