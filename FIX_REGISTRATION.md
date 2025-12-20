# Исправление проблемы с регистрацией

## Проблема
- Таблицы не созданы в базе данных
- Регистрация не работает
- Данные не сохраняются

## Решение: Пошаговая инструкция

### Шаг 1: Создайте таблицы в базе данных

1. **Откройте SQL Server Management Studio**
2. **Подключитесь** к `(localdb)\MSSQLLocalDB`
3. **Выберите базу данных** `DeclarationServiceDb` (или создайте её, если нет)
4. **Откройте файл**:
   ```
   Declaration-Service-Backend/DeclarationService.Infrastructure/Persistence/Scripts/SimpleCreateTables.sql
   ```
5. **Выполните скрипт** (нажмите F5 или кнопку Execute)

### Шаг 2: Проверьте, что таблицы созданы

После выполнения скрипта:
1. В Object Explorer обновите список (правый клик на "Tables" → Refresh)
2. Вы должны увидеть следующие таблицы:
   - ✅ **Countries**
   - ✅ **Users**
   - ✅ **TaxDeclarations**
   - ✅ **TaxCalculations**
   - ✅ **LanguagePreferences**
   - ✅ **TaxRates**

### Шаг 3: Проверьте, что таблица Countries заполнена

Выполните в SQL:
```sql
SELECT * FROM Countries;
```

Должны быть записи для PL, DE, UA.

### Шаг 4: Проверьте структуру таблицы Users

Выполните:
```sql
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE 
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'Users'
ORDER BY ORDINAL_POSITION;
```

Должны быть поля:
- UserId (или Id, если еще не переименовано)
- FirstName
- LastName
- Email
- PasswordHash
- CountryCode
- DateOfBirth
- RegistrationDate
- Role
- LastLoginAtUtc
- IsActive
- EmailConfirmed

### Шаг 5: Запустите бэкенд

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet run
```

### Шаг 6: Попробуйте зарегистрироваться

1. Откройте фронтенд
2. Перейдите на страницу регистрации
3. Заполните форму
4. Нажмите "Зареєструватися"

### Шаг 7: Проверьте, что пользователь создан

Выполните в SQL:
```sql
SELECT UserId, Email, FirstName, LastName, CountryCode, RegistrationDate 
FROM Users;
```

Если пользователь появился - регистрация работает!

## Если проблема сохраняется

### Проверка 1: Таблица Users существует?

```sql
SELECT * FROM sys.tables WHERE name = 'Users';
```

Если нет - выполните скрипт еще раз.

### Проверка 2: Поле UserId или Id?

Если в таблице Users поле называется `Id`, а не `UserId`, нужно обновить код или переименовать поле:

```sql
-- Переименовать Id в UserId
EXEC sp_rename 'Users.Id', 'UserId', 'COLUMN';
```

### Проверка 3: Проверьте логи бэкенда

При запуске бэкенда должны быть сообщения:
- "Database migrations applied successfully" (если включено авто-применение)
- Или ошибки подключения к БД

### Проверка 4: Проверьте строку подключения

В файле `appsettings.json` должна быть правильная строка:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DeclarationServiceDb;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

## Быстрая проверка всех таблиц

Выполните этот запрос:
```sql
SELECT 
    t.name AS TableName,
    COUNT(c.column_id) AS ColumnCount
FROM sys.tables t
LEFT JOIN sys.columns c ON t.object_id = c.object_id
WHERE t.name IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates')
GROUP BY t.name
ORDER BY t.name;
```

Должно вернуть 6 строк (по одной для каждой таблицы).

## Если ничего не помогает

1. Удалите базу данных и создайте заново:
```sql
USE master;
DROP DATABASE IF EXISTS DeclarationServiceDb;
CREATE DATABASE DeclarationServiceDb;
USE DeclarationServiceDb;
-- Затем выполните SimpleCreateTables.sql
```

2. Проверьте, что SQL Server LocalDB запущен:
```bash
sqllocaldb info MSSQLLocalDB
```

3. Перезапустите бэкенд после создания таблиц

