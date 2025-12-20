# Архитектура проекта Declaration-Service

## Обзор

Проект Declaration-Service представляет собой систему для заполнения налоговых деклараций для граждан Украины, работающих в странах ЕС. Проект состоит из двух основных компонентов: фронтенда (React + TypeScript) и бекенда (ASP.NET Core).

## Структура бекенда

### Слои архитектуры

Проект следует принципам Clean Architecture с разделением на следующие слои:

#### 1. **Domain** (Доменный слой)
- **Назначение**: Содержит бизнес-сущности и доменную логику
- **Содержимое**:
  - `Entities/` - доменные сущности (Declaration, User, DeclarationStatus)
  - Бизнес-правила и валидация на уровне домена
- **Зависимости**: Нет внешних зависимостей

#### 2. **Application** (Слой приложения)
- **Назначение**: Бизнес-логика и use cases
- **Содержимое**:
  - `Services/` - сервисы приложения (IDeclarationService, DeclarationService)
  - `Abstractions/` - интерфейсы для репозиториев и сервисов
  - `Declarations/` - DTOs и запросы (DeclarationDto, CreateDeclarationRequest, UpdateDeclarationRequest)
- **Зависимости**: Domain

#### 3. **Infrastructure** (Слой инфраструктуры)
- **Назначение**: Реализация доступа к данным и внешним сервисам
- **Содержимое**:
  - `Persistence/` - Entity Framework контекст, репозитории, миграции
  - `Persistence/Entities/` - сущности для базы данных
  - `Persistence/Repositories/` - реализации репозиториев
- **Зависимости**: Domain, Application

#### 4. **Api** (Слой API)
- **Назначение**: Точка входа, контроллеры, middleware
- **Содержимое**:
  - `Controllers/` - API контроллеры
  - `Contracts/` - контракты API (запросы/ответы)
  - `Middleware/` - middleware для обработки ошибок
- **Зависимости**: Application, Infrastructure

### Поток данных

```
API Controller → Application Service → Repository → Database
     ↓              ↓                    ↓
  DTO/Contract   Domain Entity      Entity Framework
```

## Структура фронтенда

### Организация кода

```
src/
├── api/              # API клиент и типы
│   ├── http.ts       # Базовый HTTP клиент с обработкой ошибок
│   └── declarations.ts # API методы для деклараций
├── components/       # Переиспользуемые компоненты
│   └── FormField.tsx # Компонент поля формы с валидацией
├── pages/           # Страницы приложения
│   ├── DashboardPage.tsx
│   └── DeclarationPage.tsx
├── utils/           # Утилиты
│   └── validation.ts # Валидация форм
└── App.tsx          # Главный компонент с роутингом
```

### API взаимодействие

- Базовый URL настраивается через переменную окружения `VITE_API_BASE_URL`
- Все запросы проходят через централизованный `api()` метод
- Ошибки обрабатываются через `ApiException` класс
- Типизация через TypeScript интерфейсы

## Основные компоненты

### Declaration (Декларация)

**Domain модель:**
- `Id` (Guid) - уникальный идентификатор
- `TaxYear` (int) - налоговый год
- `CountryCode` (string) - код страны (2 буквы)
- `Status` (DeclarationStatus enum) - статус декларации
- `CreatedAtUtc` (DateTime) - дата создания

**Статусы:**
- `Draft` - черновик
- `InProgress` - в процессе заполнения
- `Completed` - завершена
- `Submitted` - отправлена

### API Endpoints

#### Декларации

- `POST /api/v1/declarations` - создание новой декларации
- `GET /api/v1/declarations` - список всех деклараций
- `GET /api/v1/declarations/{id}` - получение декларации по ID
- `PUT /api/v1/declarations/{id}` - обновление декларации
- `POST /api/v1/declarations/{id}/submit` - отправка декларации

## Обработка ошибок

### Бекенд

- **GlobalExceptionHandlerMiddleware** - централизованная обработка исключений
- Возвращает JSON с полем `error` и соответствующим HTTP статусом
- Логирование всех исключений

### Фронтенд

- **ApiException** - класс для обработки ошибок API
- Отображение ошибок пользователю в понятном формате
- Валидация форм на клиенте перед отправкой

## Валидация

### Бекенд

- Валидация на уровне Application Service
- Проверка бизнес-правил (например, нельзя обновлять завершенные декларации)

### Фронтенд

- Валидация форм через `validation.ts`
- Проверка кода страны (2 латинские буквы)
- Проверка налогового года (2000-2100)

## База данных

- **SQL Server** через Entity Framework Core
- Миграции для управления схемой БД
- Connection string в `appsettings.json`

## CORS

Настроен для работы с фронтендом на `http://localhost:5173` (Vite dev server)

## Разработка

### Запуск бекенда

```bash
cd Declaration-Service-Backend/DeclarationService.Api
dotnet run
```

API будет доступен на `http://localhost:5069`

### Запуск фронтенда

```bash
cd Declaration-Service-Frontend
npm install
npm run dev
```

Фронтенд будет доступен на `http://localhost:5173`

## Планы развития

1. **Авторизация и аутентификация**
   - JWT токены
   - Регистрация и вход пользователей
   - Защита эндпоинтов

2. **Расширение модели декларации**
   - Дополнительные поля для налоговых данных
   - Поддержка разных типов деклараций

3. **Пагинация и фильтрация**
   - Пагинация списка деклараций
   - Фильтрация по статусу, году, стране

4. **Тестирование**
   - Unit тесты для сервисов
   - Integration тесты для API
   - E2E тесты для фронтенда

5. **Документация API**
   - Swagger/OpenAPI документация
   - Примеры запросов

