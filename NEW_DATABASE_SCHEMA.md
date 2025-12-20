# Новая структура базы данных Declaration Service

## Обзор

База данных состоит из 6 основных таблиц:
- **Users** - пользователи системы
- **Countries** - страны, для которых можно подать декларацию
- **TaxDeclarations** - поданные налоговые декларации
- **TaxCalculations** - промежуточные расчёты по налогам
- **LanguagePreferences** - языковые настройки пользователей
- **TaxRates** - налоговые ставки для каждой страны

## Таблицы и связи

### 1. Таблица Countries

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `CountryId` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор страны |
| `CountryName` | `nvarchar(200)` | NOT NULL | Название страны |
| `CountryCode` | `nvarchar(2)` | UNIQUE, NOT NULL | Код страны (ISO 3166-1 alpha-2) |
| `Currency` | `nvarchar(10)` | NOT NULL | Валюта (PLN, EUR, USD) |
| `TaxSystemType` | `nvarchar(100)` | NOT NULL | Тип налогообложения |
| `IncomeTaxRates` | `decimal(5,2)` | NULL | Базовая ставка налога |

**Индексы:**
- `IX_Countries_CountryCode` (UNIQUE)

### 2. Таблица Users

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `UserId` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор пользователя |
| `FirstName` | `nvarchar(100)` | NOT NULL | Имя пользователя |
| `LastName` | `nvarchar(100)` | NOT NULL | Фамилия пользователя |
| `Email` | `nvarchar(255)` | UNIQUE, NOT NULL | Email адрес |
| `PasswordHash` | `nvarchar(500)` | NOT NULL | Хеш пароля (PBKDF2) |
| `CountryCode` | `nvarchar(2)` | FK → Countries.CountryCode, NOT NULL | Код страны проживания |
| `DateOfBirth` | `datetime2` | NULL | Дата рождения |
| `RegistrationDate` | `datetime2` | NOT NULL, DEFAULT GETUTCDATE() | Дата регистрации |
| `Role` | `nvarchar(20)` | NOT NULL, DEFAULT 'User' | Роль (User/Admin) |
| `LastLoginAtUtc` | `datetime2` | NULL | Дата последнего входа |
| `IsActive` | `bit` | NOT NULL, DEFAULT 1 | Активен ли аккаунт |
| `EmailConfirmed` | `bit` | NOT NULL, DEFAULT 0 | Подтвержден ли email |

**Связи:**
- `FK_Users_Countries`: `CountryCode` → `Countries.CountryCode` (RESTRICT DELETE)

**Индексы:**
- `IX_Users_Email` (UNIQUE)
- `IX_Users_CountryCode`
- `IX_Users_Role`
- `IX_Users_IsActive`

### 3. Таблица TaxDeclarations

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `DeclarationId` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор декларации |
| `UserId` | `uniqueidentifier` | FK → Users.UserId, NOT NULL | Владелец декларации |
| `CountryId` | `uniqueidentifier` | FK → Countries.CountryId, NOT NULL | Страна декларации |
| `Income` | `decimal(18,2)` | NOT NULL | Годовой доход |
| `TaxAmount` | `decimal(18,2)` | NOT NULL | Сумма налога |
| `EffectiveRate` | `decimal(5,2)` | NOT NULL | Эффективная ставка налога |
| `SubmissionDate` | `datetime2` | NOT NULL, DEFAULT GETUTCDATE() | Дата подачи декларации |
| `Status` | `nvarchar(50)` | NOT NULL, DEFAULT 'Не подана' | Статус (Подана/Не подана) |

**Связи:**
- `FK_TaxDeclarations_Users`: `UserId` → `Users.UserId` (CASCADE DELETE)
- `FK_TaxDeclarations_Countries`: `CountryId` → `Countries.CountryId` (RESTRICT DELETE)

**Индексы:**
- `IX_TaxDeclarations_UserId`
- `IX_TaxDeclarations_CountryId`
- `IX_TaxDeclarations_Status`
- `IX_TaxDeclarations_SubmissionDate`

### 4. Таблица TaxCalculations

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `CalculationId` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор расчёта |
| `UserId` | `uniqueidentifier` | FK → Users.UserId, NOT NULL | Пользователь |
| `CountryId` | `uniqueidentifier` | FK → Countries.CountryId, NOT NULL | Страна расчёта |
| `DeclarationId` | `uniqueidentifier` | FK → TaxDeclarations.DeclarationId, NULL | Связанная декларация |
| `Income` | `decimal(18,2)` | NOT NULL | Доход |
| `TaxAmount` | `decimal(18,2)` | NOT NULL | Сумма налога |
| `EffectiveRate` | `decimal(5,2)` | NOT NULL | Ставка налога |
| `CalculationDate` | `datetime2` | NOT NULL, DEFAULT GETUTCDATE() | Дата расчёта |
| `TaxYear` | `int` | NOT NULL | Налоговый год |

**Связи:**
- `FK_TaxCalculations_Users`: `UserId` → `Users.UserId` (CASCADE DELETE)
- `FK_TaxCalculations_Countries`: `CountryId` → `Countries.CountryId` (RESTRICT DELETE)
- `FK_TaxCalculations_TaxDeclarations`: `DeclarationId` → `TaxDeclarations.DeclarationId` (SET NULL)

**Индексы:**
- `IX_TaxCalculations_UserId`
- `IX_TaxCalculations_CountryId`
- `IX_TaxCalculations_DeclarationId`
- `IX_TaxCalculations_TaxYear`
- `IX_TaxCalculations_CalculationDate`

### 5. Таблица LanguagePreferences

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `LanguageId` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор языка |
| `UserId` | `uniqueidentifier` | FK → Users.UserId, NOT NULL | Пользователь |
| `LanguageCode` | `nvarchar(10)` | NOT NULL | Код языка (en, uk, pl) |
| `IsDefault` | `bit` | NOT NULL, DEFAULT 0 | Язык по умолчанию |

**Связи:**
- `FK_LanguagePreferences_Users`: `UserId` → `Users.UserId` (CASCADE DELETE)

**Индексы:**
- `IX_LanguagePreferences_UserId`
- `IX_LanguagePreferences_UserId_IsDefault` (составной)

### 6. Таблица TaxRates

| Поле | Тип | Ограничения | Описание |
|------|-----|-------------|----------|
| `TaxRateId` | `uniqueidentifier` | PK, NOT NULL | Уникальный идентификатор ставки |
| `CountryId` | `uniqueidentifier` | FK → Countries.CountryId, NOT NULL | Страна |
| `Rate` | `decimal(5,2)` | NOT NULL | Ставка налога |
| `TaxYear` | `int` | NOT NULL | Год налоговой ставки |
| `TaxBracket` | `nvarchar(200)` | NOT NULL | Налоговый диапазон |

**Связи:**
- `FK_TaxRates_Countries`: `CountryId` → `Countries.CountryId` (CASCADE DELETE)

**Индексы:**
- `IX_TaxRates_CountryId`
- `IX_TaxRates_CountryId_TaxYear` (составной)

## Диаграмма связей

```
┌─────────────┐
│  Countries  │
├─────────────┤
│ CountryId(PK)│
│ CountryCode(UK)│
└──────┬──────┘
       │
       │ FK_Users_Countries (CountryCode)
       │
┌──────▼──────┐
│    Users    │
├─────────────┤
│ UserId (PK) │◄──────┐
│ CountryCode │       │
└──────┬──────┘       │
       │              │
       │              │ FK_TaxDeclarations_Users
       │              │ FK_TaxCalculations_Users
       │              │ FK_LanguagePreferences_Users
       │              │
┌──────▼──────────────┴──────┐
│   TaxDeclarations          │
├────────────────────────────┤
│ DeclarationId (PK)         │
│ UserId (FK)                │
│ CountryId (FK) ──┐         │
└──────────────────┼─────────┘
                   │
                   │ FK_TaxCalculations_TaxDeclarations
                   │
┌──────────────────▼─────────┐
│   TaxCalculations          │
├────────────────────────────┤
│ CalculationId (PK)         │
│ UserId (FK)                │
│ CountryId (FK)             │
│ DeclarationId (FK) ──┐     │
└──────────────────────┼─────┘
                       │
                       │ (SET NULL)
                       │
┌──────────────────────▼─────┐
│  LanguagePreferences        │
├─────────────────────────────┤
│ LanguageId (PK)             │
│ UserId (FK)                 │
└─────────────────────────────┘

┌─────────────┐
│  Countries  │
└──────┬──────┘
       │
       │ FK_TaxRates_Countries
       │
┌──────▼──────┐
│  TaxRates   │
├─────────────┤
│ TaxRateId(PK)│
│ CountryId(FK)│
└─────────────┘
```

## Типы связей

1. **User → Country**: Многие к одному (через CountryCode)
2. **User → TaxDeclaration**: Один ко многим (CASCADE DELETE)
3. **User → TaxCalculation**: Один ко многим (CASCADE DELETE)
4. **User → LanguagePreference**: Один ко многим (CASCADE DELETE)
5. **Country → TaxDeclaration**: Один ко многим (RESTRICT DELETE)
6. **Country → TaxCalculation**: Один ко многим (RESTRICT DELETE)
7. **Country → TaxRate**: Один ко многим (CASCADE DELETE)
8. **TaxDeclaration → TaxCalculation**: Один ко многим (SET NULL)

## Применение миграций

### Создание новой миграции

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet ef migrations add NewDatabaseStructure --project ../DeclarationService.Infrastructure
```

### Применение миграций

```bash
dotnet ef database update --project ../DeclarationService.Infrastructure
```

### Откат миграции

```bash
dotnet ef database update PreviousMigrationName --project ../DeclarationService.Infrastructure
```

## Важные замечания

1. **Связь User → Country** использует `CountryCode` (строка), а не `CountryId` (Guid)
2. **CASCADE DELETE** применяется для зависимых данных (при удалении пользователя удаляются его декларации, расчёты и языковые настройки)
3. **RESTRICT DELETE** применяется для стран (нельзя удалить страну, если есть связанные декларации или расчёты)
4. **SET NULL** применяется для связи TaxCalculation → TaxDeclaration (при удалении декларации расчёты остаются, но связь обнуляется)

