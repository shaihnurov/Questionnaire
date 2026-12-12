using FluentValidation;

namespace QuizFactory.Application.Features.Play.Queries.ListPlayQuizzes;

/// <summary>
/// Проверяет параметры игрового запроса
/// </summary>
internal sealed class ListPlayQuizzesValidator : AbstractValidator<ListPlayQuizzesQuery>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public ListPlayQuizzesValidator()
    {
        RuleFor(request => request.PlayerId).NotEmpty();
    }
}
