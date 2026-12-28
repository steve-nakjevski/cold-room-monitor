FROM node:26-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web .
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY .editorconfig Directory.*.props global.json nuget.config ./
COPY src src
RUN dotnet publish src/ColdRoom.Api --output /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
COPY --from=web /web/dist/web/browser wwwroot
# A new volume takes over the owner of this folder.
RUN mkdir /data && chown $APP_UID /data
USER $APP_UID
ENTRYPOINT ["dotnet", "ColdRoom.Api.dll"]
