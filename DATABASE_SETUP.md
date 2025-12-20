# Инструкция по настройке базы данных

## Быстрый старт

### Вариант 1: Автоматическое создание (рекомендуется)

База данных создается автоматически при первом запуске бэкенда в режиме разработки.

Просто запустите:
```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet run
```

Миграции применятся автоматически.

### Вариант 2: Ручное применение миграций

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet ef database update --project ../DeclarationService.Infrastructure
```

### Вариант 3: SQL скрипт

Если предпочитаете использовать SQL напрямую:

```bash
# Подключитесь к SQL Server и выполните:
sqlcmd -S (localdb)\MSSQLLocalDB -i DeclarationService.Infrastructure/Persistence/Scripts/CreateDatabase.sql
```

Или откройте файл `CreateDatabase.sql` в SQL Server Management Studio и выполните его.

## Структура базы данных

### Таблица Users

Содержит информацию о пользователях системы:
- Уникальный email для входа
- Хешированный пароль (PBKDF2)
- Роль (User/Admin)
- Статус активности
- Подтверждение email

### Таблица Declarations

Содержит налоговые декларации:
- Связь с пользователем (внешний ключ)
- Податковый год
- Код страны
- Статус декларации
- Даты создания, обновления и отправки

## Безопасность паролей

Пароли хешируются с использованием **PBKDF2**:
- **Алгоритм**: SHA-256
- **Итерации**: 100,000 (рекомендовано OWASP)
- **Соль**: 16 байт (уникальная для каждого пароля)
- **Хеш**: 32 байта
- **Формат**: `Base64(salt):Base64(hash)`

Это обеспечивает защиту от:
- Rainbow tables (благодаря уникальной соли)
- Brute force атак (благодаря большому количеству итераций)
- Timing attacks (благодаря FixedTimeEquals)

## Зависимости между таблицами

```
Users (1) ──< (много) Declarations
```

- Один пользователь может иметь много деклараций
- При удалении пользователя все его декларации удаляются автоматически (CASCADE DELETE)
- Это обеспечивает целостность данных

## Индексы

### Users
- `IX_Users_Email` (UNIQUE) - быстрый поиск по email
- `IX_Users_Role` - фильтрация по ролям
- `IX_Users_IsActive` - фильтрация активных пользователей

### Declarations
- `IX_Declarations_UserId` - поиск деклараций пользователя
- `IX_Declarations_UserId_Status` (составной) - фильтрация по пользователю и статусу
- `IX_Declarations_TaxYear` - поиск по году
- `IX_Declarations_CreatedAtUtc` - сортировка по дате

## Проверка установки

После применения миграций проверьте:

1. **Таблицы созданы**:
```sql
SELECT TABLE_NAME 
FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_SCHEMA = 'dbo' 
AND TABLE_NAME IN ('Users', 'Declarations');
```

2. **Внешний ключ создан**:
```sql
SELECT name 
FROM sys.foreign_keys 
WHERE name = 'FK_Declarations_Users';
```

3. **Индексы созданы**:
```sql
SELECT name 
FROM sys.indexes 
WHERE object_id IN (
    OBJECT_ID('dbo.Users'), 
    OBJECT_ID('dbo.Declarations')
);
```

## Миграция существующих данных

Если у вас уже есть данные в старой версии БД:

1. **Создайте резервную копию**:
```sql
BACKUP DATABASE DeclarationServiceDb 
TO DISK = 'C:\Backup\DeclarationServiceDb.bak';
```

2. **Примените миграции**:
```bash
dotnet ef database update
```

3. **Обновите UserId в существующих декларациях** (если нужно):
```sql
-- Пример: назначить все декларации первому пользователю
UPDATE Declarations 
SET UserId = (SELECT TOP 1 Id FROM Users)
WHERE UserId = '00000000-0000-0000-0000-000000000000';
```

## Устранение проблем

### Ошибка: "Cannot create database"
**Решение**: Убедитесь, что SQL Server запущен и доступен.

### Ошибка: "Foreign key constraint failed"
**Решение**: Убедитесь, что таблица Users создана перед Declarations.

### Ошибка: "Index already exists"
**Решение**: Миграция уже применена. Проверьте текущее состояние БД.

### Ошибка подключения
**Решение**: Проверьте строку подключения в `appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DeclarationServiceDb;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

## Дополнительная информация

Подробная схема БД: см. [DATABASE_SCHEMA.md](./DATABASE_SCHEMA.md)

