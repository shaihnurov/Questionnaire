using FluentValidation;

namespace QuizFactory.Application.Features.Generation.Commands.Generate;

/// <summary>
/// Проверка идентификатора
/// </summary>
internal sealed class GenerateCommandValidator : AbstractValidator<GenerateCommand>
{
    /// <summary>
    /// Требует непустой идентификатор
    /// </summary>
    public GenerateCommandValidator() => RuleFor(request => request.Id).NotEmpty().WithMessage("An ID is required.");
}
