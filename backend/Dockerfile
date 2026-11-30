# Stage 1: Build & Publish (.NET 10 SDK)
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY Financeiro.Common/Financeiro.Common.csproj Financeiro.Common/
COPY Financeiro.Domain/Financeiro.Domain.csproj Financeiro.Domain/
COPY Financeiro.Application/Financeiro.Application.csproj Financeiro.Application/
COPY Financeiro.Persistence/Financeiro.Persistence.csproj Financeiro.Persistence/
COPY Financeiro.Infrastructure/Financeiro.Infrastructure.csproj Financeiro.Infrastructure/
COPY Financeiro.Api/Financeiro.Api.csproj Financeiro.Api/
RUN dotnet restore Financeiro.Api/Financeiro.Api.csproj

COPY Financeiro.Common/ Financeiro.Common/
COPY Financeiro.Domain/ Financeiro.Domain/
COPY Financeiro.Application/ Financeiro.Application/
COPY Financeiro.Persistence/ Financeiro.Persistence/
COPY Financeiro.Infrastructure/ Financeiro.Infrastructure/
COPY Financeiro.Api/ Financeiro.Api/
RUN dotnet publish Financeiro.Api/Financeiro.Api.csproj -c Release -o /app/publish --no-restore

# Stage 2: Runtime enxuto (ASP.NET 10 Alpine)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# icu-libs: cultura pt-BR; tzdata: fuso de Sao Paulo (datas das transações sem fuso no banco).
RUN apk add --no-cache icu-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    TZ=America/Sao_Paulo \
    ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish ./

USER app
EXPOSE 8080

ENTRYPOINT ["dotnet", "Financeiro.Api.dll"]
