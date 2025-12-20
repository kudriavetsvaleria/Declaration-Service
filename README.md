# Declaration Service — Backend API  
Modern tax declaration assistant backend built with **C#** and **ASP.NET Core**.

## 📌 Overview  
This repository contains the backend API for the **Declaration Service** — a system designed to help users manage, calculate, and submit tax-related information.  
The backend provides secure authentication, data storage, validation, business logic, and REST API endpoints for the frontend application.

## 🛠 Tech Stack
- **.NET 8 / ASP.NET Core Web API**
- **Entity Framework Core**
- **SQL Server** (Express/Developer or cloud-hosted)
- **C# 12**
- **Swagger / OpenAPI**
- **Migrations via EF Core Tools**


## local run
- docker compose build
- docker compose up -d
- docker compose run --rm migrator
- open http://localhost:8080/
