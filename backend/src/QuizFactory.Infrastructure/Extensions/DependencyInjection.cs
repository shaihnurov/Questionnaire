using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Infrastructure.Generation;

namespace QuizFactory.Infrastructure.Extensions;

/// <summary>
/// Регистрация инфраструктурного слоя
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Регистрирует клиент модели и единственный обработчик очереди
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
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

        services.AddHostedService<GenerationWorker>();

        return services;
    }
}