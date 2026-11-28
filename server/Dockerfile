# Build:  docker build -t servicehub-api server
# Render: Root Directory = server, Dockerfile Path = ./Dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/ServiceHub.Api/ServiceHub.Api.csproj src/ServiceHub.Api/
RUN dotnet restore src/ServiceHub.Api/ServiceHub.Api.csproj
COPY src/ServiceHub.Api/ src/ServiceHub.Api/
RUN dotnet publish src/ServiceHub.Api/ServiceHub.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Local-disk uploads need a folder the non-root app user can write (unused with Storage__Provider=supabase).
RUN mkdir -p /app/App_Data/uploads && chown -R $APP_UID /app/App_Data
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "ServiceHub.Api.dll"]
