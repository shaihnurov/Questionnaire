# Codex tasks (one task = one new chat; do not give this whole file to the agent)
 
Use /plan for 02, 04 and 07. Review the diff and commit before the next task.
 
## 01 Scaffold
Create the repository skeleton: backend solution with the projects and references from backend/BACKEND.md,
frontend Vite app per frontend/FRONTEND.md with HeroUI wired up, docker-compose (PostgreSQL, api, web),
.gitignore (.env, appsettings*.json except example, graphify-out/), .env.example. No business features.
Done: both sides build, `docker compose up` shows the web page and a healthy API.
 
## 02 Domain and persistence
Model topics, source materials, quizzes, questions, jobs, attempts, adaptation state per docs/PRODUCT.md.
Add EF configurations, first migration, repositories.
Done: unit tests for status transitions; integration test saves and loads a quiz.
 
## 03 Trending topics (backend + UI)
Implement the Wikipedia source, refresh/list/details endpoints, and the two topic screens.
Done: real topics with views and source links are visible; fallback and error states are tested.
 
## 04 Generation pipeline
LLM client (OpenAI-compatible), background job with stages, grounding validation, retry.
See "Five quizzes", "Grounding", "Lifecycle".
Done: with a real model one topic yields 5 quizzes; with no model the app still starts; tests cover invalid JSON, missing quote, failed stage, retry.
 
## 04b Demo seed
After the user has generated and reviewed one good topic: add an export of that topic with its quizzes to JSON
and an idempotent seeder. See "Demo mode".
Done: a clean database with no LLM settings shows the demo topic and 5 playable quizzes.
 
## 05 Editor
Endpoints and screens for review, edit, disable, mark ready, generation progress.
Done: an edit persists after reload; editing a ready quiz returns it to Editing.
 
## 06 Play
Attempts, server-side scoring, the three mechanics, results screen.
Done: scoring unit tests; a changed question appears in a new attempt.
 
## 07 Adaptation
Implement the "Adaptation" section, the adaptation screen, reset.
Done: tests for each rule and its bounds; the log shows what influenced the change.
 
## 08 Verification and delivery
Walk through "How to test": select topic -> 5 quizzes -> play -> edit -> check source -> see adaptation -> reset.
Fix defects only. Write README.md (run, verify, data, logic, external services, key setup,
adaptation, state storage and reset, decisions, limitations). Scan the working tree and git history for secrets.
Done: a clean clone starts in demo mode using only the README; README explains LM Studio and cloud setup.
 