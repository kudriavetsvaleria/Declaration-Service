# Схема базы данных Declaration Service

## Обзор

База данных состоит из двух основных таблиц:
- **Users** - пользователи системы
- **Declarations** - налоговые декларации

## Таблица Users

### Структура

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `Id` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор пользователя |
| `Email` | `nvarchar(255)` | UNIQUE, NOT NULL | Email адрес (используется для входа) |
| `FirstName` | `nvarchar(100)` | NOT NULL | Имя пользователя |
| `LastName` | `nvarchar(100)` | NOT NULL | Фамилия пользователя |
| `PasswordHash` | `nvarchar(500)` | NOT NULL | Хеш пароля (PBKDF2, формат: `salt:hash`) |
| `Role` | `nvarchar(20)` | NOT NULL, DEFAULT 'User' | Роль (User/Admin) |
| `CreatedAtUtc` | `datetime2` | NOT NULL, DEFAULT GETUTCDATE() | Дата создания аккаунта |
| `LastLoginAtUtc` | `datetime2` | NULL | Дата последнего входа |
| `IsActive` | `bit` | NOT NULL, DEFAULT 1 | Активен ли аккаунт |
| `EmailConfirmed` | `bit` | NOT NULL, DEFAULT 0 | Подтвержден ли email |

### Индексы

1. **IX_Users_Email** (UNIQUE) - для быстрого поиска по email
2. **IX_Users_Role** - для фильтрации по ролям
3. **IX_Users_IsActive** - для фильтрации активных пользователей

### Безопасность паролей

Пароли хешируются с использованием **PBKDF2** (RFC 2898):
- Алгоритм: SHA-256
- Итерации: 100,000 (рекомендовано OWASP)
- Размер соли: 16 байт (128 бит)
- Размер хеша: 32 байта (256 бит)
- Формат хранения: `Base64(salt):Base64(hash)`

Пример: `dGVzdHNhbHQ=:dGVzdGhhc2g=`

## Таблица Declarations

### Структура

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `Id` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор декларации |
| `UserId` | `uniqueidentifier` | FK → Users.Id, NOT NULL, CASCADE DELETE | Владелец декларации |
| `TaxYear` | `int` | NOT NULL | Податковый год |
| `CountryCode` | `nvarchar(2)` | NOT NULL | Код страны (ISO 3166-1 alpha-2) |
| `Status` | `nvarchar(32)` | NOT NULL, DEFAULT 'Draft' | Статус (Draft/InProgress/Completed/Submitted) |
| `CreatedAtUtc` | `datetime2` | NOT NULL, DEFAULT GETUTCDATE() | Дата создания |
| `UpdatedAtUtc` | `datetime2` | NULL | Дата последнего обновления |
| `SubmittedAtUtc` | `datetime2` | NULL | Дата отправки |

### Индексы

1. **IX_Declarations_UserId** - для быстрого поиска деклараций пользователя
2. **IX_Declarations_UserId_Status** (составной) - для фильтрации по пользователю и статусу
3. **IX_Declarations_TaxYear** - для поиска по году
4. **IX_Declarations_CreatedAtUtc** - для сортировки по дате создания

### Внешние ключи

- **FK_Declarations_Users**: `UserId` → `Users.Id`
  - Тип: CASCADE DELETE (при удалении пользователя удаляются все его декларации)
  - Это обеспечивает целостность данных

## Диаграмма связей

```
┌─────────────┐
│    Users    │
├─────────────┤
│ Id (PK)     │◄──────┐
│ Email (UK)  │       │
│ FirstName   │       │
│ LastName    │       │
│ PasswordHash│       │
│ Role        │       │
│ CreatedAtUtc│       │
│ LastLogin...│       │
│ IsActive    │       │
│ EmailConf...│       │
└─────────────┘       │
                      │
                      │ FK_Declarations_Users
                      │ (CASCADE DELETE)
                      │
┌─────────────┐       │
│Declarations │       │
├─────────────┤       │
│ Id (PK)     │       │
│ UserId (FK) ├───────┘
│ TaxYear     │
│ CountryCode │
│ Status      │
│ CreatedAtUtc│
│ UpdatedAtUtc│
│ Submitted...│
└─────────────┘
```

## Статусы деклараций

| Статус | Описание |
|--------|----------|
| `Draft` | Черновик (можно редактировать) |
| `InProgress` | В процессе заполнения |
| `Completed` | Завершена (можно отправить) |
| `Submitted` | Отправлена (нельзя редактировать) |

## Роли пользователей

| Роль | Описание | Права доступа |
|------|----------|--------------|
| `User` | Обычный пользователь | Доступ только к своим декларациям |
| `Admin` | Администратор | Доступ ко всем декларациям, управление пользователями |

## Миграции

### Применение миграций

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet ef database update --project ../DeclarationService.Infrastructure
```

### Создание новой миграции

```bash
dotnet ef migrations add MigrationName --project ../DeclarationService.Infrastructure --startup-project DeclarationService.Api
```

## Безопасность

1. **Пароли**: Хешируются PBKDF2 с 100,000 итерациями
2. **Соль**: Уникальная для каждого пароля (защита от rainbow tables)
3. **Внешние ключи**: CASCADE DELETE предотвращает "осиротевшие" записи
4. **Индексы**: Оптимизируют запросы и обеспечивают уникальность
5. **Валидация**: На уровне приложения и БД (ограничения длины, NOT NULL)

## Производительность

- Все часто используемые поля проиндексированы
- Составной индекс на `(UserId, Status)` для быстрой фильтрации
- Индексы на датах для сортировки
- Уникальный индекс на Email для быстрого поиска пользователя

## Рекомендации

1. Регулярно делайте резервные копии базы данных
2. Мониторьте производительность индексов
3. Рассмотрите добавление таблицы `AuditLog` для отслеживания изменений
4. Для продакшена используйте более длинный JWT secret key
5. Регулярно обновляйте пароли пользователей (политика истечения)

