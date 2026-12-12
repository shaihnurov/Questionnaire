using MediatR;

namespace QuizFactory.Application.Features.Play.Queries.ListPlayQuizzes;

/// <summary>
/// Возвращает каталог опубликованных викторин
/// </summary>
internal sealed class ListPlayQuizzesHandler(PlayService play) : IRequestHandler<ListPlayQuizzesQuery, IReadOnlyList<PlayQuizDto>>
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<PlayQuizDto>> Handle(ListPlayQuizzesQuery _, CancellationToken token) =>
        play.ListAsync(token);
}
