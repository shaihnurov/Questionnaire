using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Api.Controllers;
using QuizFactory.Application.Features.Quizzes;
using QuizFactory.Domain.Exceptions;

namespace QuizFactory.Api.Middleware;

/// <summary>
/// Преобразует ошибки редактора в ProblemDetails
/// </summary>
internal sealed class QuizEditorExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            QuizEditorException error => new ProblemDetails { Status = error.Status, Title = error.Message, Extensions = { ["code"] = error.Code } },
            InsufficientEnabledQuestionsException error => new QuizReadinessProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = error.Message,
                RequiredEnabledQuestions = error.RequiredEnabledQuestions,
                EnabledQuestions = error.EnabledQuestions
            },
            _ => null
        };
        if (problem is null)
            return false;

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
