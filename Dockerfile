FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/TryCatchers.Domain/TryCatchers.Domain.csproj src/TryCatchers.Domain/
COPY src/TryCatchers.Application/TryCatchers.Application.csproj src/TryCatchers.Application/
COPY src/TryCatchers.Infrastructure/TryCatchers.Infrastructure.csproj src/TryCatchers.Infrastructure/
COPY src/TryCatchers.Api/TryCatchers.Api.csproj src/TryCatchers.Api/

RUN dotnet restore src/TryCatchers.Api/TryCatchers.Api.csproj

COPY src/ src/

RUN dotnet publish src/TryCatchers.Api/TryCatchers.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080

EXPOSE 8080

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "TryCatchers.Api.dll"]
