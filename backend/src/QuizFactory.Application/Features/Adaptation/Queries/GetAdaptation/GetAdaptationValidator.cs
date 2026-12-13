using FluentValidation;

namespace QuizFactory.Application.Features.Adaptation.Queries.GetAdaptation;

/// <summary>
/// Проверяет идентификатор игрока
/// </summary>
internal sealed class GetAdaptationValidator : AbstractValidator<GetAdaptationQuery>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public GetAdaptationValidator() => RuleFor(request => request.PlayerId).NotEmpty();
}
