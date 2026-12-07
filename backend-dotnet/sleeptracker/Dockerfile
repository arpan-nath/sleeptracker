# Image de l'app SleepTrack (ASP.NET Core, .NET 10) : pages Razor, API, IdentityServer et client React sous /app.
# Contexte : la racine du dépôt (le client React est dans frontend-react/) :
#   docker build -f backend-dotnet/sleeptracker/Dockerfile -t sleeptracker .
# Toute la configuration passe par des variables d'environnement : voir documentation/deploiement.md.

# --- Client React (issue #86) ---
FROM node:22-bookworm-slim AS client
WORKDIR /src
COPY frontend-react/package.json frontend-react/package-lock.json frontend-react/
RUN npm ci --prefix frontend-react
COPY frontend-react/ frontend-react/
# Le client reprend les feuilles et images de l'app Razor (wwwroot)
COPY backend-dotnet/sleeptracker/sleeptracker/wwwroot/ backend-dotnet/sleeptracker/sleeptracker/wwwroot/
RUN npm run build --prefix frontend-react

# --- Compilation ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restauration à part : la couche reste en cache tant que les dépendances ne changent pas
COPY backend-dotnet/sleeptracker/sleeptracker/sleeptracker.csproj sleeptracker/
RUN dotnet restore sleeptracker/sleeptracker.csproj
COPY backend-dotnet/sleeptracker/sleeptracker/ sleeptracker/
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
# Dossiers persistants (volumes) : clés et PDF des rapports, sous le dossier personnel de l'utilisateur « app ».
# ReactClient__RootPath : build du client React, servi sous /app (liens directs compris).
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysDirectory=/home/app/keys \
    IdentityServer__KeyPath=/home/app/keys/identityserver \
    Reports__StorageDirectory=/home/app/reports \
    ReactClient__RootPath=/app/react-client
COPY --from=build /app/publish .
COPY --from=client /src/frontend-react/dist ./react-client
# Utilisateur non root fourni par l'image (« app »)
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["/usr/bin/tini", "--", "dotnet", "sleeptracker.dll"]
