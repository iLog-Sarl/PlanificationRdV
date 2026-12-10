# Docker

L'application tourne dans un conteneur Docker. Les fichiers JSON sont stockés dans `./data`, sur l'hôte, pour être sauvegardés facilement.

## Prérequis

- Docker Desktop (Windows) ou Docker Engine (Linux), avec Docker Compose.

## Première mise en route

1. Dans `D:\iLog\PlanificationRdV`, copier `.env.example` en `.env`.
2. Dans `.env`, remplacer `CHANGEZ-MOI` par le mot de passe admin.
3. Lancer :

```powershell
docker compose up -d --build
```

4. Ouvrir `http://localhost:8081/admin/`.

## Commandes utiles

| Action | Commande |
|---|---|
| Démarrer | `docker compose up -d` |
| Arrêter | `docker compose down` |
| Voir les journaux | `docker compose logs -f` |
| Mettre à jour après une modification du code | `docker compose up -d --build` |

## Données

- `./data/index.json` et `./data/planifications/*.json` sont sur l'hôte.
- Pour sauvegarder : copier le dossier `data` pendant que le conteneur est arrêté, ou sans arrêt si aucune réponse n'est en cours.
- Pour restaurer : arrêter le conteneur, remettre le dossier `data`, redémarrer.

## Changer le mot de passe admin

Modifier `ADMIN_PASSWORD` dans `.env`, puis :

```powershell
docker compose up -d
```

Le conteneur est recréé avec la nouvelle valeur.

## HTTPS et ilog.ch

Le conteneur écoute en HTTP sur le port 8080, publié sur le port 8081 de l'hôte. Pour `https://ilog.ch/`, placer devant lui un reverse proxy (Nginx, Traefik, IIS) qui gère le HTTPS et transmet vers `http://<hôte>:8081`. Le cookie de l'admin n'est marqué `Secure` que si la requête arrive en HTTPS, donc le proxy doit transmettre le protocole correctement.

## Dépannage

- **Erreur `ADMIN_PASSWORD`** : le fichier `.env` est absent ou la variable est vide.
- **Erreur d'écriture dans `data`** : vérifier les droits du dossier `data` sur l'hôte (Linux : l'utilisateur du conteneur doit pouvoir écrire).

## Installer sur un serveur

L'image est publiée automatiquement sur GitHub (GHCR) à chaque mise à jour de `main`, pour amd64 et arm64 (Raspberry Pi). Le serveur n'a donc besoin que de Docker et du dossier `deploy`.

1. Sur le serveur, cloner le dépôt :

```bash
git clone https://github.com/iLog-Sarl/PlanificationRdV.git
cd PlanificationRdV/deploy
```

2. Lancer l'installation (demande le mot de passe admin, crée `.env` et `data`) :

```bash
./install.sh
```

3. Dans Nginx Proxy Manager, créer un hôte pointant vers le serveur, port `8081` (ou la valeur de `PORT` dans `.env`).

Pour que le serveur puisse télécharger l'image sans connexion, rendre le paquet `planificationrdv` public dans GitHub (Packages), ou se connecter une fois avec `docker login ghcr.io`.

### Mettre à jour

```bash
cd PlanificationRdV/deploy
docker compose pull && docker compose up -d
```

Les données restent dans `deploy/data`.
