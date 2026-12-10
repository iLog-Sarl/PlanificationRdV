# Données (fichiers JSON)

Les données sont stockées dans le dossier `Storage:Path` (par défaut `data/`, relatif au projet).

```
data/
├── index.json                  # liens identifiant d'URL <-> planification
└── planifications/
    ├── 3f2c9a...json           # une planification (contenu + réponses)
    └── 7b1d04...json
```

Les noms de propriétés sont en camelCase. Les dates sont au format `yyyy-MM-dd`, les heures `HH:mm`.

## index.json

Liste des planifications, sert à retrouver une planification à partir de son identifiant d'URL.

```json
[
  { "id": "3f2c9a1e...", "slug": "k7mq2xbt", "name": "Comité makerspace - janvier" }
]
```

| Champ | Rôle |
|---|---|
| `id` | Identifiant interne, nom du fichier de la planification. |
| `slug` | Partie `xxxx` de l'URL `https://ilog.ch/xxxx`. Unique, en minuscules : 3 à 64 caractères, lettres, chiffres et tirets (sans tiret au début ni à la fin). Les valeurs `admin`, `api`, `assets` et `planing` sont réservées. Choisi par l'admin ou généré. Modifiable jusqu'à la date de publication. |
| `name` | Nom interne, pour l'affichage de l'admin. |

## planifications/{id}.json

```json
{
  "id": "3f2c9a1e...",
  "slug": "k7mq2xbt",
  "name": "Comité makerspace - janvier",
  "publishDate": "2027-01-04",
  "endDate": "2027-01-15",
  "title": "Réunion du comité",
  "comment": "Ordre du jour : budget et local.",
  "invitees": ["Michel", "Marion"],
  "openList": false,
  "slots": [
    { "id": "s1", "date": "2027-01-12", "time": "18:30" },
    { "id": "s2", "date": "2027-01-13", "time": "" }
  ],
  "options": [
    { "key": "both", "label": "Les deux" },
    { "key": "presence", "label": "Présentiel" },
    { "key": "distance", "label": "À distance" },
    { "key": "non", "label": "Pas possible" }
  ],
  "responses": [
    { "name": "Michel", "answers": { "s1": "both", "s2": "non" } }
  ]
}
```

| Champ | Rôle |
|---|---|
| `publishDate` / `endDate` | Période pendant laquelle la planification est ouverte aux réponses (dates incluses). Définit le statut. `publishDate` est aussi la date de visibilité publique et de figement : avant, la planification est modifiable (`editable` dans l'API, calculé, non stocké) ; à partir de cette date, elle est figée. |
| `title` / `comment` | Texte affiché au public. |
| `invitees` | Liste des invités. Utilisée seulement si `openList` est `false`. |
| `openList` | `true` : n'importe qui peut répondre et ajouter son nom. `false` : seuls les invités peuvent répondre. |
| `hybrid` | Avec `openList` à `true` : la page propose la liste des invités, plus « Autre personne… » pour saisir un nom libre. Sans effet si `openList` est `false`. |
| `slots` | Dates et heures possibles. `time` peut être vide. |
| `options` | Options de réponse modifiables. Par défaut : Les deux, Présentiel, À distance, Pas possible. |
| `responses` | Réponses reçues. Une réponse par nom (sans tenir compte de la casse). |
| `answers` | Pour chaque `slot.id`, la `key` d'option choisie. Une case absente vaut « --- » (pas encore répondu). |

## Règles

- Quand un créneau ou une option est supprimé dans l'admin, les réponses qui s'y rapportent sont retirées.
- L'écriture se fait fichier par fichier, dans un fichier temporaire puis renommé, pour éviter un fichier cassé en cas d'arrêt brutal.
- Les accès en écriture sont sérialisés par le serveur : deux réponses simultanées ne se perdent pas.
- Une sauvegarde régulière du dossier `data/` est recommandée.
