# Backend

## Stack
.NET 10, ASP.NET Core Web API (controllers), EF Core + Npgsql, MediatR **12.x**, FluentValidation, typed HttpClient + System.Text.Json, Serilog, OpenAPI, xUnit, Testcontainers.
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
- Cross-aggregate quiz projections for the editor and game use dedicated interfaces in Application and implementations in `Persistence/Queries/`.
- The topic repository reads individual source snapshots by topic and snapshot ID.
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
- After a job is saved by either queue command, an in-memory notification wakes the worker. When idle, the worker also checks PostgreSQL every 10 seconds.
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
- PostgreSQL integration tests run `postgres:18-alpine` via Testcontainers. `dotnet test` requires access to the Docker Engine.
- `/openapi/v1.json` publishes the schema for the frontend type generator.
- Swagger UI at `/swagger/index.html` uses the same schema. The web proxy serves it at `/api/swagger/index.html`.
- `appsettings.example.json` shows the configuration structure. The logging level can be set using the `Serilog__MinimumLevel__Default` variable.
- The example settings and Docker image log EF Core database commands at `Warning` and above.
- Для загрузки тем из Wikipedia задайте `Wikipedia__UserAgent` в окружении API или в `.env` для Compose.
  Укажите название приложения, версию и актуальный контакт проекта. Список и существующие снимки доступны без этой настройки.

## Generation API

- `GET /generation/status` returns `isConfigured` and the reason for unavailability.
- `POST /topics/{id}/generate` and `POST /jobs/{id}/retry` return a 202 status code, `jobId`, and a Location header. A retry preserves the ID.
- `GET /jobs/{id}` and `latestGenerationJob` in the topic details return the status, stage, `error`, `completedQuizzes`, `totalQuizzes`, links to `quizzes` in all states, and `failedQuizzes` with failure types and reasons. The reason includes `code`, `message`, and the question number `slot`, if applicable. The `completedQuizzes` counter takes into account previously saved quizzes and the main answers received for the current attempt.
- Queuing errors are returned as `ProblemDetails`. In the event of a conflict with an active task, the response contains its `jobId`. No model—503, insufficient materials—422, state conflict—409, unknown topic or task—404.
- The client uses Chat Completions and a strict JSON Schema. Only if support for the schema is explicitly denied does the client repeat the request with the schema specified in the instructions. In this mode, an external Markdown block and a lead reasoning block are allowed. Field validation is the same in both modes.

## Quiz Editor API

- `GET /topics/{id}` returns a list of all quizzes for the topic in `quizzes`. `GET /quizzes/{id}` returns the status, version, source revision, and all questions along with their correct answers, snippets, proofs, and image attribution.
- `PUT /quizzes/{id}/questions/{questionId}` accepts `version`, `text`, and `options`, with `text` and `isCorrect` fields. `POST /quizzes/{id}/questions/{questionId}/disable`, `POST /quizzes/{id}/questions/{questionId}/enable`, and `POST /quizzes/{id}/ready` accept `version`. A successful response to each command contains `id`, `status`, and the current `version`.
- If the version is out of date, a `409 quiz_version_conflict` response is returned. If readiness is denied due to the number of questions, a `422 insufficient_enabled_questions` response is returned with the `requiredEnabledQuestions` and `enabledQuestions` fields.

## Game API

- All game requests require a non-empty GUID in the `X-Player-Id` header. An invalid header results in a `400 invalid_player_id` error. Attempts that do not belong to the user or do not exist result in a `404 attempt_not_found` error.
- `GET /play/quizzes` returns quizzes with a status of `ReadyForPublication`, including the topic title and the number of questions contained. `POST /play/quizzes/{id}/attempts` creates an attempt, provides the first question, and returns a `201` status code along with a link to the attempt state in the `Location` header.
- `GET /attempts/{id}` returns the current progress, score, streak, and the active question—excluding the answer key, supporting evidence, and image attribution. `POST /attempts/{id}/reveal` accepts a `questionId` and an `expectedRevealCount`. The server stores a maximum of two reveals for an unanswered "Image Reveal" question.
- `POST /attempts/{id}/answer` accepts a `questionId` and a zero-based `optionIndex`. The response includes an explanation and the updated state. Submitting an answer or a reveal for a question that is not the current one results in a `409 question_not_current` error, with no changes made to the attempt. A mismatch in the reveal count for the current question results in a `409 reveal_conflict` error.
- `GET /attempts/{id}/result` returns the score, maximum possible score, best streak, and a breakdown of the session. If the game is not yet complete, it returns a `409 result_not_ready` error. Editorial changes are reflected in new attempts created after a quiz is republished; existing, in-progress attempts retain their original question pool.
- `GET /adaptation` and `DELETE /adaptation` require the same `X-Player-Id` header and return the `startingDifficulty`, `rules`, and `events`. The `GET` request returns up to 50 recent events. The `DELETE` request resets the difficulty to its initial value and clears the player's event log in a single transaction. - The latest response, the indicator that an attempt has been processed, the adaptation state, and the event are all saved together. In the event of an adaptation conflict, the API returns a `409 adaptation_version_conflict` status after one retry. The `adaptation` field in the response contains the transition and the reason—derived from the player's log—or `null` if no event exists.
- The `CompletePlayerAdaptation` migration clears legacy adaptation events and resets the starting difficulty for existing players to 2.
