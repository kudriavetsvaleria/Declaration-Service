# Исправление взаимодействия с базой данных

## Проблема
- Пользователи не сохраняются в БД при регистрации
- Авторизация не работает
- Нет уведомлений об успешной регистрации/входе

## Исправления

### 1. Исправлены ошибки в коде

✅ **AuthController.cs** - исправлено использование `user.Id` на `user.UserId`
✅ **UsersController.cs** - исправлено использование `user.Id` на `user.UserId` и `CreatedAtUtc` на `RegistrationDate`
✅ **EfUserRepository.cs** - добавлено обновление `user.UserId` после сохранения
✅ **AuthController.cs** - добавлена обработка ошибок БД (DbUpdateException)

### 2. Улучшена обработка ошибок

- Добавлена специальная обработка ошибок внешних ключей
- Улучшены сообщения об ошибках для пользователя
- Добавлено логирование ошибок в консоль

### 3. Уведомления

Уведомления уже реализованы в `AuthContext.tsx`:
- ✅ Успешная регистрация: "Реєстрацію виконано успішно"
- ✅ Успешный вход: "Вхід виконано успішно"
- ✅ Ошибки отображаются автоматически

## Что нужно сделать

### Шаг 1: Убедитесь, что таблицы созданы

Выполните SQL скрипт:
```
Declaration-Service-Backend/DeclarationService.Infrastructure/Persistence/Scripts/CheckAndFixDatabase.sql
```

Это создаст:
- ✅ Таблицу Countries (с данными PL, DE, UA)
- ✅ Таблицу Users (с полями UserId, CountryCode, RegistrationDate)
- ✅ Все остальные таблицы

### Шаг 2: Проверьте, что Countries заполнена

```sql
SELECT * FROM Countries;
```

Должны быть записи для PL, DE, UA.

### Шаг 3: Запустите бэкенд

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet run
```

### Шаг 4: Попробуйте зарегистрироваться

1. Откройте фронтенд
2. Перейдите на `/register`
3. Заполните форму
4. Нажмите "Зареєструватися"

**Ожидаемое поведение:**
- ✅ Появится уведомление "Реєстрацію виконано успішно" (справа сверху)
- ✅ Автоматический переход на `/dashboard`
- ✅ Пользователь будет сохранен в БД

### Шаг 5: Проверьте в БД

```sql
SELECT UserId, Email, FirstName, LastName, CountryCode, RegistrationDate 
FROM Users;
```

Должен появиться новый пользователь.

## Если проблема сохраняется

### Проверка 1: Ошибки в консоли браузера

1. Откройте DevTools (F12)
2. Вкладка **Console**
3. Попробуйте зарегистрироваться
4. Посмотрите ошибки

### Проверка 2: Ошибки в консоли бэкенда

Посмотрите в консоль, где запущен `dotnet run`. Должны быть сообщения об ошибках.

### Проверка 3: Проверьте строку подключения

В `appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DeclarationServiceDb;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

### Проверка 4: Проверьте, что Countries заполнена

```sql
SELECT COUNT(*) FROM Countries;
```

Должно быть минимум 3 записи.

### Проверка 5: Проверьте структуру Users

```sql
SELECT COLUMN_NAME 
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'Users';
```

Должны быть:
- UserId (не Id!)
- CountryCode
- RegistrationDate

## Типичные ошибки

### Ошибка: "Невірний код країни"

**Причина:** Таблица Countries не заполнена или нет записи с CountryCode = "PL"

**Решение:** Выполните скрипт `CheckAndFixDatabase.sql` - он автоматически заполнит Countries

### Ошибка: "Cannot insert the value NULL into column 'UserId'"

**Причина:** Поле UserId не генерируется автоматически

**Решение:** Убедитесь, что в таблице Users поле UserId имеет DEFAULT NEWID()

### Ошибка: "Invalid column name 'Id'"

**Причина:** В коде используется старое имя поля `Id` вместо `UserId`

**Решение:** Уже исправлено в коде, перезапустите бэкенд

## Проверка работы

После исправлений:

1. ✅ Регистрация сохраняет пользователя в БД
2. ✅ Авторизация работает
3. ✅ Уведомления показываются
4. ✅ Пользователь автоматически входит после регистрации

