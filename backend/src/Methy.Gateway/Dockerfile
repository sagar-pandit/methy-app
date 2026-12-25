# The Angular app, which the gateway serves. It comes from a second build context named "frontend".
FROM node:26-slim AS app
WORKDIR /app
COPY --from=frontend package.json package-lock.json ./
RUN npm ci --ignore-scripts
COPY --from=frontend . .
RUN npm run build

# Build stage — uses full .NET SDK
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and props files first (layer caching)
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Methy.Gateway/Methy.Gateway.csproj src/Methy.Gateway/
COPY src/Methy.Shared/Methy.Shared.csproj src/Methy.Shared/

RUN dotnet restore src/Methy.Gateway/Methy.Gateway.csproj

COPY src/Methy.Gateway/ src/Methy.Gateway/
COPY src/Methy.Shared/ src/Methy.Shared/

RUN dotnet publish src/Methy.Gateway/Methy.Gateway.csproj -c Release -o /app/publish --no-restore

# Runtime stage — minimal ASP.NET Core image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=app /app/dist/methy-app/browser wwwroot/
# Non-root user that the .NET base image provides
USER $APP_UID
ENTRYPOINT ["dotnet", "Methy.Gateway.dll"]
