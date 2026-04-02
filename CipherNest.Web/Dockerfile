# Production image — SQLite file in /app/data (mount a volume)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY CipherNest.Web/CipherNest.Web.csproj CipherNest.Web/
RUN dotnet restore CipherNest.Web/CipherNest.Web.csproj
COPY CipherNest.Web/ CipherNest.Web/
WORKDIR /src/CipherNest.Web
# Some NuGet packages (analyzers) may not be fully restored when using --no-restore.
# Running restore as part of publish makes the container build deterministic.
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/ciphernest.db"
EXPOSE 8080
ENTRYPOINT ["dotnet", "CipherNest.Web.dll"]
