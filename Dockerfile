# PR Radar in one image: the API serves the built React app, so both share one origin.
# Build: docker build -t pr-radar .   Run it with docker compose (see README) or pass the settings as env vars.

# ---------- Frontend ----------
FROM node:22-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# ---------- API ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS api
WORKDIR /src
# Restore first, from the project files only, so code changes don't invalidate the package layer.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/PrRadar.Core/PrRadar.Core.csproj src/PrRadar.Core/
COPY src/PrRadar.Data/PrRadar.Data.csproj src/PrRadar.Data/
COPY src/PrRadar.Api/PrRadar.Api.csproj src/PrRadar.Api/
RUN dotnet restore src/PrRadar.Api/PrRadar.Api.csproj
COPY src/ src/
RUN dotnet publish src/PrRadar.Api/PrRadar.Api.csproj --configuration Release --no-restore --output /app

# ---------- Runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /web/dist ./wwwroot

ENV ASPNETCORE_HTTP_PORTS=8080 \
    Database__MigrateOnStartup=true
EXPOSE 8080

# The non-root user the .NET images provide.
USER $APP_UID
ENTRYPOINT ["dotnet", "PrRadar.Api.dll"]
