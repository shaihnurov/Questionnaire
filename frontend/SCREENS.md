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

The interface and error messages are displayed in English. The status of an active task is polled every two seconds. Upon page refresh, the state is restored from `latestGenerationJob`.

If a topic contains quizzes but no generation task is present, the generation card next to the quiz list displays: "Demo quizzes loaded from the bundled seed."

A "Mixed Challenge" includes two questions for each mechanic and each difficulty level.

Rules: topics, sources, media, questions, and results must be visually distinct.
Broken image: displays a placeholder, an error message, and a "Retry" option.

Game-related requests are sent via a same-origin `/api` endpoint, including an `X-Player-Id` header. After a page refresh, the interface uses the saved state to display the current question or the final results.
In the event of a conflict—such as when an answer is submitted or a reveal is triggered—the interface fetches the current state of the attempt and notifies the user that the question has already been processed in another browser tab.
