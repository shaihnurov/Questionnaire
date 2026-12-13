using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Application.Features.Topics;

namespace QuizFactory.Api.Middleware;

/// <summary>
/// Преобразует ошибки источника тем в ответ для редактора
/// </summary>
internal sealed class TopicSourceExceptionHandler(IProblemDetailsService problems, ILogger<TopicSourceExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not TopicSourceException)
            return false;

        logger.LogWarning(exception, "Failed to retrieve Wikipedia data");

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Topic source temporarily unavailable",
                Extensions = { ["code"] = "topic_source_unavailable" }
            }
        });
    }
}