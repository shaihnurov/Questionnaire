using FluentValidation;

namespace QuizFactory.Application.Features.Play.Queries.GetAttempt;

/// <summary>
/// Проверяет параметры игрового запроса
/// </summary>
internal sealed class GetAttemptValidator : AbstractValidator<GetAttemptQuery>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public GetAttemptValidator()
    {
        RuleFor(request => request.PlayerId).NotEmpty();
        RuleFor(request => request.AttemptId).NotEmpty();
    }
}
