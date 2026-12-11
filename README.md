# Фабрика викторин

Скопируйте `.env.example` в `.env`, задайте локальный пароль в `POSTGRES_PASSWORD` и запустите из корня:

```powershell
docker compose up --build
```

- Веб-интерфейс по умолчанию доступен на [localhost:8080](http://localhost:8080/).
- [Проверка PostgreSQL](http://localhost:8080/health) возвращает `200 Healthy` при доступной базе и `503 Unhealthy` при сбое.
- [OpenAPI](http://localhost:5174/openapi/v1.json) доступен на порту API. Веб-сервер передаёт запросы под `/api/` в API, убирая этот префикс.

Команды для локальной разработки приведены в [BACKEND.md](backend/BACKEND.md) и [FRONTEND.md](frontend/FRONTEND.md).
