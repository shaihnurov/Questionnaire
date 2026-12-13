using QuizFactory.Api.Extensions;
using QuizFactory.Application;
using QuizFactory.Domain;
using QuizFactory.Infrastructure.Extensions;
using QuizFactory.Persistence;
using QuizFactory.Persistence.Demo;
using Serilog;

var exportDemo = args is ["export-demo"];
var builder = WebApplication.CreateBuilder(exportDemo ? [] : args);

builder.Services.AddSerilog((services, logger) => logger.ReadFrom.Configuration(builder.Configuration).ReadFrom.Services(services).Enrich.FromLogContext().WriteTo.Console());
builder.Services.AddDomain().AddApplication().AddPersistence(builder.Configuration).AddInfrastructure(builder.Configuration).AddApi();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (exportDemo)
{
    await using (app)
        await DemoSeedCommand.RunAsync(app);
    return;
}

if (!string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Postgres")))
{
    try
    {
        await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
        if (app.Configuration.GetValue("DemoSeed:Enabled", true))
        {
            var path = Path.Combine(AppContext.BaseDirectory, DemoSeedStore.RelativePath);
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DemoSeedStore>().ImportAsync(path, app.Lifetime.ApplicationStopping);
        }
    }
    catch (Exception exception)
    {
        app.Logger.LogCritical(exception, "Failed to initialize PostgreSQL");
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
