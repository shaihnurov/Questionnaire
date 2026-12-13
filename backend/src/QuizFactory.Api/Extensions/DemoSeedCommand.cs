using QuizFactory.Persistence.Demo;

namespace QuizFactory.Api.Extensions;

/// <summary>
/// Запускает экспорт демонстрационной темы без запуска HTTP-сервера
/// </summary>
internal static class DemoSeedCommand
{
    /// <summary>
    /// Экспортирует данные в каталог backend текущего проекта
    /// </summary>
    public static async Task RunAsync(WebApplication app)
    {
        if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Postgres")))
            throw new InvalidOperationException("Set ConnectionStrings:Postgres before exporting the demo topic.");

        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "QuizFactory.slnx")))
            directory = directory.Parent;

        if (directory is null)
            throw new InvalidOperationException("Run export-demo from a build of the API project under backend.");

        var path = Path.Combine(directory.FullName, DemoSeedStore.RelativePath);
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoSeedStore>().ExportAsync(path, app.Lifetime.ApplicationStopping);
        Console.WriteLine($"Exported demo topic to {path}");
    }
}