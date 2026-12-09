# Stage 1: Build & Publish (.NET 10 SDK)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/SportsCenterManagement.Domain/SportsCenterManagement.Domain.csproj src/SportsCenterManagement.Domain/
COPY src/SportsCenterManagement.Application/SportsCenterManagement.Application.csproj src/SportsCenterManagement.Application/
COPY src/SportsCenterManagement.Infrastructure/SportsCenterManagement.Infrastructure.csproj src/SportsCenterManagement.Infrastructure/
COPY src/SportsCenterManagement.Api/SportsCenterManagement.Api.csproj src/SportsCenterManagement.Api/

RUN dotnet restore src/SportsCenterManagement.Api/SportsCenterManagement.Api.csproj

COPY src/ src/
RUN dotnet publish src/SportsCenterManagement.Api/SportsCenterManagement.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# Stage 2: Production Runtime (.NET 10 ASP.NET)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production \
    HttpsRedirection__Enabled=false

EXPOSE 8080

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet SportsCenterManagement.Api.dll"]
