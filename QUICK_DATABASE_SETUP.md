# Быстрая настройка новой структуры базы данных

## Проблема

Новые таблицы не видны в базе данных, потому что миграция еще не применена.

## Решение: Выполните SQL скрипт вручную

### Шаг 1: Откройте SQL Server Management Studio

1. Подключитесь к `(localdb)\MSSQLLocalDB`
2. Выберите базу данных `DeclarationServiceDb`

### Шаг 2: Выполните SQL скрипт

Откройте файл:
```
Declaration-Service-Backend/DeclarationService.Infrastructure/Persistence/Scripts/CreateNewDatabaseStructure.sql
```

И выполните его (F5 или кнопка Execute).

### Шаг 3: Проверка

После выполнения скрипта вы должны увидеть следующие таблицы:

1. ✅ **Countries** - страны
2. ✅ **Users** - пользователи (обновленная структура)
3. ✅ **TaxDeclarations** - налоговые декларации
4. ✅ **TaxCalculations** - налоговые расчёты
5. ✅ **LanguagePreferences** - языковые настройки
6. ✅ **TaxRates** - налоговые ставки

### Что делает скрипт:

- Создает все новые таблицы
- Обновляет существующую таблицу Users (добавляет новые поля)
- Создает все связи между таблицами
- Создает все индексы
- Заполняет таблицу Countries примерами данных

### Важно:

- Скрипт безопасен для существующих данных
- Если таблица уже существует, скрипт только добавит недостающие поля
- Старая таблица `Declarations` останется (можно удалить вручную позже)

## Альтернативный способ: Через Entity Framework

Если хотите использовать миграции EF Core:

1. Сначала исправьте все ошибки компиляции
2. Затем выполните:
```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet ef migrations add NewDatabaseStructure --project ../DeclarationService.Infrastructure
dotnet ef database update --project ../DeclarationService.Infrastructure
```

Но сейчас проще использовать SQL скрипт напрямую.

