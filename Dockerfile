# Build from the repository root: docker build -t powerbuddy-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PowerBuddy.slnx ./
COPY src/PowerBuddy.Api/PowerBuddy.Api.csproj src/PowerBuddy.Api/
COPY src/PowerBuddy.WorkbookImport/PowerBuddy.WorkbookImport.csproj src/PowerBuddy.WorkbookImport/
RUN dotnet restore src/PowerBuddy.Api/PowerBuddy.Api.csproj
COPY src/ src/
RUN dotnet publish src/PowerBuddy.Api/PowerBuddy.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
# The aspnet image ships an unprivileged "app" user. Keys go to a volume that user can write.
RUN mkdir /keys && chown app /keys
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/keys
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "PowerBuddy.Api.dll"]
