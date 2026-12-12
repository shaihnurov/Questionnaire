# Questionnaire Factory

Test assignment: find trending topics in real sources, generate 5 quizzes per topic,
let an editor review them, let players play them, adapt to player/editor actions.

Monolith: `backend/` (.NET 10 Web API) + `frontend/` (React + TypeScript SPA). PostgreSQL. Docker Compose.

## What to read (only what the task needs)
| Task touches | Read |
|---|---|
| backend code | `backend/BACKEND.md` |
| frontend code | `frontend/FRONTEND.md` |
| UI layout or screens | `frontend/SCREENS.md` |
| visual styling, theme | `frontend/DESIGN.md` |
| business rules (statuses, generation, scoring, adaptation) | the relevant section of `docs/PRODUCT.md` |

Do not read files for the other side unless the task changes the API contract.

## Code navigation (Graphify)
- If `graphify-out/graph.json` exists, start with the graph, not with a project scan:
  - `graphify query "<question>"` to find relevant code
  - `graphify explain "<Symbol>"` for one type and its neighbors
  - `graphify path "<A>" "<B>"` for how two things connect
- Then open only the files the graph points to.
- Never read `graphify-out/graph.json` or other graph output directly.
- Fall back to `rg` if the graph is missing, stale, or returns nothing useful.
- After changing code, run `graphify update .` once, at the end of the task.

## Working rules
- Do only the requested task. No unrelated refactoring, no speculative abstractions (KISS, YAGNI).
- If a requirement is ambiguous or conflicts with these docs, ask before coding.
- Do not add a dependency without naming it and the reason in your report. Free/OSS licenses only.
- Never commit secrets. Configuration comes from environment variables; keep `.env.example` current.
- Commit your own work when a task is complete and all checks pass. Use Conventional Commits
  with a body explaining what and why. Split unrelated changes into separate commits.
- Before committing, check `git status` and the staged diff: no secrets, .env, build output
  or files unrelated to the task.
- If a check fails or could not be run, do not commit; report it.
- Never push, amend, rebase, reset or otherwise rewrite history.
- Code comments and XML docs are in Russian. UI text, API error messages and logs are in English.

## Definition of done
1. Build, lint and tests of the touched side pass (commands are in its doc). Never claim a check you did not run.
2. New behavior has tests.
3. Docs are updated if a contract, rule or command changed.
4. Report: what changed, how it was verified, what is left or risky.
