using FluentValidation;

namespace QuizFactory.Application.Features.Generation.Commands.Retry;

/// <summary>
/// Проверка идентификатора
/// </summary>
internal sealed class RetryCommandValidator : AbstractValidator<RetryCommand>
{
    /// <summary>
    /// Требует непустой идентификатор
    /// </summary>
    public RetryCommandValidator() => RuleFor(request => request.Id).NotEmpty().WithMessage("An ID is required.");
}
