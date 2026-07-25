FROM node:24-alpine AS web-build
WORKDIR /source/src/NextQueue.Web
COPY src/NextQueue.Web/package.json src/NextQueue.Web/package-lock.json ./
RUN npm ci
COPY src/NextQueue.Web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS dotnet-build
WORKDIR /source
COPY global.json NextQueue.slnx ./
COPY src/NextQueue.Domain/NextQueue.Domain.csproj src/NextQueue.Domain/
COPY src/NextQueue.Processing.Abstractions/NextQueue.Processing.Abstractions.csproj src/NextQueue.Processing.Abstractions/
COPY src/NextQueue.Application/NextQueue.Application.csproj src/NextQueue.Application/
COPY src/NextQueue.Infrastructure/NextQueue.Infrastructure.csproj src/NextQueue.Infrastructure/
COPY src/NextQueue.Api/NextQueue.Api.csproj src/NextQueue.Api/
RUN dotnet restore src/NextQueue.Api/NextQueue.Api.csproj
COPY src/ ./src/
COPY --from=web-build /source/src/NextQueue.Api/wwwroot/ src/NextQueue.Api/wwwroot/
RUN dotnet publish src/NextQueue.Api/NextQueue.Api.csproj \
    --configuration Release --no-restore --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN addgroup --system nextqueue && adduser --system --ingroup nextqueue nextqueue \
    && mkdir -p /app/logs && chown -R nextqueue:nextqueue /app
COPY --from=dotnet-build --chown=nextqueue:nextqueue /app/publish ./
USER nextqueue
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "NextQueue.Api.dll"]
