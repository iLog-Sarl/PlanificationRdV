# Étape 1 : compilation
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PlanificationRdV.csproj ./
RUN dotnet restore PlanificationRdV.csproj
COPY . ./
RUN dotnet publish PlanificationRdV.csproj -c Release -o /app/publish --no-restore

# Étape 2 : exécution
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Données JSON : dossier dédié, appartient à l'utilisateur de l'application
RUN mkdir -p /app/data && chown -R app:app /app/data

ENV ASPNETCORE_URLS=http://+:8080 \
    Storage__Path=/app/data

USER app
VOLUME ["/app/data"]
EXPOSE 8080
ENTRYPOINT ["dotnet", "PlanificationRdV.dll"]
