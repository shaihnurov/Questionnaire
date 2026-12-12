using MediatR;

namespace QuizFactory.Application.Features.Play.Queries.ListPlayQuizzes;

/// <summary>
/// Возвращает каталог опубликованных викторин
/// </summary>
public sealed record ListPlayQuizzesQuery(Guid PlayerId) : IRequest<IReadOnlyList<PlayQuizDto>>;
