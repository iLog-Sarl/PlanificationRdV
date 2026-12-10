# Étape 1 : compilation, sur l'architecture de la machine de build (pas d'émulation).
# Le résultat est du code .NET portable, sans dépendance native : le même DLL
# sert à l'image amd64 et à l'image arm64 (pas d'exécutable natif : UseAppHost=false).
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PlanificationRdV.csproj ./
RUN dotnet restore PlanificationRdV.csproj
COPY . ./
RUN dotnet publish PlanificationRdV.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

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
