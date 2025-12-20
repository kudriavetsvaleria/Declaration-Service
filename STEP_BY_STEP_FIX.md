# Пошаговое исправление проблемы с регистрацией

## Проблема
Таблицы не созданы в базе данных, поэтому регистрация не работает.

## Решение (выполните по порядку)

### ШАГ 1: Откройте SQL Server Management Studio

1. Запустите **SQL Server Management Studio (SSMS)**
2. Подключитесь к серверу: `(localdb)\MSSQLLocalDB`
3. В Object Explorer найдите базу данных **DeclarationServiceDb**
4. Если базы нет - создайте её:
   ```sql
   CREATE DATABASE DeclarationServiceDb;
   GO
   USE DeclarationServiceDb;
   GO
   ```

### ШАГ 2: Выполните диагностический скрипт

1. В SSMS нажмите **File → Open → File** (или Ctrl+O)
2. Откройте файл:
   ```
   Declaration-Service-Backend/DeclarationService.Infrastructure/Persistence/Scripts/CheckAndFixDatabase.sql
   ```
3. Убедитесь, что в верхнем выпадающем списке выбрана база **DeclarationServiceDb**
4. Нажмите **F5** или кнопку **Execute**

### ШАГ 3: Проверьте результат

После выполнения скрипта вы должны увидеть в Messages:
```
✓ Таблица Countries создана
✓ Таблица Countries заполнена
✓ Таблица Users готова
✓ Связь FK_Users_Countries создана
...
ГОТОВО! База данных настроена.
```

### ШАГ 4: Обновите список таблиц

1. В Object Explorer найдите папку **Tables** под базой DeclarationServiceDb
2. **Правый клик** → **Refresh**
3. Вы должны увидеть:
   - ✅ Countries
   - ✅ Users
   - ✅ TaxDeclarations
   - ✅ TaxCalculations
   - ✅ LanguagePreferences
   - ✅ TaxRates

### ШАГ 5: Проверьте структуру таблицы Users

Выполните в новом окне запроса:
```sql
USE DeclarationServiceDb;
SELECT COLUMN_NAME, DATA_TYPE 
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'Users'
ORDER BY ORDINAL_POSITION;
```

**Важно:** Должно быть поле **UserId** (не Id). Если видите **Id**, выполните:
```sql
EXEC sp_rename 'Users.Id', 'UserId', 'COLUMN';
```

### ШАГ 6: Проверьте, что Countries заполнена

```sql
SELECT * FROM Countries;
```

Должны быть минимум 3 записи: PL, DE, UA.

### ШАГ 7: Запустите бэкенд

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet run
```

Должно запуститься без ошибок.

### ШАГ 8: Попробуйте зарегистрироваться

1. Откройте фронтенд
2. Перейдите на `/register`
3. Заполните форму:
   - Имя: Тест
   - Фамилия: Тест
   - Email: test@test.com
   - Пароль: test123
4. Нажмите "Зареєструватися"

### ШАГ 9: Проверьте, что пользователь создан

В SQL выполните:
```sql
SELECT UserId, Email, FirstName, LastName, CountryCode, RegistrationDate 
FROM Users;
```

Если видите вашего пользователя - **всё работает!** ✅

## Если регистрация всё ещё не работает

### Проверка 1: Ошибка в консоли браузера

1. Откройте DevTools (F12)
2. Вкладка **Console**
3. Попробуйте зарегистрироваться
4. Посмотрите ошибки

### Проверка 2: Ошибка в консоли бэкенда

Посмотрите в консоль, где запущен `dotnet run`. Должны быть сообщения об ошибках.

### Проверка 3: Проверьте подключение к БД

В консоли бэкенда не должно быть ошибок типа:
- "Cannot open database"
- "Login failed"
- "Invalid object name 'Users'"

### Проверка 4: Проверьте, что таблица Users имеет правильную структуру

```sql
-- Проверка всех полей
SELECT 
    COLUMN_NAME,
    DATA_TYPE,
    IS_NULLABLE,
    COLUMN_DEFAULT
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'Users'
ORDER BY ORDINAL_POSITION;
```

Должны быть все поля из списка выше.

## Быстрый тест

Выполните этот запрос для полной проверки:
```sql
USE DeclarationServiceDb;

-- 1. Проверка таблиц
SELECT 'Таблицы:' as CheckType, COUNT(*) as Count
FROM sys.tables 
WHERE name IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates')

UNION ALL

-- 2. Проверка Countries
SELECT 'Countries (данные)', COUNT(*) 
FROM Countries

UNION ALL

-- 3. Проверка Users
SELECT 'Users (структура)', COUNT(*) 
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'Users' AND COLUMN_NAME IN ('UserId', 'Email', 'PasswordHash', 'CountryCode', 'RegistrationDate');
```

Все три запроса должны вернуть положительные числа.

## Если ничего не помогает

1. **Удалите и пересоздайте базу данных:**
```sql
USE master;
DROP DATABASE DeclarationServiceDb;
CREATE DATABASE DeclarationServiceDb;
USE DeclarationServiceDb;
-- Затем выполните CheckAndFixDatabase.sql
```

2. **Проверьте строку подключения** в `appsettings.json`

3. **Перезапустите SQL Server LocalDB:**
```bash
sqllocaldb stop MSSQLLocalDB
sqllocaldb start MSSQLLocalDB
```

