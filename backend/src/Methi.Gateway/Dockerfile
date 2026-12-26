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
COPY src/Methi.Gateway/Methi.Gateway.csproj src/Methi.Gateway/
COPY src/Methi.Shared/Methi.Shared.csproj src/Methi.Shared/

RUN dotnet restore src/Methi.Gateway/Methi.Gateway.csproj

COPY src/Methi.Gateway/ src/Methi.Gateway/
COPY src/Methi.Shared/ src/Methi.Shared/

RUN dotnet publish src/Methi.Gateway/Methi.Gateway.csproj -c Release -o /app/publish --no-restore

# Runtime stage — minimal ASP.NET Core image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=app /app/dist/methi-app/browser wwwroot/
# Non-root user that the .NET base image provides
USER $APP_UID
ENTRYPOINT ["dotnet", "Methi.Gateway.dll"]
