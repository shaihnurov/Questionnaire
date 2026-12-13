using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using QuizFactory.Api.Errors;
using QuizFactory.Api.Headers;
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

        services.Configure<ApiBehaviorOptions>(options =>
        {
            var createResponse = options.InvalidModelStateResponseFactory;
            options.InvalidModelStateResponseFactory = context =>
            {
                var response = createResponse(context);
                if (context.ActionDescriptor is ControllerActionDescriptor { ControllerName: "Attempts" or "PlayQuizzes" } &&
                    response is ObjectResult { Value: ProblemDetails problem })
                    problem.Extensions["code"] = "validation_failed";
                return response;
            };
        });

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Servers = [new() { Url = "../" }];
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, _, _) =>
            {
                var header = operation.Parameters?.FirstOrDefault(parameter => parameter.Name == PlayerHeader.Name);
                if (header is Microsoft.OpenApi.OpenApiParameter parameter)
                    parameter.Required = true;
                return Task.CompletedTask;
            });
        });

        services.AddExceptionHandler<QueueExceptionHandler>();
        services.AddExceptionHandler<QuizEditorExceptionHandler>();
        services.AddExceptionHandler<PlayExceptionHandler>();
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