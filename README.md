# Declaration Service - Backend

Backend API для системы заполнения налоговых деклараций.

<<<<<<< HEAD
## 🛠 Tech Stack
- **.NET 8 / ASP.NET Core Web API**
- **Entity Framework Core**
- **SQL Server** (Express/Developer or cloud-hosted)
- **C# 12**
- **Swagger / OpenAPI**
- **Migrations via EF Core Tools**


## local run
- docker compose build
- docker compose up -d
- docker compose run --rm migrator
- open http://localhost:8080/
=======
## Технологии

- .NET 8.0
- ASP.NET Core
- Entity Framework Core
- SQL Server

## Структура проекта

```
DeclarationService.Api/          # API слой (контроллеры, middleware)
DeclarationService.Application/   # Слой приложения (сервисы, DTOs)
DeclarationService.Domain/        # Доменный слой (сущности)
DeclarationService.Infrastructure/# Слой инфраструктуры (EF, репозитории)
```

## Настройка

1. Установите .NET 8.0 SDK
2. Настройте строку подключения в `appsettings.json`:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DeclarationServiceDb;Trusted_Connection=True;TrustServerCertificate=True;"
     }
   }
   ```

3. Примените миграции:
   ```bash
   dotnet ef database update --project DeclarationService.Infrastructure --startup-project DeclarationService.Api
   ```

## Запуск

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
>>>>>>> f663ad5 (Improved error handling)
