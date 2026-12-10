# API

Toutes les dates sont au format `yyyy-MM-dd`, les heures `HH:mm`. Les réponses sont en JSON.

## Authentification admin

L'admin se connecte une fois ; le serveur renvoie un cookie de session `adm` (HttpOnly, SameSite=Strict). Ce cookie est requis pour toutes les routes `/api/admin/...`. Sans lui, la réponse est `401`.

Le cookie est valable jusqu'au redémarrage du serveur : après un redémarrage, il faut se reconnecter.

### POST /api/login

```json
{ "password": "..." }
```

- `200` : connecté.
- `401` : mot de passe incorrect (ou `Admin:Password` vide).

## Admin

### GET /api/admin/planifs

Liste toutes les planifications, avec leur statut calculé (`a_venir`, `en_cours`, `terminee`). La page admin la trie selon ce statut.

### POST /api/admin/planifs

Crée une planification, modifiable jusqu'à sa date de publication.

```json
{ "name": "Comité janvier", "publishDate": "2027-01-04", "endDate": "2027-01-15", "slug": "comite-janvier" }
```

- `slug` facultatif : identifiant de l'URL. Vide : généré automatiquement.
- `201` : planification créée, avec son identifiant d'URL (`slug`).
- `400` : nom vide, date invalide, fin avant publication, identifiant invalide ou déjà utilisé.

### GET /api/admin/planifs/{id}

Renvoie la planification complète (y compris les réponses). `404` si inconnue.

### PUT /api/admin/planifs/{id}

Modifie le contenu. Les réponses existantes sont conservées, sauf celles qui pointent vers un créneau ou une option supprimés.

```json
{
  "name": "Comité janvier",
  "slug": "comite-janvier",
  "publishDate": "2027-01-04",
  "endDate": "2027-01-15",
  "title": "Réunion du comité",
  "comment": "Ordre du jour : budget.",
  "invitees": ["Michel", "Marion"],
  "openList": false,
  "slots": [{ "id": "", "date": "2027-01-12", "time": "18:30" }],
  "options": [
    { "key": "both", "label": "Les deux" },
    { "key": "presence", "label": "Présentiel" },
    { "key": "distance", "label": "À distance" },
    { "key": "non", "label": "Pas possible" }
  ]
}
```

- `id` vide : un identifiant est créé.
- `slug` vide : l'identifiant actuel est conservé.
- Une planification est modifiable jusqu'à sa date de publication. Ensuite elle est figée : seule `publishDate` peut être repoussée dans le futur, ce qui la rend à nouveau modifiable (`409` sinon).
- Pour une planification modifiable, `publishDate` doit être après aujourd'hui (`400` sinon).
- `400` : validation (nom, dates, heure, options en double, etc.).

## Public

### GET /api/planifs/{slug}

Renvoie le contenu public et les réponses. `404` si la planification n'existe pas ou n'est pas encore visible (avant sa date de publication).

### POST /api/planifs/{slug}/reponses

Enregistre ou remplace la réponse d'un invité. Une seule réponse par nom (sans tenir compte de la casse).

```json
{ "name": "Michel", "answers": { "s1": "both", "s2": "non" } }
```

Règles :

- `403` si la planification n'est pas « En cours » (avant la publication ou après la fin).
- Si `openList` est `false`, le nom doit figurer dans `invitees` (`403` sinon). Le nom est alors remplacé par la version exacte de la liste.
- Si `openList` est `true`, n'importe quel nom de 1 à 60 caractères est accepté (mode ouvert ou hybride).
- Les créneaux et options inconnus sont ignorés.

## Racine

`GET /` redirige vers `/admin/` (`302`, redirection temporaire).

## Page publique

`GET /{slug}` renvoie la page HTML (`src/wwwroot/planing/index.html`). Elle lit ensuite `/api/planifs/{slug}`. Renvoie `404` si la planification n'est pas encore visible.
