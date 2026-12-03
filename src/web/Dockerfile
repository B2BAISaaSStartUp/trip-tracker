# Image of the web client: the published Blazor WebAssembly files behind nginx. Build context: src
#   docker build -f src/web/Dockerfile -t trip-tracker-web src
# The context is src, not src/web, because the client uses the SharedKernel project of the server.
# The API address is not built in: it is written into appsettings.json when the container starts, from API_BASE_URL.

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY server/TripTracker.Server/TripTracker.SharedKernel server/TripTracker.Server/TripTracker.SharedKernel
COPY web/TripTracker.Web web/TripTracker.Web
RUN dotnet publish web/TripTracker.Web/TripTracker.Web.csproj \
    --configuration Release \
    --output /app/publish

FROM nginx:1.27-alpine AS final
COPY web/nginx/default.conf /etc/nginx/conf.d/default.conf
COPY web/nginx/40-api-base-url.sh /docker-entrypoint.d/40-api-base-url.sh
RUN chmod +x /docker-entrypoint.d/40-api-base-url.sh
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html

EXPOSE 5200
