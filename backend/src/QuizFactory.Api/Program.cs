using QuizFactory.Api.Extensions;
using QuizFactory.Application;
using QuizFactory.Domain;
using QuizFactory.Infrastructure.Extensions;
using QuizFactory.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger.ReadFrom.Configuration(builder.Configuration).ReadFrom.Services(services).Enrich.FromLogContext().WriteTo.Console());

builder.Services.AddDomain().AddApplication().AddPersistence(builder.Configuration).AddInfrastructure().AddApi();

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Postgres")))
{
    try
    {
        await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
    }
    catch (Exception exception)
    {
        app.Logger.LogCritical(exception, "Не удалось применить миграции PostgreSQL");
        throw;
    }
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapControllers();
app.MapOpenApi();
app.MapHealthChecks("/health");

await app.RunAsync();
