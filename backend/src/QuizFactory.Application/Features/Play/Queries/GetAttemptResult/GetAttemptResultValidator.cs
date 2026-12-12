using FluentValidation;

namespace QuizFactory.Application.Features.Play.Queries.GetAttemptResult;

/// <summary>
/// Проверяет параметры игрового запроса
/// </summary>
internal sealed class GetAttemptResultValidator : AbstractValidator<GetAttemptResultQuery>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public GetAttemptResultValidator()
    {
        RuleFor(request => request.PlayerId).NotEmpty();
        RuleFor(request => request.AttemptId).NotEmpty();
    }
}
