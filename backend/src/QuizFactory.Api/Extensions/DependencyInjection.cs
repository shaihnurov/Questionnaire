using QuizFactory.Api.Controllers;
using QuizFactory.Api.Middleware;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Infrastructure.Topics;

namespace QuizFactory.Api.Extensions;

/// <summary>
/// Регистрация HTTP-слоя
/// </summary>
internal static class DependencyInjection
{
    /// <summary>
    /// Подключает контроллеры, OpenAPI и единый формат ошибок
    /// </summary>
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider => provider.GetRequiredService<IConfiguration>().GetSection("Generation").Get<GenerationRequirements>() ?? new GenerationRequirements());
        services.AddHttpClient<ITopicSource, WikipediaTopicSource>((provider, client) =>
        {
            client.BaseAddress = new Uri("https://en.wikipedia.org/");
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            var userAgent = provider.GetRequiredService<IConfiguration>()["Wikipedia:UserAgent"];
            if (!string.IsNullOrWhiteSpace(userAgent))
                client.DefaultRequestHeaders.UserAgent.TryParseAdd(userAgent);
        });
        services.AddControllers();
        services.AddOpenApi();
        services.AddExceptionHandler<QueueExceptionHandler>();
        services.AddExceptionHandler<QuizEditorExceptionHandler>();
        services.AddExceptionHandler<ValidationExceptionHandler>();
        services.AddExceptionHandler<TopicSourceExceptionHandler>();
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                if (context.ProblemDetails is QuizReadinessProblemDetails)
                    return;

                var code = context.ProblemDetails.Status switch
                {
                    StatusCodes.Status400BadRequest => "bad_request",
                    StatusCodes.Status404NotFound => "not_found",
                    StatusCodes.Status500InternalServerError => "internal_error",
                    var status => $"http_{status}"
                };
                context.ProblemDetails.Extensions.TryAdd("code", code);
            };
        });
        return services;
    }
}
