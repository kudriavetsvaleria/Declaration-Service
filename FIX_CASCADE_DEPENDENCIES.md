# Исправление циклических зависимостей и каскадных операций

## Проблема

При создании таблиц возникали ошибки из-за циклических зависимостей между `TaxCalculations` и `TaxDeclarations`, вызванные каскадными операциями (CASCADE DELETE).

## Решение

Все каскадные операции (CASCADE DELETE) заменены на `NO ACTION` (RESTRICT), что предотвращает циклические зависимости и обеспечивает целостность данных.

## Изменения в Entity Framework Core

### До исправления:
- `TaxDeclarations → Users`: CASCADE DELETE
- `TaxCalculations → Users`: CASCADE DELETE  
- `TaxCalculations → TaxDeclarations`: SET NULL
- `LanguagePreferences → Users`: CASCADE DELETE
- `TaxRates → Countries`: CASCADE DELETE

### После исправления:
- `TaxDeclarations → Users`: **NO ACTION** (RESTRICT)
- `TaxCalculations → Users`: **NO ACTION** (RESTRICT)
- `TaxCalculations → TaxDeclarations`: **NO ACTION** (RESTRICT)
- `LanguagePreferences → Users`: **NO ACTION** (RESTRICT)
- `TaxRates → Countries`: **NO ACTION** (RESTRICT)

## Что это означает

### NO ACTION (RESTRICT)
- **Нельзя удалить** родительскую запись, если есть связанные дочерние записи
- **Защищает** от случайного удаления данных
- **Предотвращает** циклические зависимости

### Примеры:

1. **Нельзя удалить пользователя**, если у него есть:
   - Декларации (TaxDeclarations)
   - Расчёты (TaxCalculations)
   - Языковые настройки (LanguagePreferences)

2. **Нельзя удалить декларацию**, если есть связанные расчёты (TaxCalculations)

3. **Нельзя удалить страну**, если есть:
   - Пользователи из этой страны
   - Декларации для этой страны
   - Расчёты для этой страны
   - Налоговые ставки для этой страны

## Как удалять данные

### Удаление пользователя:

```sql
-- Сначала удалите все связанные данные
DELETE FROM TaxCalculations WHERE UserId = @UserId;
DELETE FROM TaxDeclarations WHERE UserId = @UserId;
DELETE FROM LanguagePreferences WHERE UserId = @UserId;
-- Затем удалите пользователя
DELETE FROM Users WHERE UserId = @UserId;
```

### Удаление декларации:

```sql
-- Сначала удалите связанные расчёты
DELETE FROM TaxCalculations WHERE DeclarationId = @DeclarationId;
-- Затем удалите декларацию
DELETE FROM TaxDeclarations WHERE DeclarationId = @DeclarationId;
```

### Удаление страны:

```sql
-- Сначала удалите все связанные данные
DELETE FROM TaxRates WHERE CountryId = @CountryId;
DELETE FROM TaxCalculations WHERE CountryId = @CountryId;
DELETE FROM TaxDeclarations WHERE CountryId = @CountryId;
UPDATE Users SET CountryCode = 'PL' WHERE CountryCode = @CountryCode; -- Или удалите пользователей
-- Затем удалите страну
DELETE FROM Countries WHERE CountryId = @CountryId;
```

## Обновление SQL скриптов

Все SQL скрипты обновлены:
- ✅ `SimpleCreateTables.sql` - использует NO ACTION
- ✅ `CheckAndFixDatabase.sql` - использует NO ACTION

## Применение изменений

### Вариант 1: Удалить и пересоздать внешние ключи

```sql
USE DeclarationServiceDb;

-- Удаляем старые ключи
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxDeclarations_Users')
    ALTER TABLE TaxDeclarations DROP CONSTRAINT FK_TaxDeclarations_Users;

IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxCalculations_Users')
    ALTER TABLE TaxCalculations DROP CONSTRAINT FK_TaxCalculations_Users;

IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxCalculations_TaxDeclarations')
    ALTER TABLE TaxCalculations DROP CONSTRAINT FK_TaxCalculations_TaxDeclarations;

IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_LanguagePreferences_Users')
    ALTER TABLE LanguagePreferences DROP CONSTRAINT FK_LanguagePreferences_Users;

IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxRates_Countries')
    ALTER TABLE TaxRates DROP CONSTRAINT FK_TaxRates_Countries;

-- Создаём новые с NO ACTION
ALTER TABLE TaxDeclarations
ADD CONSTRAINT FK_TaxDeclarations_Users
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;

ALTER TABLE TaxCalculations
ADD CONSTRAINT FK_TaxCalculations_Users
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;

ALTER TABLE TaxCalculations
ADD CONSTRAINT FK_TaxCalculations_TaxDeclarations
    FOREIGN KEY (DeclarationId) REFERENCES TaxDeclarations(DeclarationId) ON DELETE NO ACTION;

ALTER TABLE LanguagePreferences
ADD CONSTRAINT FK_LanguagePreferences_Users
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;

ALTER TABLE TaxRates
ADD CONSTRAINT FK_TaxRates_Countries
    FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
```

### Вариант 2: Выполнить обновленный скрипт

Просто выполните обновленный `CheckAndFixDatabase.sql` - он автоматически исправит все связи.

## Проверка

После применения изменений проверьте:

```sql
SELECT 
    fk.name AS ForeignKeyName,
    OBJECT_NAME(fk.parent_object_id) AS TableName,
    OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable,
    CASE 
        WHEN fk.delete_referential_action = 0 THEN 'NO ACTION'
        WHEN fk.delete_referential_action = 1 THEN 'CASCADE'
        WHEN fk.delete_referential_action = 2 THEN 'SET NULL'
        WHEN fk.delete_referential_action = 3 THEN 'SET DEFAULT'
    END AS DeleteAction
FROM sys.foreign_keys fk
WHERE fk.name LIKE 'FK_%'
ORDER BY TableName;
```

Все `DeleteAction` должны быть `NO ACTION`.

## Преимущества

1. ✅ **Нет циклических зависимостей** - таблицы можно создавать в любом порядке
2. ✅ **Защита данных** - нельзя случайно удалить важные записи
3. ✅ **Явное управление** - нужно явно удалять связанные данные
4. ✅ **Целостность данных** - гарантируется, что не останется "осиротевших" записей

