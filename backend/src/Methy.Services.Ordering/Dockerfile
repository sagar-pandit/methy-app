# Build stage — uses full .NET SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and props files first (layer caching)
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Methy.Services.Ordering/Methy.Services.Ordering.csproj src/Methy.Services.Ordering/
COPY src/Methy.Messaging/Methy.Messaging.csproj src/Methy.Messaging/
COPY src/Methy.Shared/Methy.Shared.csproj src/Methy.Shared/

RUN dotnet restore src/Methy.Services.Ordering/Methy.Services.Ordering.csproj

COPY src/Methy.Services.Ordering/ src/Methy.Services.Ordering/
COPY src/Methy.Messaging/ src/Methy.Messaging/
COPY src/Methy.Shared/ src/Methy.Shared/

RUN dotnet publish src/Methy.Services.Ordering/Methy.Services.Ordering.csproj -c Release -o /app/publish --no-restore

# Builds one program that applies the database migrations
FROM build AS bundle
COPY dotnet-tools.json ./
RUN dotnet tool restore \
    && dotnet ef migrations bundle --project src/Methy.Services.Ordering --configuration Release --output /app/efbundle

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
ENTRYPOINT ["dotnet", "Methy.Services.Ordering.dll"]
