FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY .editorconfig Directory.*.props global.json nuget.config ./
COPY src src
RUN dotnet publish src/ColdRoom.Collector --output /app

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=build /app .
# A new volume takes over the owner of this folder.
RUN mkdir /data && chown $APP_UID /data
USER $APP_UID
ENTRYPOINT ["dotnet", "ColdRoom.Collector.dll"]
