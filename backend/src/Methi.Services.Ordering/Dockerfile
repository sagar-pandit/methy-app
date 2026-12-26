# Build stage — uses full .NET SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and props files first (layer caching)
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Methi.Services.Ordering/Methi.Services.Ordering.csproj src/Methi.Services.Ordering/
COPY src/Methi.Messaging/Methi.Messaging.csproj src/Methi.Messaging/
COPY src/Methi.Shared/Methi.Shared.csproj src/Methi.Shared/

RUN dotnet restore src/Methi.Services.Ordering/Methi.Services.Ordering.csproj

COPY src/Methi.Services.Ordering/ src/Methi.Services.Ordering/
COPY src/Methi.Messaging/ src/Methi.Messaging/
COPY src/Methi.Shared/ src/Methi.Shared/

RUN dotnet publish src/Methi.Services.Ordering/Methi.Services.Ordering.csproj -c Release -o /app/publish --no-restore

# Builds one program that applies the database migrations
FROM build AS bundle
COPY dotnet-tools.json ./
RUN dotnet tool restore \
    && dotnet ef migrations bundle --project src/Methi.Services.Ordering --configuration Release --output /app/efbundle

# Migration stage — run once, before the service starts
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migrate
WORKDIR /app
COPY --from=bundle /app/efbundle .
USER $APP_UID
ENTRYPOINT ["./efbundle"]

# Runtime stage — minimal ASP.NET Core image. Keep it last: a plain build makes this one.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# Non-root user that the .NET base image provides
USER $APP_UID
ENTRYPOINT ["dotnet", "Methi.Services.Ordering.dll"]
