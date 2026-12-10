namespace PlanificationRdV;

// Une date/heure proposée dans le sondage.
public class Slot
{
    public string Id { get; set; } = "";
    public string Date { get; set; } = "";   // yyyy-MM-dd
    public string Time { get; set; } = "";   // HH:mm ou vide
}

// Une option de réponse (ex. "presence" -> "Présentiel").
public class ResponseOption
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string Kind { get; set; } = "simple";      // "refus", "simple" ou "complexe"
    public int Weight { get; set; } = 1;              // simple : entier >= 1 ; refus : 0 ; complexe : non utilisé
    public List<string> Parts { get; set; } = new();  // complexe : clés des options simples combinées
}

// La réponse d'un invité : pour chaque créneau, la clé d'option choisie.
public class Response
{
    public string Name { get; set; } = "";
    public Dictionary<string, string> Answers { get; set; } = new();
}

// Une planification complète (fichier data/planifications/{id}.json).
public class Planif
{
    public string Id { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";          // nom interne (admin)
    public string PublishDate { get; set; } = "";   // yyyy-MM-dd
    public string EndDate { get; set; } = "";       // yyyy-MM-dd
    // Modifiable tant que la date de publication n'est pas atteinte (calculé, non stocké).
    public bool Editable => DateOnly.TryParse(PublishDate, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) && d > Store.Today();

    public string Title { get; set; } = "";         // titre public
    public string Comment { get; set; } = "";
    public string Theme { get; set; } = "";         // id du thème de la grille ; vide = thème du site
    public List<string> Invitees { get; set; } = new();
    public bool OpenList { get; set; }              // true = n'importe qui peut répondre
    public bool Hybrid { get; set; }                // true (avec OpenList) = invités proposés, mais saisie libre aussi
    public List<Slot> Slots { get; set; } = new();
    public List<ResponseOption> Options { get; set; } = DefaultOptions();
    public List<Response> Responses { get; set; } = new();

    public static List<ResponseOption> DefaultOptions() => new()
    {
        new() { Key = "refus", Label = "Refusé", Kind = "refus", Weight = 0 },
        new() { Key = "presence", Label = "Présentiel", Kind = "simple", Weight = 1 },
        new() { Key = "distance", Label = "À distance", Kind = "simple", Weight = 1 },
        new() { Key = "both", Label = "Les deux", Kind = "complexe", Parts = new() { "presence", "distance" } },
    };

    // Schéma des options : 0 = anciens fichiers (sans type ni poids), 2 = actuel.
    public int Schema { get; set; }

    // Convertit les anciennes options (Les deux / Présentiel / À distance / Pas possible) vers le nouveau modèle.
    public void NormalizeOptions()
    {
        if (Schema >= 2) return;
        foreach (var o in Options)
        {
            if (o.Key == "non") { o.Kind = "refus"; o.Weight = 0; }
            else if (o.Key == "both")
            {
                o.Kind = "complexe";
                o.Parts = new List<string> { "presence", "distance" }.Where(k => Options.Any(x => x.Key == k)).ToList();
            }
            else { o.Kind = "simple"; o.Weight = 1; }
        }
        Schema = 2;
    }
}

// Une ligne de l'index (data/index.json) : lien entre identifiant d'URL et planification.
public class IndexEntry
{
    public string Id { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
}

// Données envoyées par l'admin lors de la modification.
public class PlanifUpdate
{
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";        // identifiant d'URL (vide = inchangé)
    public string PublishDate { get; set; } = "";
    public string EndDate { get; set; } = "";
    public string Title { get; set; } = "";
    public string Comment { get; set; } = "";
    public string Theme { get; set; } = "";
    public List<string> Invitees { get; set; } = new();
    public bool OpenList { get; set; }
    public bool Hybrid { get; set; }
    public List<Slot> Slots { get; set; } = new();
    public List<ResponseOption> Options { get; set; } = new();
}

// Données envoyées par un invité pour répondre.
public class ResponseInput
{
    public string Name { get; set; } = "";
    public Dictionary<string, string> Answers { get; set; } = new();
}

public static class PlanifStatus
{
    public const string AVenir = "a_venir";
    public const string EnCours = "en_cours";
    public const string Terminee = "terminee";

    public static string Of(Planif p, DateOnly today)
    {
        var start = DateOnly.Parse(p.PublishDate);
        var end = DateOnly.Parse(p.EndDate);
        if (today < start) return AVenir;
        if (today > end) return Terminee;
        return EnCours;
    }
}

// Réglages généraux du site (settings.json) : taille des textes en pourcentage.
public class AppSettings
{
    public int FontScale { get; set; } = 100;

    // Mot de passe admin changé depuis Settings : hash PBKDF2 et sel (base64). Absents : celui de la configuration.
    public string? PasswordHash { get; set; }
    public string? PasswordSalt { get; set; }
}

// Thème : couleurs des parties de la page (clés : bg, surface, text, accent, border, hover).
public class ThemeEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<string, string> Colors { get; set; } = new();
}

// Fichier themes.json : liste des thèmes et thème actif (appliqué à toutes les pages).
public class ThemeFile
{
    public string Active { get; set; } = "";
    public List<ThemeEntry> Themes { get; set; } = new();
}

public static class ThemeDefaults
{
    public static readonly string[] Keys = { "bg", "surface", "text", "accent", "border", "hover", "menuBg", "menuText" };

    public static ThemeFile Create() => new()
    {
        Active = "vert",
        Themes = new List<ThemeEntry>
        {
            Make("vert", "Vert forêt", "#eef7f1", "#ffffff", "#0f2a1a", "#16803f", "#bfdccb", "#dcf2e4"),
            Make("ocean", "Bleu océan", "#e9f1ff", "#ffffff", "#0b1d44", "#1d4ed8", "#b3c9f2", "#d6e4ff"),
            Make("terre", "Terracotta", "#fdf0e4", "#fffaf5", "#3b1a08", "#c2410c", "#f0c9ab", "#fde4d0"),
            Make("violet", "Violet", "#f1ebff", "#ffffff", "#22104a", "#6d28d9", "#cbb8f2", "#e8dcff"),
        },
    };

    static ThemeEntry Make(string id, string name, string bg, string surface, string text, string accent, string border, string hover) => new()
    {
        Id = id,
        Name = name,
        Colors = new Dictionary<string, string>
        {
            ["bg"] = bg, ["surface"] = surface, ["text"] = text,
            ["accent"] = accent, ["border"] = border, ["hover"] = hover,
            ["menuBg"] = surface, ["menuText"] = text,
        },
    };

    // Ajoute les couleurs de menu manquantes aux thèmes enregistrés avant leur ajout (reprennent carte et texte).
    public static void Normalize(ThemeFile t)
    {
        foreach (var th in t.Themes)
        {
            th.Colors ??= new Dictionary<string, string>();
            if (!th.Colors.ContainsKey("menuBg") && th.Colors.TryGetValue("surface", out var surface)) th.Colors["menuBg"] = surface;
            if (!th.Colors.ContainsKey("menuText") && th.Colors.TryGetValue("text", out var text)) th.Colors["menuText"] = text;
        }
    }

    // Retourne les couleurs normalisées (hex en minuscules) ou null si une partie manque ou n'est pas #rrggbb.
    public static Dictionary<string, string>? CheckColors(Dictionary<string, string>? c)
    {
        if (c == null) return null;
        var res = new Dictionary<string, string>();
        foreach (var k in Keys)
        {
            if (!c.TryGetValue(k, out var v) || !System.Text.RegularExpressions.Regex.IsMatch(v ?? "", "^#[0-9a-fA-F]{6}$")) return null;
            res[k] = v!.ToLowerInvariant();
        }
        return res;
    }
}
