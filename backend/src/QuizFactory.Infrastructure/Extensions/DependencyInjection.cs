using Microsoft.Extensions.Configuration;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Infrastructure.Generation;
using Microsoft.Extensions.DependencyInjection;

namespace QuizFactory.Infrastructure.Extensions;

/// <summary>
/// Регистрация инфраструктурного слоя
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Регистрирует клиент модели и единственный обработчик очереди
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(provider => provider.GetRequiredService<IConfiguration>().GetSection("Llm").Get<LlmOptions>() ?? new LlmOptions());
        services.AddSingleton(provider => provider.GetRequiredService<LlmOptions>().Status);
        services.AddSingleton(provider => provider.GetRequiredService<IConfiguration>().GetSection("Generation").Get<GenerationOptions>() ?? new GenerationOptions());
        services.AddSingleton(Random.Shared);
        services.AddScoped<GenerationPipeline>();
        services.AddHttpClient<IQuestionGenerator, OpenAiCompatibleQuestionGenerator>(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                ConnectTimeout = TimeSpan.FromSeconds(Math.Max(1, provider.GetRequiredService<LlmOptions>().ConnectTimeoutSeconds))
            });
        if (!string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
            services.AddHostedService<GenerationWorker>();
        return services;
    }
}
