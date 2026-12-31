# Only for running locally. Build from the repo root, so Directory.Build.props and global.json apply
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /repo
COPY global.json Directory.Build.props ./
COPY src/lib/ src/lib/
COPY src/database-config/ src/database-config/
RUN dotnet publish src/database-config --configuration Release --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Downs.Database.Config.dll"]
