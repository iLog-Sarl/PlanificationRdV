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

L'image est publiée sur Docker Hub, `mib314/planificationrdv`, pour amd64 et arm64 (Raspberry Pi) ; voir [Publication de l'image](#publication-de-limage). Le serveur n'a donc besoin que de Docker et du dossier `deploy`.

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

Le dépôt Docker Hub est public : le serveur télécharge l'image sans connexion. S'il devient privé, se connecter une fois sur le serveur avec `docker login` (jeton Docker Hub en lecture seule).

### Mettre à jour

```bash
cd PlanificationRdV/deploy
docker compose pull && docker compose up -d
```

Les données restent dans `deploy/data`. Pour revenir à une version précise, remplacer `latest` par `sha-<commit>` dans `deploy/docker-compose.yml`, puis `docker compose up -d`.

## Publication de l'image

Le workflow GitHub `.github/workflows/docker-image.yml` construit l'image pour amd64 et arm64 et la publie à deux endroits :

- Docker Hub : `mib314/planificationrdv` (image utilisée par `deploy/`) ;
- GitHub : `ghcr.io/ilog-sarl/planificationrdv` (même image ; sans connexion seulement si le paquet `planificationrdv` est rendu public dans GitHub, Packages).

| Événement | Tags publiés |
|---|---|
| Push sur `main` | `latest`, `sha-<commit>` |
| Tag Git `vX.Y.Z` | `X.Y.Z`, `X.Y`, `sha-<commit>` |
| Pull request | aucun : construction seule, pour vérifier |

Relance à la main : onglet Actions du dépôt, « Image Docker », « Run workflow ». Pour une version : `git tag v1.0.0 && git push origin v1.0.0`.

Prérequis, une seule fois : un jeton d'accès Docker Hub du compte `mib314` (Account settings, Personal access tokens, droits *Read & Write*), enregistré dans le secret `DOCKERHUB_TOKEN` du dépôt GitHub (Settings, Secrets and variables, Actions), par exemple avec `gh secret set DOCKERHUB_TOKEN -R iLog-Sarl/PlanificationRdV`. GHCR utilise le jeton automatique de GitHub, rien à configurer.

La compilation .NET tourne sur l'architecture de la machine de build (`--platform=$BUILDPLATFORM` dans le `Dockerfile`) : le DLL produit est portable, seule l'étape d'exécution est propre à chaque architecture.
