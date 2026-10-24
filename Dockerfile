FROM node:24.18.0-bookworm-slim AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
ENV NG_BUILD_MAX_WORKERS=2
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.402 AS backend
WORKDIR /src
COPY global.json ./
COPY backend/OfficeHelpdesk.Api.csproj backend/
RUN dotnet restore backend/OfficeHelpdesk.Api.csproj
COPY backend/ backend/
RUN dotnet publish backend/OfficeHelpdesk.Api.csproj --no-restore --configuration Release --output /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.13 AS runtime
WORKDIR /app
COPY --from=backend /out/ ./
COPY --from=frontend /src/frontend/dist/office-helpdesk-web/browser/ ./wwwroot/
COPY scripts/container-entrypoint.sh ./entrypoint.sh
RUN sed -i 's/\r$//' entrypoint.sh
ENV ASPNETCORE_ENVIRONMENT=Production PORT=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["sh", "/app/entrypoint.sh"]
