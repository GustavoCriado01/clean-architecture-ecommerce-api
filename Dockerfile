FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Store.sln ./
COPY src/Store.Api/Store.Api.csproj                       src/Store.Api/
COPY src/Store.Application/Store.Application.csproj       src/Store.Application/
COPY src/Store.Domain/Store.Domain.csproj                 src/Store.Domain/
COPY src/Store.Infrastructure/Store.Infrastructure.csproj src/Store.Infrastructure/
COPY tests/Store.UnitTests/Store.UnitTests.csproj                 tests/Store.UnitTests/
COPY tests/Store.IntegrationTests/Store.IntegrationTests.csproj   tests/Store.IntegrationTests/

RUN dotnet restore src/Store.Api/Store.Api.csproj

COPY src/ src/

RUN dotnet publish src/Store.Api/Store.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

COPY --from=build /app/publish ./

ENTRYPOINT ["dotnet", "Store.Api.dll"]
