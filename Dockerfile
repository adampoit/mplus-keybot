# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0.402@sha256:747cbade5bfd918a175ac32f8f1d931edec2c7d0d5397a3de72eaef1ac1f66d2 AS api-build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props nuget.config ./
COPY src/MPlusKeybot.Api/MPlusKeybot.Api.csproj src/MPlusKeybot.Api/
RUN dotnet restore src/MPlusKeybot.Api/MPlusKeybot.Api.csproj
COPY src/MPlusKeybot.Api/ src/MPlusKeybot.Api/
RUN dotnet publish src/MPlusKeybot.Api/MPlusKeybot.Api.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:446dbac5f41166b69462c29c109999b5bfc893993c4fe112cfe4a25e953272c5 AS api
WORKDIR /app
COPY --from=api-build /publish/ ./
RUN mkdir /data && chown app:app /data
ENV ASPNETCORE_URLS=http://0.0.0.0:8082 \
    Database__Path=/data/mplus-data.db \
    HOME=/data
EXPOSE 8082
USER app
ENTRYPOINT ["dotnet", "/app/mplus-keybot.dll"]

FROM node:26-bookworm-slim@sha256:c54438ba7af5c051f986abcbd084d07111a0c442343f3c27941806a4dddcb57c AS web-build
WORKDIR /src/src/MPlusKeybot.Web
COPY src/MPlusKeybot.Web/package*.json ./
RUN npm ci
COPY tsconfig.json /src/tsconfig.json
COPY src/MPlusKeybot.Web/ ./
ARG BASE_PATH=/mplus-keybot
RUN npm run typecheck && BASE_PATH="$BASE_PATH" npm run build && npm prune --omit=dev

FROM node:26-bookworm-slim@sha256:c54438ba7af5c051f986abcbd084d07111a0c442343f3c27941806a4dddcb57c AS web
WORKDIR /app
COPY --from=web-build /src/src/MPlusKeybot.Web/package.json ./
COPY --from=web-build /src/src/MPlusKeybot.Web/node_modules/ ./node_modules/
COPY --from=web-build /src/src/MPlusKeybot.Web/build/ ./build/
ENV NODE_ENV=production HOST=0.0.0.0 PORT=8083
EXPOSE 8083
USER node
ENTRYPOINT ["./node_modules/.bin/react-router-serve", "./build/server/index.js"]
