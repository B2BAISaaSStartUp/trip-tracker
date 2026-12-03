# Image of the REST API. Build context: src/server/TripTracker.Server (the folder of the solution).
#   docker build -t trip-tracker-api src/server/TripTracker.Server
# The local Compose file builds it with `docker compose up -d --build`.

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish TripTracker.Api/TripTracker.Api.csproj \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
# curl is for the container health check in docker-compose.yml.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .

# The same port as `dotnet run --launch-profile http`. Everything else (connection strings, keys) comes from
# environment variables; no secret is baked into the image.
ENV ASPNETCORE_URLS=http://+:5183
EXPOSE 5183

# APP_UID is the non-root user of the official .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "TripTracker.Api.dll"]
