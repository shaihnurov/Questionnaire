# Screens

Two areas with separate layouts: **Editor** (`/editor/...`) and **Play** (`/play/...`).

| Route | Shows |
|---|---|
| `/editor/topics` | trending topics: source, popularity metric, "why trending", refresh |
| `/editor/topics/:id` | source materials with links, image attribution, "Generate 5 quizzes", stage progress, счётчик сохранённых квизов и новых ответов из пяти, ссылки на сохранённые квизы, причины отказа по типам и одна кнопка Retry для недостающих типов |
| `/editor/quizzes/:id` | questions, answers, difficulty, media, supporting source fragment beside each question, edit/disable, status, "Mark ready" |
| `/editor/adaptation` | текущая и начальная сложность игрока этого браузера, правила, последние 50 событий со ссылкой на результат, сброс с подтверждением |
| `/play` | player starting difficulty, quizzes ready for publication, topic, kind and question pool size |
| `/play/:quizId` | start the quiz. With `?attemptId=…`, show one question at a time, progress, score, streak, difficulty and feedback after each answer |
| `/play/attempts/:id` | score, rank, best streak, adaptation card linked to the log when an event exists, per-question review with source links, Play again and Other quizzes |

Интерфейс и ошибки отображаются на английском. Опрос активного задания идёт каждые две секунды. После обновления страницы состояние восстанавливается из latestGenerationJob.

Если у темы есть квизы и нет задания генерации, рядом со списком квизов карточка генерации показывает «Demo quizzes loaded from the bundled seed».

В Mixed Challenge по два вопроса каждой механики и каждого уровня сложности.

Rules: topics, sources, media, questions and results must be visually distinct.
Broken image: placeholder, message, Retry.

Игровые запросы идут через same-origin `/api` с заголовком `X-Player-Id`. После обновления страницы интерфейс использует сохранённое состояние, чтобы показать текущий вопрос или итог.
При конфликте ответа или раскрытия интерфейс запрашивает актуальное состояние попытки и сообщает, что вопрос уже обработан в другой вкладке.
