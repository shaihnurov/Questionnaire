using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Application.Features.Play;

namespace QuizFactory.Api.Middleware;

/// <summary>
/// Преобразует ошибки игрового сценария в ProblemDetails
/// </summary>
internal sealed class PlayExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not PlayException error)
            return false;

        httpContext.Response.StatusCode = error.Status;
        var problem = new ProblemDetails { Status = error.Status, Title = error.Message, Extensions = { ["code"] = error.Code } };
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
