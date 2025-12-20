# Declaration Service - Backend

Backend API для системы заполнения налоговых деклараций.

## Технологии

- .NET 8.0
- ASP.NET Core
- Entity Framework Core
- PostgreSQL
- Docker

## Структура проекта

```
DeclarationService.Api/          # API слой (контроллеры, middleware)
DeclarationService.Application/   # Слой приложения (сервисы, DTOs)
DeclarationService.Domain/        # Доменный слой (сущности)
DeclarationService.Infrastructure/# Слой инфраструктуры (EF, репозитории)
```

## Настройка

1. Установите .NET 8.0 SDK
2. Убедитесь, что PostgreSQL запущен (локально или через Docker).
3. Настройте строку подключения в `appsettings.json`:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=localhost;Port=5432;Database=DeclarationServiceDb;Username=postgres;Password=postgres;"
     }
   }
   ```

4. Примените миграции:
   ```bash
   dotnet ef database update --project DeclarationService.Infrastructure --startup-project DeclarationService.Api
   ```

## Запуск

В корневой папке (где docker-compose.yml):
```bash
docker compose up -d --build
```

Или локально только API:
```bash
cd DeclarationService.Api
dotnet run
```

API будет доступен на `http://localhost:5069`

Swagger UI: `http://localhost:5069/swagger`

## API Endpoints

### Декларации

- `POST /api/v1/declarations` - Создать декларацию
- `GET /api/v1/declarations` - Список деклараций
- `GET /api/v1/declarations/{id}` - Получить декларацию
- `PUT /api/v1/declarations/{id}` - Обновить декларацию
- `POST /api/v1/declarations/{id}/submit` - Отправить декларацию

## Архитектура

См. [ARCHITECTURE.md](./ARCHITECTURE.md) для подробного описания архитектуры.
