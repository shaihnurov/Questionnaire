using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application;

namespace QuizFactory.UnitTests.Application.Common.Behaviors;

/// <summary>
/// Проверяет валидацию при отправке запроса через MediatR
/// </summary>
public class ValidationBehaviorTests
{
    /// <summary>
    /// Передаёт корректный запрос обработчику
    /// </summary>
    [Fact]
    public async Task ValidRequestReachesHandler()
    {
        await using var services = CreateServices();
        await using var scope = services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new TestRequest("Тема"));

        Assert.Equal("Тема", result);
    }

    /// <summary>
    /// Возвращает ошибки поля, не вызывая обработчик
    /// </summary>
    [Fact]
    public async Task InvalidRequestStopsBeforeHandler()
    {
        await using var services = CreateServices();
        await using var scope = services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var exception = await Assert.ThrowsAsync<ValidationException>(() => sender.Send(new TestRequest("")));

        Assert.Contains(exception.Errors, error => error.PropertyName == nameof(TestRequest.Title));
        Assert.False(scope.ServiceProvider.GetRequiredService<TestHandler>().WasCalled);
    }

    /// <summary>
    /// Регистрирует обработчик и валидатор для тестового запроса
    /// </summary>
    private static ServiceProvider CreateServices() => new ServiceCollection().AddApplication().AddScoped<TestHandler>().AddScoped<IRequestHandler<TestRequest, string>>(services =>
        services.GetRequiredService<TestHandler>()).AddScoped<IValidator<TestRequest>, TestValidator>().BuildServiceProvider(validateScopes: true);

    /// <summary>
    /// Запрос с обязательным заголовком
    /// </summary>
    /// <param name="Title">Заголовок запроса.</param>
    private sealed record TestRequest(string Title) : IRequest<string>;

    /// <summary>
    /// Проверяет наличие заголовка
    /// </summary>
    private sealed class TestValidator : AbstractValidator<TestRequest>
    {
        /// <summary>
        /// Запрещает пустой заголовок
        /// </summary>
        public TestValidator() => RuleFor(request => request.Title).NotEmpty();
    }

    /// <summary>
    /// Запоминает факт вызова и возвращает заголовок
    /// </summary>
    private sealed class TestHandler : IRequestHandler<TestRequest, string>
    {
        /// <summary>
        /// Показывает, дошёл ли запрос до обработчика
        /// </summary>
        public bool WasCalled { get; private set; }

        /// <summary>
        /// Возвращает заголовок прошедшего проверку запроса
        /// </summary>
        public Task<string> Handle(TestRequest request, CancellationToken cancellationToken)
        {
            WasCalled = true;
            return Task.FromResult(request.Title);
        }
    }
}
