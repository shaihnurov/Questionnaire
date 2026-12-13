using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Application.Features.Generation;

namespace QuizFactory.Api.Middleware;

/// <summary>
/// Преобразует отказ очереди в ProblemDetails
/// </summary>
internal sealed class QueueExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not QueueException error)
            return false;

        httpContext.Response.StatusCode = error.Status;
        var problem = new ProblemDetails { Status = error.Status, Title = error.Message, Extensions = { ["code"] = error.Code } };

        if (error.Stage is not null)
            problem.Extensions["stage"] = error.Stage;
        if (error.JobId.HasValue)
            problem.Extensions["jobId"] = error.JobId;

        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}