using QuizFactory.Api.Middleware;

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
        services.AddControllers();
        services.AddOpenApi();
        services.AddExceptionHandler<ValidationExceptionHandler>();
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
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
