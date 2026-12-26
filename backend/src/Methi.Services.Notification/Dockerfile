# Build stage — uses full .NET SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and props files first (layer caching)
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Methi.Services.Notification/Methi.Services.Notification.csproj src/Methi.Services.Notification/
COPY src/Methi.Shared/Methi.Shared.csproj src/Methi.Shared/

RUN dotnet restore src/Methi.Services.Notification/Methi.Services.Notification.csproj

COPY src/Methi.Services.Notification/ src/Methi.Services.Notification/
COPY src/Methi.Shared/ src/Methi.Shared/

RUN dotnet publish src/Methi.Services.Notification/Methi.Services.Notification.csproj -c Release -o /app/publish --no-restore

# Runtime stage — minimal ASP.NET Core image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# Non-root user that the .NET base image provides
USER $APP_UID
ENTRYPOINT ["dotnet", "Methi.Services.Notification.dll"]
