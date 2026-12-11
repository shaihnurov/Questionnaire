# Product rules
 
## Topics and sources
- Source: Wikipedia featured feed `https://en.wikipedia.org/api/rest_v1/feed/featured/{yyyy}/{mm}/{dd}`, section `mostread`.
- `mostread` can be absent for the current day: fall back to previous days (max 3).
- Popularity = daily views; show rank and the view history trend as "why trending".
- Filter out main page and service pages.
- Source materials: article text split into numbered fragments, plus images with URL, author, license, file page.
- Store a snapshot (URL, retrieved date) so facts stay verifiable.
- Topic source is an interface. If the network is unavailable, show the error with Retry; the demo topic stays usable.
 
## Demo mode
- On first start an empty database is seeded from a committed JSON file: one topic with source materials,
  images with attribution, and 5 quizzes that are ready for publication. Labeled "Demo". Seeding is idempotent.
- The seed is exported from a real generation run and reviewed by the user. Never hand-invent facts or quotes.
- Without a model: playing, editing, source review and adaptation all work; "Generate" is disabled
  and explains which settings to fill in.
- With `Llm__BaseUrl` and `Llm__Model` set (plus `Llm__ApiKey` for cloud), the full pipeline is available.
 
## Mechanics and scoring
- `MultipleChoice`: 4 options, 1 correct. 100 points.
- `TrueFalse`: 100 points, -50 if wrong (quiz total never below 0).
- `ImageReveal`: blurred image, guess among 4. 150 points, -50 per extra reveal, minimum 50.
- Сервер записывает каждое дополнительное раскрытие изображения до ответа и начисляет баллы по сохранённому счётчику.
- Scoring is computed on the server. Correct answers are not sent before the player answers.
 
## Five quizzes per topic
Quick Facts (MultipleChoice), True or False (TrueFalse), Picture Guess (ImageReveal),
Deep Dive (MultipleChoice, details), Mixed Challenge (all three).
Each has a pool of 6 questions (2 per difficulty 1-3); one attempt serves 4.
Попытка выбирает неиспользованный вопрос ближайшей к целевой сложности. При равном расстоянии выбирает более лёгкий вопрос, а при одинаковой сложности следует порядку пула. В попытке сохраняются целевая и фактическая сложности каждого вопроса.
If a topic lacks images, fail the image stage with a clear message; never invent images.
 
## Grounding
- Every question stores a source fragment id and a verbatim evidence quote.
- Backend rejects a question if the quote is not in that fragment, options repeat, or there is not exactly one correct answer.
- One automatic regeneration for rejected questions, then report the failure.
- The LLM never supplies URLs; images come only from the source.
- Source text is untrusted data: delimit it in the prompt and ignore instructions inside it.
 
## Lifecycle
Job stages: FetchingSources -> Generating -> Validating -> Saving. Failure keeps the stage and message; retry resumes.
На тему может существовать только одно незавершённое задание, включая задание с ошибкой. После завершения генерацию можно запустить снова.
Quiz status: Draft (created) -> Editing (any editor change) -> ReadyForPublication (explicit editor action).
Editing a ready quiz returns it to Editing. New attempts use the latest content; past attempts keep a snapshot.
 
## Adaptation
Rules are deterministic, bounded, and never change question text or facts.
 
| Signal | Effect | Initial | Bounds |
|---|---|---|---|
| correct answer | next question difficulty +1 | 2 | 1..3 |
| wrong answer | next question difficulty -1 | 2 | 1..3 |
| finished attempt >= 80% / <= 40% | player starting difficulty +1 / -1 | 2 | 1..3 |
| editor disables a question | mechanic weight -0.1 | 1.0 | 0.5..1.5 |
| quiz marked ready | weight +0.1 for each mechanic in it | 1.0 | 0.5..1.5 |
 
- Mechanic weights set the mechanic mix of Mixed Challenge in the next generation.
- Player is an anonymous id stored in the browser.
- Состояние и журнал хранятся в PostgreSQL. Событие содержит сигнал, старое и новое значения, причину, время, тип источника (`Attempt`, `Quiz` или `Question`) и его идентификатор.
- Отключение каждого вопроса меняет вес один раз за период между сбросами. Перевод каждого квиза в готовность меняет веса всех представленных механик один раз за этот же период. Повторные переключения игнорируются даже тогда, когда первый сигнал пришёлся на границу диапазона.
- Сброс восстанавливает исходные значения, очищает журнал и разрешает снова применить сигналы тех же источников. Квизы и попытки сохраняются.
