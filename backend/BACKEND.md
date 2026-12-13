# Backend

## Stack
.NET 10, ASP.NET Core Web API (controllers), EF Core + Npgsql, MediatR **12.x**, FluentValidation, Mapster, typed HttpClient + System.Text.Json, Serilog, OpenAPI, xUnit, Testcontainers.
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

- One top-level type per file. The file name matches the type name.
- Namespaces correspond to directories relative to the project root.
- The Domain uses `Entities/`, `Enums/`, `ValueObjects/`, `Exceptions/`, and `Services/`. Create only the directories you need.
- `Application` stores interfaces in `Common/Interfaces/` and repository interfaces in `Common/Interfaces/Repositories/`. Pipeline behaviors are located in `Common/Behaviors/`. Commands and queries are grouped by use case in `Features/<Feature>/Commands/<UseCase>/` or `Features/<Feature>/Queries/<UseCase>/`. Each command or query, along with its handler and validator, is placed in a separate file.
- Persistence stores context in `Context/`, configurations in `Configurations/`, repositories in `Repositories/`, and migrations in `Migrations/`. Each separately registered entity has its own configuration class. Settings for dependent types are located in their owners’ configurations.
- Infrastructure and Api group files by purpose. In Api, the following directories are used: `Controllers/`, `Middleware/`, and `Extensions/`.
- Tests mirror the structure of the code they verify.
- The build checks that namespaces correspond to directories according to rule IDE0130. Generated migrations are exempt from style rules.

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
- Provide a brief description in XML format (`<summary>`) for all public/non-public class members and properties. If a member is inherited from an interface and already has an XML comment, use `<inheritdoc/>` in the implementing class to avoid duplicating comments.
- IDs: `Guid` for aggregates.

## Code style

- Always format XML comments `<summary>` across multiple lines. Do not include a period at the end of the text.

  ```csharp
  /// <summary>
  /// Точка входа API для интеграционных тестов
  /// </summary>
  ```

- Write method signatures and calls on a single line if the entire line fits within 180 characters. Do not break parameter or argument lists into separate lines.
- If a statement exceeds the character limit, split it into as few lines as possible.

  ```csharp
  await Results.ValidationProblem(errors, title: "Request validation failed",
      extensions: new Dictionary<string, object?> { ["code"] = "validation_failed" }).ExecuteAsync(httpContext);
  ```

## Infrastructure decisions
- Generation runs in a `BackgroundService`; the job and its stage are stored in PostgreSQL, so retry works
  and unfinished jobs are recovered on restart. Only one worker instance is supported. The client polls job status.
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

## Starting the Framework

From the `backend/` directory, run `dotnet run --project src/QuizFactory.Api`. The HTTP profile uses port 5174. To run without a profile, specify `ASPNETCORE_URLS`, for example, `http://localhost:5174`.

- When `ConnectionStrings__Postgres` is set, the API applies migrations before accepting requests. A migration error is logged and stops the startup. In Docker Compose, the API starts after PostgreSQL is ready and restarts in case of an error.
- If the connection string is empty, the API skips migrations and returns `503 Unhealthy` on `/health`.
- PostgreSQL integration tests run `postgres:17-alpine` via Testcontainers. `dotnet test` requires access to the Docker Engine.
- `/openapi/v1.json` publishes the schema for the frontend type generator.
- `appsettings.example.json` shows the configuration structure. The logging level can be set using the `Serilog__MinimumLevel__Default` variable.
- Для загрузки тем из Wikipedia задайте `Wikipedia__UserAgent` в окружении API или в `.env` для Compose.
  Укажите название приложения, версию и актуальный контакт проекта. Список и существующие снимки доступны без этой настройки.

## API генерации

- `GET /generation/status` возвращает `isConfigured` и причину недоступности.
- `POST /topics/{id}/generate` и `POST /jobs/{id}/retry` возвращают 202, `jobId` и Location. Повтор сохраняет идентификатор.
- `GET /jobs/{id}` и `latestGenerationJob` в деталях темы возвращают состояние, этап, `error`, `completedQuizzes`, `totalQuizzes`, ссылки `quizzes` во всех состояниях и `failedQuizzes` с типами и причинами отказа. Причина содержит `code`, `message` и номер вопроса `slot`, если он применим. Счётчик `completedQuizzes` учитывает ранее сохранённые квизы и полученные основные ответы текущей попытки.
- Ошибки постановки в очередь возвращаются как ProblemDetails. При конфликте активного задания ответ содержит его `jobId`. Нет модели — 503, недостаточно материалов — 422, конфликт состояния — 409, неизвестная тема или задание — 404.
- Клиент использует Chat Completions и строгую JSON Schema. Только при явном отказе в поддержке схемы клиент повторяет запрос со схемой в инструкции. В этом режиме разрешены внешний блок Markdown и ведущий блок рассуждений. Проверка полей одинакова в обоих режимах.

## API редактора викторин

- `GET /topics/{id}` возвращает список всех викторин темы в `quizzes`. `GET /quizzes/{id}` возвращает статус, версию, исходную ревизию и все вопросы с правильными ответами, фрагментами, доказательствами и атрибуцией изображений.
- `PUT /quizzes/{id}/questions/{questionId}` принимает `version`, `text` и `options` с полями `text` и `isCorrect`. `POST /quizzes/{id}/questions/{questionId}/disable`, `POST /quizzes/{id}/questions/{questionId}/enable` и `POST /quizzes/{id}/ready` принимают `version`. Успешный ответ каждой команды содержит `id`, `status` и актуальную `version`.
- При устаревшей версии возвращается `409 quiz_version_conflict`. При отказе в готовности из-за количества вопросов возвращается `422 insufficient_enabled_questions` с полями `requiredEnabledQuestions` и `enabledQuestions`.

## Игровой API

- Все игровые запросы требуют непустой GUID в `X-Player-Id`. Некорректный заголовок возвращает `400 invalid_player_id`. Чужая и неизвестная попытка возвращают `404 attempt_not_found`.
- `GET /play/quizzes` возвращает квизы в статусе `ReadyForPublication`, название темы и число включённых вопросов. `POST /play/quizzes/{id}/attempts` создаёт попытку с первым вопросом, возвращает `201` и ссылку на состояние в `Location`.
- `GET /attempts/{id}` возвращает прогресс, счёт, серию и текущий вопрос без ключа ответа, доказательства и атрибуции изображения. `POST /attempts/{id}/reveal` принимает `questionId` и `expectedRevealCount`. Сервер хранит максимум два раскрытия для неотвеченного Image Reveal.
- `POST /attempts/{id}/answer` принимает `questionId` и `optionIndex` с нуля. Ответ содержит разбор и новое состояние. Ответ и раскрытие для вопроса вне текущей позиции возвращают `409 question_not_current` без изменения попытки. Несовпадение счётчика раскрытий для текущего вопроса возвращает `409 reveal_conflict`.
- `GET /attempts/{id}/result` возвращает счёт, максимум, лучшую серию и разбор снимка. До завершения возвращается `409 result_not_ready`. Редакторские правки входят в новые попытки после повторной публикации. Начатые попытки сохраняют свой пул.
- `GET /adaptation` и `DELETE /adaptation` требуют тот же `X-Player-Id` и возвращают `startingDifficulty`, `rules` и `events`. GET возвращает до 50 свежих событий. DELETE восстанавливает начальное значение и очищает журнал игрока за одну транзакцию.
- Последний ответ, признак обработки попытки, состояние адаптации и событие сохраняются вместе. После одного повтора при конфликте адаптации API возвращает `409 adaptation_version_conflict`. Поле `adaptation` в результате содержит переход и причину из журнала игрока либо `null`, если события нет.
- Миграция `CompletePlayerAdaptation` очищает прежние события адаптации и возвращает стартовую сложность существующих игроков к 2.
