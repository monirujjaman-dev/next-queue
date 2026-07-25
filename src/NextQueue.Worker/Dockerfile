FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json NextQueue.slnx ./
COPY src/NextQueue.Domain/NextQueue.Domain.csproj src/NextQueue.Domain/
COPY src/NextQueue.Processing.Abstractions/NextQueue.Processing.Abstractions.csproj src/NextQueue.Processing.Abstractions/
COPY src/NextQueue.Application/NextQueue.Application.csproj src/NextQueue.Application/
COPY src/NextQueue.Infrastructure/NextQueue.Infrastructure.csproj src/NextQueue.Infrastructure/
COPY src/NextQueue.Worker/NextQueue.Worker.csproj src/NextQueue.Worker/
RUN dotnet restore src/NextQueue.Worker/NextQueue.Worker.csproj
COPY src/ ./src/
RUN dotnet publish src/NextQueue.Worker/NextQueue.Worker.csproj \
    --configuration Release --no-restore --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
RUN addgroup --system nextqueue && adduser --system --ingroup nextqueue nextqueue \
    && mkdir -p /app/logs && chown -R nextqueue:nextqueue /app
COPY --from=build --chown=nextqueue:nextqueue /app/publish ./
USER nextqueue
ENTRYPOINT ["dotnet", "NextQueue.Worker.dll"]
