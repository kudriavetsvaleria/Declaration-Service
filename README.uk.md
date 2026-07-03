<div align="right">

[EN](./README.md) | [UA](./README.uk.md)

</div>

# Declaration Service — Backend

REST API для помічника з податкових декларацій, що допомагає українцям у країнах ЄС
визначити податкове резидентство, обов'язок подавати декларацію та підготувати її чернетку.

Створено на **.NET 8** та **ASP.NET Core** за принципами **Clean Architecture**.

> Репозиторій фронтенду: [Declaration-Service-Frontend](https://github.com/kudriavetsvaleria/Declaration-Service-Frontend)

![Swagger API](./assets/swagger.png)

---

## ✨ Можливості

- **Податковий рушій** для шести країн — Болгарія, Польща, Німеччина, Франція, Іспанія, Україна
- **JWT-автентифікація** з ротацією refresh-токена (HttpOnly cookie) та Google OAuth
- **CRUD декларацій** зі збереженням прогресу майстра у вигляді JSON-знімка
- **Актуальні курси валют** (Frankfurter + НБУ) з кешуванням у пам'яті
- **Безпека** — rate limiting, CORS, middleware безпекових заголовків, хешування BCrypt
- **Спостережуваність** — health/liveness проби та метрики Prometheus
- **Docker** — одна команда піднімає PostgreSQL та API

---

## 🏗️ Архітектура

Clean Architecture, чотири проєкти плюс тести:

```
DeclarationService.Api/             # HTTP-шар — контролери, middleware, DI
DeclarationService.Application/     # Бізнес-логіка — сервіси, DTO, податкові калькулятори
DeclarationService.Domain/          # Доменні сутності та податкові типи
DeclarationService.Infrastructure/  # EF Core, репозиторії, сервіс курсів валют
DeclarationService.Tests/           # xUnit-тести (калькулятори + безпека)
```

Кожен калькулятор країни — це stateless-стратегія, що реалізує `ICountryTaxCalculator`,
тож додавання нової країни зводиться до реалізації інтерфейсу та реєстрації в DI.

---

## 🛠️ Стек технологій

- .NET 8 / ASP.NET Core Web API
- Entity Framework Core + PostgreSQL
- JWT + Google OAuth
- xUnit
- Docker / Docker Compose

---

## 🚀 Запуск

### Вимоги

- .NET 8 SDK
- PostgreSQL (локально або через Docker)

### Запуск через Docker

```bash
cp .env.example .env   # потім заповніть значення
docker compose up -d --build
```

### Локальний запуск

```bash
cp .env.example .env   # потім заповніть значення
cd DeclarationService.Api
dotnet run             # міграції застосовуються автоматично в Development
```

API: `http://localhost:5069` · Swagger: `http://localhost:5069/swagger`

---

## 🔌 Основні ендпоінти

| Метод            | Маршрут                                           | Опис                                     |
| ---------------- | ------------------------------------------------- | ---------------------------------------- |
| POST             | `/api/v1/auth/register` · `/login` · `/refresh`   | Автентифікація                           |
| POST             | `/api/v1/tax/calculate`                           | Розрахунок податку для країни (анонімно)  |
| GET · POST · PUT | `/api/v1/declarations`                            | CRUD декларацій                          |
| GET              | `/health` · `/metrics`                            | Health check · метрики Prometheus        |

---

## 🧪 Тести

```bash
dotnet test
```

---

## 📄 Ліцензія

[MIT](./LICENSE)
