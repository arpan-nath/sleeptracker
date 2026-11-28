# Image de l'app SleepTrack (ASP.NET Core, .NET 10). Contexte : backend-dotnet/sleeptracker/
#   docker build -t sleeptracker backend-dotnet/sleeptracker
# Toute la configuration passe par des variables d'environnement : voir documentation/deploiement.md.

# --- Compilation ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restauration à part : la couche reste en cache tant que les dépendances ne changent pas
COPY sleeptracker/sleeptracker.csproj sleeptracker/
RUN dotnet restore sleeptracker/sleeptracker.csproj
COPY sleeptracker/ sleeptracker/
RUN dotnet publish sleeptracker/sleeptracker.csproj --configuration Release --no-restore \
    --output /app/publish -p:UseAppHost=false

# --- Exécution ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
# tini en PID 1 : transmet les signaux d'arrêt et laisse le processus se terminer sur une erreur de démarrage
# (sans lui, dotnet en PID 1 tourne à 100 % de CPU après une exception non gérée au lieu de s'arrêter).
RUN apt-get update \
    && apt-get install --yes --no-install-recommends tini \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
# Dossiers persistants (volumes) : clés et PDF des rapports, sous le dossier personnel de l'utilisateur « app »
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysDirectory=/home/app/keys \
    IdentityServer__KeyPath=/home/app/keys/identityserver \
    Reports__StorageDirectory=/home/app/reports
COPY --from=build /app/publish .
# Utilisateur non root fourni par l'image (« app »)
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["/usr/bin/tini", "--", "dotnet", "sleeptracker.dll"]
