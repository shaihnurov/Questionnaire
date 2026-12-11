using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace QuizFactory.IntegrationTests.Api.Controllers;

/// <summary>
/// Создаёт исключения для проверки обработки HTTP-ошибок
/// </summary>
[ApiController]
[Route("test-errors")]
public class TestErrorsController : ControllerBase
{
    /// <summary>
    /// Имитирует ошибку прикладной валидации
    /// </summary>
    [HttpGet("validation")]
    public IActionResult Validation() => throw new ValidationException([new ValidationFailure("Title", "Обязательное поле.")]);

    /// <summary>
    /// Имитирует непредвиденное исключение
    /// </summary>
    [HttpGet("unexpected")]
    public IActionResult Unexpected() => throw new InvalidOperationException("Ошибка для теста.");
}
