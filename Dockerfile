# Stage 1: base (uses target platform architecture for ASP.NET runtime)
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080
# writable folder for optional file logs (Auditing__File=true);
# mount a volume here to keep them
RUN mkdir -p /app/logs && chown $APP_UID /app/logs

# Stage 2: build/publish (SDK runs natively on host platform for speed)
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
ARG TARGETOS
WORKDIR /src

# restore first, so that this layer is cached until project files change
COPY ["Directory.Build.props", "./"]
COPY ["SimpleBlob.Core/SimpleBlob.Core.csproj", "SimpleBlob.Core/"]
COPY ["SimpleBlob.Sql/SimpleBlob.Sql.csproj", "SimpleBlob.Sql/"]
COPY ["SimpleBlob.PgSql/SimpleBlob.PgSql.csproj", "SimpleBlob.PgSql/"]
COPY ["SimpleBlob.Api.Models/SimpleBlob.Api.Models.csproj", "SimpleBlob.Api.Models/"]
COPY ["SimpleBlobApi/SimpleBlobApi.csproj", "SimpleBlobApi/"]
RUN /bin/bash -c '\
    RID_ARCH="${TARGETARCH/amd64/x64}" && \
    dotnet restore "SimpleBlobApi/SimpleBlobApi.csproj" \
    -r "${TARGETOS:-linux}-${RID_ARCH}"'

# then copy sources and publish for the target RID (amd64 -> x64)
COPY . .
RUN /bin/bash -c '\
    RID_ARCH="${TARGETARCH/amd64/x64}" && \
    dotnet publish "SimpleBlobApi/SimpleBlobApi.csproj" \
    -c Release \
    -r "${TARGETOS:-linux}-${RID_ARCH}" \
    --no-self-contained \
    --no-restore \
    -o /app/publish'

# Stage 3: final image, running as the non-root app user
FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "SimpleBlobApi.dll"]
