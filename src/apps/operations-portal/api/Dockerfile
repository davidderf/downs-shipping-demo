# Build from the repo root, so Directory.Build.props and global.json apply
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /repo
COPY global.json Directory.Build.props ./
COPY src/lib/ src/lib/
# The sign-in page uses the web's colors, fonts and logo
COPY src/apps/operations-portal/web/src/theme/ src/apps/operations-portal/web/src/theme/
COPY src/apps/operations-portal/web/src/brand/ src/apps/operations-portal/web/src/brand/
COPY src/apps/operations-portal/web/public/font-licenses/ src/apps/operations-portal/web/public/font-licenses/
COPY src/apps/operations-portal/api/ src/apps/operations-portal/api/
RUN dotnet publish src/apps/operations-portal/api --configuration Release --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Downs.OperationsPortal.Api.dll"]
