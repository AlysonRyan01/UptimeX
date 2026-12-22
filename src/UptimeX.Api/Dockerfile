FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/UptimeX.Api/UptimeX.Api.csproj src/UptimeX.Api/
COPY src/UptimeX.Application/UptimeX.Application.csproj src/UptimeX.Application/
COPY src/UptimeX.Domain/UptimeX.Domain.csproj src/UptimeX.Domain/
COPY src/UptimeX.Infrastructure/UptimeX.Infrastructure.csproj src/UptimeX.Infrastructure/
COPY src/UptimeX.Shared/UptimeX.Shared.csproj src/UptimeX.Shared/

RUN dotnet restore src/UptimeX.Api/UptimeX.Api.csproj

COPY src/ src/

RUN dotnet publish src/UptimeX.Api/UptimeX.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish ./
ENTRYPOINT ["dotnet", "UptimeX.Api.dll"]
