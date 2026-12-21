# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json LegendsCircle.slnx ./
COPY src/LegendsCircle.Core/*.csproj src/LegendsCircle.Core/
COPY src/LegendsCircle.Data/*.csproj src/LegendsCircle.Data/
COPY src/LegendsCircle.Web/*.csproj src/LegendsCircle.Web/
RUN dotnet restore src/LegendsCircle.Web/LegendsCircle.Web.csproj
COPY db/ db/
COPY data/ data/
COPY src/ src/
RUN dotnet publish src/LegendsCircle.Web/LegendsCircle.Web.csproj -c Release -o /app --no-restore

# Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The commit being deployed, written by deploy/receive.sh. Absent in local and CI builds.
COPY VERSIO[N] ./
# The keys volume takes its ownership from this folder, so the app user can write to it.
RUN mkdir -p /app/keys && chown $APP_UID /app/keys
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "LegendsCircle.Web.dll"]
