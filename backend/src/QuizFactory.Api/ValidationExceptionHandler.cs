using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace QuizFactory.Api;

/// <summary>Преобразует ошибки прикладной валидации в ProblemDetails.</summary>
internal sealed class ValidationExceptionHandler : IExceptionHandler
{
    /// <summary>Возвращает HTTP 400 с ошибками по полям.</summary>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validationException)
        {
            return false;
        }

        var errors = validationException.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray());
        await Results.ValidationProblem(
            errors,
            title: "Ошибка валидации запроса.",
            extensions: new Dictionary<string, object?> { ["code"] = "validation_failed" })
            .ExecuteAsync(httpContext);
        return true;
    }
}
