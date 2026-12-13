# syntax=docker/dockerfile:1
# One image with both programs: the Api (serves the React SPA from wwwroot) and the Migrator (installation step).
# docker compose runs the Migrator first, then the Api - see docker-compose.yml.

# 1. React front: Vite builds straight into src/SddWiki.Api/wwwroot
FROM node:24-alpine AS web
WORKDIR /src/web
RUN corepack enable
COPY web/package.json web/yarn.lock web/.yarnrc.yml ./
RUN --mount=type=cache,target=/root/.yarn/berry/cache yarn install --immutable
COPY web ./
RUN yarn build

# 2. .NET: restore from the project files only (cached layer), then publish both programs to separate folders
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json nuget.config Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/SddWiki.Domain/SddWiki.Domain.csproj src/SddWiki.Domain/
COPY src/SddWiki.Persistence/SddWiki.Persistence.csproj src/SddWiki.Persistence/
COPY src/SddWiki.Api/SddWiki.Api.csproj src/SddWiki.Api/
COPY src/SddWiki.Migrator/SddWiki.Migrator.csproj src/SddWiki.Migrator/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore src/SddWiki.Api/SddWiki.Api.csproj && dotnet restore src/SddWiki.Migrator/SddWiki.Migrator.csproj
COPY src src
COPY --from=web /src/src/SddWiki.Api/wwwroot src/SddWiki.Api/wwwroot
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/SddWiki.Api/SddWiki.Api.csproj -c Release --no-restore -o /app/api && \
    dotnet publish src/SddWiki.Migrator/SddWiki.Migrator.csproj -c Release --no-restore -o /app/migrator

# 3. Runtime: aspnet image, non-root user APP_UID (1654), port 8080 from ASPNETCORE_HTTP_PORTS
FROM mcr.microsoft.com/dotnet/aspnet:11.0
COPY --from=build /app /app
# folder for the cookie keys, owned by the app user: a named volume mounted here takes this owner
RUN mkdir -p /var/lib/sddwiki/keys && chown $APP_UID /var/lib/sddwiki/keys
WORKDIR /app/api
USER $APP_UID
EXPOSE 8080
# the app checks itself (/health/ready: database migrated) - the image has neither curl nor wget
HEALTHCHECK --start-period=60s --start-interval=1s --interval=10s --timeout=5s --retries=3 \
  CMD ["dotnet", "SddWiki.Api.dll", "--health-check"]
ENTRYPOINT ["dotnet", "SddWiki.Api.dll"]
