<div align="right">

[EN](./README.md) | [UA](./README.uk.md)

</div>

# Declaration Service — Backend

REST API for a tax-declaration assistant that helps Ukrainians living in the EU
determine their tax residence, filing obligations, and prepare a declaration draft.

Built with **.NET 8** and **ASP.NET Core**, following **Clean Architecture**.

> Frontend repository: [Declaration-Service-Frontend](https://github.com/kudriavetsvaleria/Declaration-Service-Frontend)

![Swagger API](./assets/swagger.png)

---

## ✨ Features

- **Tax engine** for six countries — Bulgaria, Poland, Germany, France, Spain, Ukraine
- **JWT authentication** with refresh-token rotation (HttpOnly cookie) and Google OAuth
- **Declarations CRUD** with wizard progress stored as a JSON snapshot
- **Live exchange rates** (Frankfurter + NBU) with in-memory caching
- **Security** — rate limiting, CORS, security-headers middleware, BCrypt hashing
- **Observability** — health/liveness probes and Prometheus metrics
- **Dockerized** — one command brings up PostgreSQL and the API

---

## 🏗️ Architecture

Clean Architecture, four projects plus tests:

```
DeclarationService.Api/             # HTTP layer — controllers, middleware, DI
DeclarationService.Application/     # Business logic — services, DTOs, tax calculators
DeclarationService.Domain/          # Domain entities and tax types
DeclarationService.Infrastructure/  # EF Core, repositories, exchange-rate service
DeclarationService.Tests/           # xUnit tests (calculators + security)
```

Each country calculator is a stateless strategy implementing `ICountryTaxCalculator`,
so adding a country means implementing the interface and registering it in DI.

---

## 🛠️ Tech Stack

- .NET 8 / ASP.NET Core Web API
- Entity Framework Core + PostgreSQL
- JWT + Google OAuth
- xUnit
- Docker / Docker Compose

---

## 🚀 Getting Started

### Prerequisites

- .NET 8 SDK
- PostgreSQL (local or via Docker)

### Run with Docker

```bash
cp .env.example .env   # then fill in the values
docker compose up -d --build
```

### Run locally

```bash
cp .env.example .env   # then fill in the values
cd DeclarationService.Api
dotnet run             # migrations are applied automatically in Development
```

API: `http://localhost:5069` · Swagger: `http://localhost:5069/swagger`

---

## 🔌 Main Endpoints

| Method           | Route                                             | Description                              |
| ---------------- | ------------------------------------------------- | ---------------------------------------- |
| POST             | `/api/v1/auth/register` · `/login` · `/refresh`   | Authentication                           |
| POST             | `/api/v1/tax/calculate`                           | Calculate tax for a country (anonymous)  |
| GET · POST · PUT | `/api/v1/declarations`                            | Declarations CRUD                        |
| GET              | `/health` · `/metrics`                            | Health check · Prometheus metrics        |

---

## 🧪 Tests

```bash
dotnet test
```

---

## 📄 License

[MIT](./LICENSE)
