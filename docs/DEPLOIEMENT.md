# Déploiement

## Prérequis

- .NET 10 Runtime (ou SDK pour la compilation).
- Accès en HTTPS (obligatoire pour que le cookie admin soit `Secure`).
- Un dossier accessible en écriture pour les fichiers JSON (`Storage:Path`).

## Publication

```powershell
dotnet publish -c Release -o C:\inetpub\planing
```

Sous Linux (Docker ou Nginx en proxy), même commande avec `-o /opt/planing`, puis, depuis ce dossier :

```bash
cd /opt/planing && dotnet PlanificationRdV.dll
```

Le programme cherche `src/appsettings.json`, `src/wwwroot/` et `data/` par rapport au dossier de l'application (celui de `PlanificationRdV.dll`) : le dossier courant n'a pas d'importance.

Le serveur écoute sur le port défini par Kestrel (voir `ASPNETCORE_URLS`). Un reverse proxy (Nginx, IIS) doit transmettre `https://ilog.ch/` (grilles, admin et API) vers ce port.

## Avant la mise en production

1. Changer `Admin:Password` dans `appsettings.json` (ou via variable d'environnement `Admin__Password`, préférable pour ne pas le garder dans le fichier).
2. Le lien public est déduit de l'adresse utilisée pour ouvrir l'admin. Le reverse proxy (Nginx Proxy Manager) doit donc transmettre `Host` et `X-Forwarded-Proto`, ce qu'il fait par défaut.
3. Définir `Storage:Path` sur un dossier hors du dossier de l'application, pour que les déploiements ne l'écrasent pas.
4. Prévoir une sauvegarde quotidienne de ce dossier (voir `DONNEES.md`).

## Mise à jour

Arrêter le service, copier les nouveaux fichiers en gardant le dossier de données, redémarrer. Les administrateurs doivent se reconnecter après un redémarrage.
