# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:11.0.101@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS api-build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props nuget.config ./
COPY src/MPlusKeybot.Api/MPlusKeybot.Api.csproj src/MPlusKeybot.Api/
RUN dotnet restore src/MPlusKeybot.Api/MPlusKeybot.Api.csproj
COPY src/MPlusKeybot.Api/ src/MPlusKeybot.Api/
RUN dotnet publish src/MPlusKeybot.Api/MPlusKeybot.Api.csproj -c Release --no-restore -o /publish

FROM node:26-bookworm-slim@sha256:c54438ba7af5c051f986abcbd084d07111a0c442343f3c27941806a4dddcb57c AS web-build
WORKDIR /src/src/MPlusKeybot.Web
COPY src/MPlusKeybot.Web/package*.json ./
RUN npm ci
COPY tsconfig.json /src/tsconfig.json
COPY src/MPlusKeybot.Web/ ./
ARG BASE_PATH=/mplus-keybot
RUN npm run typecheck && BASE_PATH="$BASE_PATH" npm run build && npm prune --omit=dev

FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:7307feb1b08419ff3d001b9f0280fbc090f5ec31f8de3caddac5b460e9e284a9
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl libatomic1 supervisor && rm -rf /var/lib/apt/lists/* \
    && mkdir /data && chown app:app /data
COPY --from=api-build /publish/ ./
COPY --from=web-build /usr/local/bin/node /usr/local/bin/node
COPY --from=web-build /src/src/MPlusKeybot.Web/package.json /web/
COPY --from=web-build /src/src/MPlusKeybot.Web/node_modules/ /web/node_modules/
COPY --from=web-build /src/src/MPlusKeybot.Web/build/ /web/build/
COPY docker/supervisord.conf /etc/supervisord.conf
ARG BASE_PATH=/mplus-keybot
ENV ASPNETCORE_URLS=http://127.0.0.1:8082 \
    Database__Path=/data/mplus-data.db \
    Web__PathBase=${BASE_PATH} \
    HOME=/data \
    HOST=0.0.0.0
EXPOSE 8083
HEALTHCHECK --interval=5s --timeout=3s --start-period=30s --retries=3 \
    CMD curl -fsS --max-time 2 "http://127.0.0.1:8083${Web__PathBase%/}/api/health" || exit 1
USER app
ENTRYPOINT ["/usr/bin/supervisord", "-c", "/etc/supervisord.conf"]
