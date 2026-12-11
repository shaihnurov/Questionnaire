# Screens

Two areas with separate layouts: **Editor** (`/editor/...`) and **Play** (`/play/...`).

| Route | Shows |
|---|---|
| `/editor/topics` | trending topics: source, popularity metric, "why trending", refresh |
| `/editor/topics/:id` | source materials with links, image attribution, "Generate 5 quizzes", stage progress, этап и сообщение об ошибке, Retry запускает генерацию с подготовки источников |
| `/editor/quizzes/:id` | questions, answers, difficulty, media, supporting source fragment beside each question, edit/disable, status, "Mark ready" |
| `/editor/adaptation` | стартовая сложность игрока, журнал изменений со ссылкой на попытку, сброс с подтверждением |
| `/play` | quizzes ready for publication |
| `/play/:quizId` | one question at a time, progress, score, streak, difficulty, feedback after answer |
| `/play/attempts/:id` | score, per-question review with source links, what adapted and why |

В Mixed Challenge по два вопроса каждой механики и каждого уровня сложности.

Rules: topics, sources, media, questions and results must be visually distinct.
Broken image: placeholder, message, Retry.
