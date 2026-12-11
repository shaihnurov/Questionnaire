# Backend

## Stack
.NET 10, ASP.NET Core Web API (controllers), EF Core + Npgsql, MediatR **12.x**, FluentValidation, Mapster, Microsoft.Extensions.AI, Serilog, OpenAPI, xUnit, NSubstitute, Testcontainers.
Do not use FluentAssertions 8+.

## Projects (`backend/src`, names `QuizFactory.*`)
| Project | Contains | References |
|---|---|---|
| Domain | entities, value objects, enums, domain rules, scoring, adaptation rules | nothing |
| Application | Commands, Queries, handlers, DTOs, validators, mappings, interfaces | Domain |
| Persistence | DbContext, configurations, migrations, repositories | Application, Domain |
| Infrastructure | topic sources, LLM client, background generation worker | Application, Domain |
| Api | controllers, middleware, DI composition root | Application; Persistence and Infrastructure for DI only |

Tests: `backend/tests/QuizFactory.UnitTests`, `QuizFactory.IntegrationTests`.

## File structure

- Один тип верхнего уровня на файл. Имя файла совпадает с именем типа.
- Пространства имён соответствуют каталогам относительно корня проекта.
- Domain использует `Entities/`, `Enums/`, `ValueObjects/`, `Exceptions/` и `Services/`. Создавайте только нужные каталоги.
- Application хранит интерфейсы в `Common/Interfaces/`, а интерфейсы репозиториев в `Common/Interfaces/Repositories/`. Поведения конвейера находятся в `Common/Behaviors/`. Команды и запросы группируются по сценариям в `Features/<Feature>/Commands/<UseCase>/` или `Features/<Feature>/Queries/<UseCase>/`. Команда или запрос, обработчик и валидатор размещаются в отдельных файлах.
- Persistence хранит контекст в `Context/`, конфигурации в `Configurations/`, репозитории в `Repositories/`, миграции в `Migrations/`. Для каждой отдельно регистрируемой сущности предусмотрен свой класс конфигурации. Настройки зависимых типов находятся в конфигурациях их владельцев.
- Infrastructure и Api группируют файлы по назначению. В Api используются `Controllers/`, `Middleware/` и `Extensions/`.
- Тесты повторяют структуру кода, который проверяют.
- Сборка проверяет соответствие пространств имён каталогам по правилу IDE0130. Сгенерированные миграции освобождены от правил стиля.

## Rules
- Controllers only map the request, call `ISender`, and map the result. No logic.
- One use case = one Command or Query with its handler and validator, grouped by feature folder.
- Validation runs in a MediatR pipeline behavior.
- Invariants and status transitions live in Domain methods, not in handlers or setters.
- Repositories are per aggregate. No generic repository. Read queries project to DTOs, `AsNoTracking`.
- Never expose entities from the API.
- Errors are RFC 7807 ProblemDetails with a stable `code`; generation errors also carry `stage`.
- Async all the way with `CancellationToken`.
- File-scoped namespaces, primary constructors where they fit, nullable enabled, warnings as errors.
- Brief XML `<summary>` on all public/private members and property.
- IDs: `Guid` for aggregates.

## Code style

- Всегда оформляйте XML-комментарии `<summary>` в несколько строк. Не ставьте точку в конце текста.

  ```csharp
  /// <summary>
  /// Точка входа API для интеграционных тестов
  /// </summary>
  ```

- Пишите сигнатуры методов и вызовы в одну строку, если строка целиком укладывается в 180 символов. Не раскладывайте списки параметров или аргументов по одному элементу на строку.
- Если оператор не укладывается в лимит, переносите его на минимальное число строк.

  ```csharp
  await Results.ValidationProblem(errors, title: "Request validation failed",
      extensions: new Dictionary<string, object?> { ["code"] = "validation_failed" }).ExecuteAsync(httpContext);
  ```

## Infrastructure decisions
- Generation runs in a `BackgroundService`; the job and its stage are stored in PostgreSQL, so retry works
  and unfinished jobs are recovered on restart. The client polls job status.
- No Redis, RabbitMQ or SignalR unless a task asks for them.
- LLM: one OpenAI-compatible client behind an Application interface. LM Studio and cloud providers differ
  only by config: `Llm__BaseUrl`, `Llm__Model`, `Llm__ApiKey` (key optional for LM Studio).
- The app must start with no LLM configured; only generation is unavailable (see Demo mode in `docs/PRODUCT.md`).
- Tests substitute the LLM interface; there is no fake provider in production code.
- Request structured JSON output, then validate it in code. Never trust model output.
- External HTTP: typed `HttpClient`, timeout, retry, descriptive `User-Agent`.

## Commands (from `backend/`)
- `dotnet build`
- `dotnet test`
- `dotnet ef migrations add <Name> -p src/QuizFactory.Persistence -s src/QuizFactory.Api`

## Запуск каркаса

Из каталога `backend/` выполните `dotnet run --project src/QuizFactory.Api`. Профиль HTTP использует порт 5174. Для запуска без профиля укажите `ASPNETCORE_URLS`, например `http://localhost:5174`.

- При заданной `ConnectionStrings__Postgres` API применяет миграции до приёма запросов. Ошибка миграции записывается в журнал и останавливает запуск. В Docker Compose API запускается после готовности PostgreSQL и перезапускается при ошибке.
- При пустой строке подключения API пропускает миграции и возвращает `503 Unhealthy` на `/health`.
- Интеграционные тесты PostgreSQL запускают `postgres:17-alpine` через Testcontainers. Для `dotnet test` нужен доступ к Docker Engine.
- `/openapi/v1.json` публикует схему для генератора типов frontend.
- `appsettings.example.json` показывает структуру конфигурации. Уровень журналирования можно задать переменной `Serilog__MinimumLevel__Default`.
