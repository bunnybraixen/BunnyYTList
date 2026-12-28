# Production image. For development, docker-compose.yml uses the SDK image directly.

# Stage 1: compile with the full SDK.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# The project file goes first: packages are downloaded again only when it changes.
COPY *.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish --no-restore -o /app

# Stage 2: only the runtime and the compiled app.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "BunnyYTList.Api.dll"]
