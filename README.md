# PlanificationRdV

Application web pour planifier une réunion : l'organisateur propose des dates et des horaires, les invités indiquent leurs disponibilités, et l'application calcule les meilleures dates.

Développée par iLog Sàrl avec ASP.NET Core 10 et stockage en fichiers JSON, sans base de données.

## Fonctionnalités

### Pour l'organisateur (admin)

- **Gestion des planifications** : liste regroupée en *en cours*, *à venir* et *terminées*. Double-cliquer sur une ligne ouvre la planification.
- **Création** : nom, date de publication, date de fin, identifiant d'URL (facultatif, généré sinon).
- **Édition** : titre et commentaire publics, liste des invités, dates et horaires proposés, options de réponse, dates de publication et de fin.
- **Qui peut répondre** :
  - *invités* : seules les personnes de la liste ;
  - *ouvert* : n'importe qui, en saisissant son nom ;
  - *hybride* : la liste des invités, plus « Autre personne… ».
- **Options de réponse** :
  - *refus* : par défaut « Refusé », poids toujours 0 ;
  - *simples* : par défaut « Présentiel » et « À distance », avec un poids entier d'au moins 1 ;
  - *complexes* : combinent plusieurs options simples, par exemple « Les deux » ; chacune donne des points à toutes les options simples qu'elle contient.
- **Aperçu** : « Voir » ouvre la page telle qu'elle sera publiée. Une fois la planification en cours, « Voir » ouvre la page publique réelle.
- **Settings** :
  - **Thèmes** : création, sélection, modification des couleurs (fond, cartes, texte, accent, bordures, survol, menu) avec un exemple en direct ;
  - **Taille des textes** : de 70 % à 130 %, pour tout le site ;
  - **URL de base** : affichée, mais déduite de l'adresse utilisée.

### Pour les invités (page publique)

- Une grille de réponses par date et horaire ; chaque choix est enregistré tout de suite.
- Le nom est demandé avant de répondre, et les choix restent désactivés tant qu'il manque.
- Résultats mis à jour en direct, avant l'envoi :
  - **Meilleurs résultats** : dates classées par points, puis par nombre de refus ;
  - **Dates par option simple** : classement des dates pour chaque option ;
  - **Détail par personne** : les réponses de chacun.

### Cycle de vie des planifications

Le statut se calcule à partir des dates, dans le fuseau Europe/Zurich :

| Statut | Condition | Réponses |
|---|---|---|
| À venir | le jour est avant la date de publication | fermées |
| En cours | le jour est entre la date de publication et la date de fin | ouvertes |
| Terminée | le jour est après la date de fin | fermées |

Une planification est **modifiable jusqu'à sa date de publication** (ce jour-là inclus). À partir de cette date, elle est figée. Repousser la date de publication dans le futur la rend de nouveau modifiable.

## Installation rapide avec Docker

1. Copier `.env.example` en `.env` et définir le mot de passe admin :

   ```
   ADMIN_PASSWORD=un-mot-de-passe-solide
   ```

2. Lancer le conteneur :

   ```powershell
   docker compose up -d --build
   ```

3. Ouvrir l'admin sur `http://localhost:8081/admin/`.

Les données sont dans `./data` (fichiers JSON, sauvegarde simple par copie du dossier). Le port 8081 de l'hôte correspond au port 8080 du conteneur.

En production, placer un reverse proxy devant l'application (par exemple Nginx Proxy Manager). Il doit transmettre `Host` et `X-Forwarded-Proto`, et l'URL des liens publics est alors déduite automatiquement.

## Développement local

Prérequis : .NET SDK 10.

```powershell
dotnet run
```

Le mot de passe admin se règle dans `src/appsettings.json` (`Admin:Password`) ou par la variable d'environnement `Admin__Password`. La valeur par défaut `CHANGEZ-MOI` doit être remplacée avant toute mise en service.

## Structure du projet

```
.github/workflows/        docker-image.yml : publie l'image (Docker Hub et GHCR)
PlanificationRdV.csproj   projet .NET (racine)
Dockerfile                image multi-étapes (SDK puis runtime)
docker-compose.yml        service, port et volume de données
.env.example              modèle du fichier .env (mot de passe admin)
src/
  Program.cs              API et routage
  Models.cs               modèles : planification, options, thèmes, réglages
  Storage.cs              lecture et écriture des fichiers JSON
  appsettings.json        configuration par défaut
  wwwroot/
    admin/                admin : liste, édition, Settings
    planing/              grille publique
    assets/               styles et script communs (thème, menu, mode nuit)
docs/
  README.md               présentation détaillée
  API.md                  routes de l'API
  DONNEES.md              fichiers JSON et champs
  DEPLOIEMENT.md          mise en service sur Windows ou Linux
  DOCKER.md               conteneur, port et reverse proxy
```

Le dossier `data/` (fichiers JSON) n'est pas versionné.

## Sécurité

- Le cookie de session admin est `HttpOnly` et `SameSite=Strict`. Il est marqué `Secure` quand la requête arrive en HTTPS, y compris derrière un reverse proxy.
- La session est un jeton aléatoire, renouvelé à chaque démarrage du serveur.
- Les en-têtes `X-Forwarded-*` sont acceptés depuis n'importe quelle source. Il faut donc que seul le reverse proxy puisse joindre le port de l'application.
- Il n'y a pas encore de limitation des tentatives de connexion.

## Documentation

Les détails sont dans le dossier [`docs/`](docs/README.md) : API, format des données, déploiement et Docker.

## Licence

Usage interne iLog Sàrl. Aucune licence publique n'est accordée pour l'instant.
