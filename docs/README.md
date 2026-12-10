# PlanificationRdV

Petite application ASP.NET Core (.NET 10) pour organiser des rendez-vous ou réunions avec sondage de disponibilités.

- **Admin** (`/admin/`) : créer une planification et la gérer. Elle est modifiable jusqu'à sa date de publication.
- **Public** (`/{identifiant}`) : chaque invité indique ses disponibilités.
- **Stockage** : fichiers JSON, sans base de données.

## Documentation

| Fichier | Contenu |
|---|---|
| `docs/README.md` | Vue d'ensemble, installation, démarrage |
| `docs/DONNEES.md` | Format des fichiers JSON |
| `docs/API.md` | Points d'accès de l'API |
| `docs/DEPLOIEMENT.md` | Mise en production sur ilog.ch |

## Installation (développement)

Prérequis : .NET 10 SDK.

```powershell
cd D:\iLog\PlanificationRdV
dotnet run
```

Puis ouvrir `https://localhost:xxxx/admin/` (le port s'affiche au démarrage).

## Configuration

Fichier `src\appsettings.json` :

| Clé | Rôle |
|---|---|
| `Admin:Password` | Mot de passe de la page d'admin. **À changer avant mise en production.** |
| `Storage:Path` | Dossier des fichiers JSON (`data` par défaut, relatif au projet). |

## Statuts des planifications

Calculés à partir des dates, dans le fuseau `Europe/Zurich` :

- **À venir** : aujourd'hui est avant la date de publication.
- **En cours** : entre la date de publication et la date de fin incluses.
- **Terminée** : après la date de fin.

Une planification est visible du public à partir de sa date de publication. Les réponses ne sont acceptées que lorsqu'elle est « En cours ».

## État du projet

- [x] Structure du projet et documentation de base
- [x] Modèles de données (`Models.cs`) — voir `docs/DONNEES.md`
- [x] Stockage JSON sous verrou (`Storage.cs`) — index, création avec identifiant unique, modification
- [x] API et règles métier (`Program.cs`) — voir `docs/API.md`
- [x] Pages admin (`src/wwwroot/admin/`) : connexion, création, liste triée, édition
- [x] Page publique (`src/wwwroot/planing/`) : réponses des invités, résultats
- [x] Documentation de déploiement (`docs/DEPLOIEMENT.md`)
- [ ] Compilation et tests (SDK .NET non disponible dans l'environnement de construction)

- [x] Docker : `Dockerfile`, `docker-compose.yml`, `docs/DOCKER.md`
