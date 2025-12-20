# Инструкция по применению новой структуры базы данных

## Быстрый старт

### Шаг 1: Создание миграции

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet ef migrations add NewDatabaseStructure --project ../DeclarationService.Infrastructure
```

Эта команда создаст новую миграцию с полной структурой БД.

### Шаг 2: Применение миграции

```bash
dotnet ef database update --project ../DeclarationService.Infrastructure
```

### Шаг 3: Проверка

После применения миграции проверьте, что все таблицы созданы:

```sql
SELECT TABLE_NAME 
FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_SCHEMA = 'dbo' 
AND TABLE_NAME IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates');
```

## Структура таблиц

### Созданные таблицы:

1. **Countries** - страны
2. **Users** - пользователи (связь с Countries через CountryCode)
3. **TaxDeclarations** - налоговые декларации
4. **TaxCalculations** - налоговые расчёты
5. **LanguagePreferences** - языковые настройки
6. **TaxRates** - налоговые ставки

### Связи:

- `Users.CountryCode` → `Countries.CountryCode` (RESTRICT)
- `TaxDeclarations.UserId` → `Users.UserId` (CASCADE)
- `TaxDeclarations.CountryId` → `Countries.CountryId` (RESTRICT)
- `TaxCalculations.UserId` → `Users.UserId` (CASCADE)
- `TaxCalculations.CountryId` → `Countries.CountryId` (RESTRICT)
- `TaxCalculations.DeclarationId` → `TaxDeclarations.DeclarationId` (SET NULL)
- `LanguagePreferences.UserId` → `Users.UserId` (CASCADE)
- `TaxRates.CountryId` → `Countries.CountryId` (CASCADE)

## Важные изменения

### Изменения в User:

- `Id` переименован в `UserId`
- Добавлено поле `CountryCode` (FK к Countries)
- Добавлено поле `DateOfBirth`
- `CreatedAtUtc` переименован в `RegistrationDate`

### Новая таблица Countries:

- Содержит информацию о странах
- `CountryCode` является уникальным ключом (не PK, но UNIQUE)

### TaxDeclaration вместо Declaration:

- Переименована таблица
- Добавлены поля: `Income`, `TaxAmount`, `EffectiveRate`
- `Status` теперь строка ("Подана"/"Не подана")
- Связь с Country через `CountryId` (Guid)

### Новые таблицы:

- **TaxCalculations** - для хранения промежуточных расчётов
- **LanguagePreferences** - для языковых настроек
- **TaxRates** - для налоговых ставок по странам

## Миграция существующих данных

Если у вас уже есть данные в старой БД:

1. **Создайте резервную копию**:
```sql
BACKUP DATABASE DeclarationServiceDb TO DISK = 'C:\Backup\DeclarationServiceDb.bak';
```

2. **Примените миграцию**:
```bash
dotnet ef database update
```

3. **Заполните таблицу Countries** (если нужно):
```sql
INSERT INTO Countries (CountryId, CountryName, CountryCode, Currency, TaxSystemType, IncomeTaxRates)
VALUES 
    (NEWID(), 'Poland', 'PL', 'PLN', 'Progressive', 19.00),
    (NEWID(), 'Germany', 'DE', 'EUR', 'Progressive', 14.00),
    (NEWID(), 'Ukraine', 'UA', 'UAH', 'Flat', 18.00);
```

4. **Обновите User.CountryCode** (если нужно):
```sql
-- Пример: установить страну по умолчанию для пользователей без страны
UPDATE Users 
SET CountryCode = 'PL' 
WHERE CountryCode IS NULL OR CountryCode = '';
```

## Устранение проблем

### Ошибка: "Foreign key constraint failed"

**Причина**: Попытка создать связь с несуществующей страной.

**Решение**: Сначала заполните таблицу Countries.

### Ошибка: "Cannot drop table because it is referenced by a foreign key"

**Причина**: Старая структура БД конфликтует с новой.

**Решение**: 
1. Удалите старую миграцию
2. Создайте новую миграцию
3. Или удалите старую БД и создайте новую

### Ошибка: "Column 'Id' does not exist"

**Причина**: Старый код использует `Id` вместо `UserId`.

**Решение**: Обновите код, чтобы использовать новые имена полей.

## Проверка после миграции

Выполните следующие SQL запросы для проверки:

```sql
-- Проверка таблиц
SELECT COUNT(*) as TableCount
FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_SCHEMA = 'dbo' 
AND TABLE_NAME IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates');

-- Проверка внешних ключей
SELECT name, OBJECT_NAME(parent_object_id) as TableName
FROM sys.foreign_keys
WHERE name LIKE 'FK_%';

-- Проверка индексов
SELECT name, OBJECT_NAME(object_id) as TableName
FROM sys.indexes
WHERE name LIKE 'IX_%';
```

## Дополнительная информация

Подробная схема БД: см. [NEW_DATABASE_SCHEMA.md](./NEW_DATABASE_SCHEMA.md)

