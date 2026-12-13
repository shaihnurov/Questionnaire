using FluentValidation;

namespace QuizFactory.Application.Features.Adaptation.Commands.ResetAdaptation;

/// <summary>
/// Проверяет идентификатор игрока
/// </summary>
internal sealed class ResetAdaptationValidator : AbstractValidator<ResetAdaptationCommand>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public ResetAdaptationValidator() => RuleFor(request => request.PlayerId).NotEmpty();
}
