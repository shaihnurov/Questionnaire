using FluentValidation;

namespace QuizFactory.Application.Features.Play.Commands.StartAttempt;

/// <summary>
/// Проверяет параметры игрового запроса
/// </summary>
internal sealed class StartAttemptValidator : AbstractValidator<StartAttemptCommand>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public StartAttemptValidator()
    {
        RuleFor(request => request.PlayerId).NotEmpty();
        RuleFor(request => request.QuizId).NotEmpty();
    }
}
