#!/bin/sh
# Déploiement sur le VPS, lancé par le job GitLab deploy_vps (ou à la main) depuis /opt/sleeptracker :
#   APP_IMAGE=registry.gitlab.com/<groupe>/<projet>:<sha> sh deploy.sh
# Ordre : image → SQL Server prêt → migrations (efbundle) → app → contrôle /health, retour à l'image précédente sinon.
set -eu
cd "$(dirname "$0")"
: "${APP_IMAGE:?APP_IMAGE requis}"
[ -f .env ] || { echo "Fichier .env absent : copier env.example vers .env et le remplir." >&2; exit 1; }

COMPOSE="docker compose -f docker-compose.prod.yml"

set_image() {
  grep -v '^APP_IMAGE=' .env > .env.tmp || true
  echo "APP_IMAGE=$1" >> .env.tmp
  mv .env.tmp .env
  chmod 600 .env
}

PREVIOUS=$(grep '^APP_IMAGE=' .env | cut -d= -f2- || true)
set_image "$APP_IMAGE"

echo "==> Image $APP_IMAGE"
# Image construite sur le serveur par la CI : rien à télécharger. Sinon (registre), la tirer.
docker image inspect "$APP_IMAGE" > /dev/null 2>&1 || $COMPOSE pull app

echo "==> SQL Server"
$COMPOSE up -d --wait sqlserver

echo "==> Migrations"
chmod +x efbundle
docker run --rm --network sleeptracker_default --env-file .env \
  -v "$PWD/efbundle:/efbundle:ro" mcr.microsoft.com/dotnet/runtime-deps:10.0 \
  sh -c '/efbundle --connection "Server=sqlserver,1433;Database=SleepTracker;User Id=sa;Password=$SQLSERVER_PASSWORD;TrustServerCertificate=True;"'

echo "==> Application"
$COMPOSE up -d --remove-orphans

echo "==> Contrôle /health"
i=0
until $COMPOSE exec -T caddy wget -qO- http://app:8080/health 2>/dev/null | grep -q Healthy; do
  i=$((i + 1))
  if [ "$i" -ge 30 ]; then
    echo "/health ne répond pas Healthy après 60 s" >&2
    $COMPOSE logs --tail 80 app >&2
    if [ -n "$PREVIOUS" ] && [ "$PREVIOUS" != "$APP_IMAGE" ]; then
      echo "==> Retour à $PREVIOUS (les migrations, elles, restent appliquées)" >&2
      set_image "$PREVIOUS"
      $COMPOSE up -d app
    fi
    exit 1
  fi
  sleep 2
done

docker image prune -f > /dev/null
echo "==> Déployé : $APP_IMAGE"
