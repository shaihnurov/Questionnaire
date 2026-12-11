using QuizFactory.Api;
using QuizFactory.Application;
using QuizFactory.Domain;
using QuizFactory.Infrastructure;
using QuizFactory.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services
    .AddDomain()
    .AddApplication()
    .AddPersistence(builder.Configuration)
    .AddInfrastructure()
    .AddApi();

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapControllers();
app.MapOpenApi();
app.MapHealthChecks("/health");
app.Run();

/// <summary>Точка входа API для интеграционных тестов.</summary>
public partial class Program;
