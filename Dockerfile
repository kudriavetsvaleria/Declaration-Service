# Этап 1: Сборка проекта
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Копируем файлы проектов и восстанавливаем зависимости
# Это кэширует слои и ускоряет последующие сборки, если проекты не менялись
COPY ["DeclarationService.Api/DeclarationService.Api.csproj", "DeclarationService.Api/"]
COPY ["DeclarationService.Application/DeclarationService.Application.csproj", "DeclarationService.Application/"]
COPY ["DeclarationService.Domain/DeclarationService.Domain.csproj", "DeclarationService.Domain/"]
COPY ["DeclarationService.Infrastructure/DeclarationService.Infrastructure.csproj", "DeclarationService.Infrastructure/"]

## Копируем файл решения в директорию с тем же именем, чтобы избежать конфликта с папкой
COPY ["DeclarationService.sln/DeclarationService.sln", "DeclarationService.sln/DeclarationService.sln"]

# Восстанавливаем зависимости по файлу решения
RUN dotnet restore "DeclarationService.sln/DeclarationService.sln"
 
# Копируем весь исходный код
COPY . .
WORKDIR "/src/DeclarationService.Api"

# Публикуем приложение в режиме Release
RUN dotnet publish "DeclarationService.Api.csproj" -c Release -o /app/publish --no-restore

# Этап 2: Создание финального образа
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Копируем только опубликованные артефакты из этапа сборки
COPY --from=build /app/publish .

# Указываем порт, который будет слушать контейнер
EXPOSE 8080

# Запускаем приложение
ENTRYPOINT ["dotnet", "DeclarationService.Api.dll"]