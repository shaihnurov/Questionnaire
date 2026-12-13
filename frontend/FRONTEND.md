# Frontend

## Stack

React 19, TypeScript (strict), Vite, Tailwind CSS v4, HeroUI v3 (`@heroui/react`, `@heroui/styles`),
React Router, TanStack Query, openapi-typescript + openapi-fetch, React Hook Form + Zod,
Vitest + Testing Library, ESLint, Prettier. Package manager: npm. No Redux or other global store.

## Structure (`frontend/src`)

- `app/` providers, router, layouts
- `pages/` route components, composition only
- `features/<name>/` `api/`, `components/`, `hooks/`, `model/` (topics, generation, editor, play, adaptation)
- `shared/` api client, reusable UI, utils

Imports go `app -> pages -> features -> shared`. A feature never imports another feature's internals.

## Rules

- API types are generated from the backend OpenAPI document. Never hand-write DTOs.
- Server state lives in TanStack Query; local UI state in components. Do not copy server data into state.
- Components render; logic goes to hooks and pure functions. No `fetch` in components. No `any`.
- Every data view has loading (Skeleton), empty, error with Retry, and success states.
- Errors or any notifications should be displayed in the lower-right corner using HeroUI's Alert component.
- Every user action gives visible feedback (pending state, toast, or inline message).
- Responsive from 360 px. Keyboard accessible.

## HeroUI

- This is **v3**, not v2/NextUI: compound components (`Card.Header`), no `HeroUIProvider`.
- Check a component's API with the `heroui-react` MCP server (`get_component_docs`) before using it.
  Request only the components you need. Do not fetch the full documentation.
- Use HeroUI components whenever one exists. Style with semantic tokens (`bg-surface`, `text-foreground`),
  never hardcoded colors.

## Commands (from `frontend/`)

- `npm run dev`, `npm run build`, `npm run lint`, `npm run typecheck`, `npm test`
- `npm run api:generate` (backend must be running)
- `npm run format`, `npm run format:check`

`api:generate` reads `http://localhost:5174/openapi/v1.json` and updates `src/shared/api/schema.d.ts`. This updated file is kept in the repository so that the frontend build can function even when the API is not running. The client sends requests with an `/api` prefix, which both Vite and Nginx strip away before forwarding the requests to the API.