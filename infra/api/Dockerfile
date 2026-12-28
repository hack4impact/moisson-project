# Image of the central API. Built from the root of the repository:
#   docker build -f infra/api/Dockerfile -t moisson-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json .
COPY src/MoissonMontreal.Core/*.csproj src/MoissonMontreal.Core/
COPY src/MoissonMontreal.Api/*.csproj src/MoissonMontreal.Api/
RUN dotnet restore src/MoissonMontreal.Api
COPY src src
RUN dotnet publish src/MoissonMontreal.Api --configuration Release --no-restore --output /app /p:UseAppHost=false \
    && rm -f /app/appsettings.Development.json

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Certificate authority of the Supabase servers, to check that the database is the real one.
COPY infra/db-backup/supabase-ca.crt /etc/moisson/supabase-ca.crt
# Cloud Run receives HTTPS and calls the container over HTTP. This keeps the original address and protocol of the request.
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "MoissonMontreal.Api.dll"]
