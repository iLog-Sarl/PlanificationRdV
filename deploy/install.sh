#!/bin/sh
# Installation de PlanificationRdV sur un serveur équipé de Docker.
# Usage : ./install.sh   (depuis le dossier deploy du dépôt cloné)
set -eu
cd "$(dirname "$0")"
IMAGE=ghcr.io/ilog-sarl/planificationrdv:latest

command -v docker >/dev/null 2>&1 || { echo "Docker est requis."; exit 1; }
docker compose version >/dev/null 2>&1 || { echo "Docker Compose v2 est requis."; exit 1; }

# Création du fichier .env au premier lancement
if [ ! -f .env ]; then
  printf "Mot de passe administrateur : "
  stty -echo 2>/dev/null || true
  read -r PW
  stty echo 2>/dev/null || true
  echo
  [ -n "$PW" ] || { echo "Le mot de passe ne peut pas être vide."; exit 1; }
  printf 'ADMIN_PASSWORD=%s\nPORT=8081\n' "$PW" > .env
  chmod 600 .env
  echo ".env créé (port 8081 par défaut, modifiable dans .env)."
fi

mkdir -p data
docker compose pull

# Le conteneur tourne avec l'utilisateur « app » : il doit pouvoir écrire dans ./data
docker compose run --rm -T --no-deps -u root --entrypoint sh planifications \
  -c 'chown -R app:app /app/data' >/dev/null

docker compose up -d
PORT_HOTE=$(grep '^PORT=' .env | cut -d= -f2)
echo "PlanificationRdV est démarré sur le port ${PORT_HOTE:-8081}."
echo "Dans Nginx Proxy Manager, pointer le domaine vers ce serveur sur ce port."
