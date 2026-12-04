# Stage 1: Restore and publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project file first for layer-cached dependency restore
COPY ArenaPulse.Api/ArenaPulse.Api.csproj ArenaPulse.Api/
RUN dotnet restore ArenaPulse.Api/ArenaPulse.Api.csproj

# Copy source and publish release build
COPY ArenaPulse.Api/ ArenaPulse.Api/
RUN dotnet publish ArenaPulse.Api/ArenaPulse.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Minimal ASP.NET Core 10 runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ArenaPulse.Api.dll"]