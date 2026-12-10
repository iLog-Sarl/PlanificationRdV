using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.HttpOverrides;
using PlanificationRdV;

// Interface web dans src/wwwroot (et non wwwroot/ à la racine).
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = Path.Combine("src", "wwwroot") });
builder.Configuration.AddJsonFile(Path.Combine(builder.Environment.ContentRootPath, "src", "appsettings.json"), optional: true, reloadOnChange: true);
// Les variables d'environnement (docker-compose : Admin__Password) doivent l'emporter sur appsettings.json.
builder.Configuration.AddEnvironmentVariables();
builder.Services.AddSingleton<Store>();
// Derrière Nginx Proxy Manager : lire Host, X-Forwarded-Proto et X-Forwarded-For transmis par le proxy.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
var app = builder.Build();

var store = app.Services.GetRequiredService<Store>();
var adminPassword = builder.Configuration["Admin:Password"] ?? "";

// Jeton de session aléatoire : il change à chaque démarrage du serveur (reconnexion nécessaire).
var sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

app.UseForwardedHeaders();
app.UseDefaultFiles();
app.UseStaticFiles();
// Routage après les fichiers statiques : sinon WebApplication le place en tête et la
// route publique « /{slug} » capte /admin/ avant que UseDefaultFiles ne serve
// admin/index.html (404). Les dossiers de wwwroot avec un index.html (admin, planing)
// passent donc avant les planifications : leurs noms sont réservés (ValidateSlug).
app.UseRouting();

// ---------- Authentification admin ----------

// Aperçu (?apercu=1) : l'admin connecté peut voir une planification non publiée.
bool CanView(Planif p, HttpContext ctx) =>
    PlanifStatus.Of(p, Store.Today()) != PlanifStatus.AVenir || (ctx.Request.Query.ContainsKey("apercu") && IsAdmin(ctx));

bool IsAdmin(HttpContext ctx) =>
    ctx.Request.Cookies.TryGetValue("adm", out var t) &&
    CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(t), Encoding.UTF8.GetBytes(sessionToken));

// Mot de passe courant : celui défini dans Settings s'il existe, sinon celui de la configuration.
async Task<bool> CheckPasswordAsync(string? given)
{
    var s = await store.ReadSettingsAsync();
    if (!string.IsNullOrEmpty(s.PasswordHash) && !string.IsNullOrEmpty(s.PasswordSalt))
        return VerifyPassword(given ?? "", s.PasswordSalt, s.PasswordHash);
    var expected = Encoding.UTF8.GetBytes(adminPassword);
    return expected.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given ?? ""), expected);
}

void SetAdminCookie(HttpContext ctx) => ctx.Response.Cookies.Append("adm", sessionToken, new CookieOptions
{
    HttpOnly = true,
    SameSite = SameSiteMode.Strict,
    Secure = ctx.Request.IsHttps,
});

app.MapPost("/api/login", async (LoginDto body, HttpContext ctx) =>
{
    if (!await CheckPasswordAsync(body.Password)) return Results.Unauthorized();
    SetAdminCookie(ctx);
    return Results.Ok();
});

// Changement du mot de passe admin : mot de passe actuel requis. Les autres sessions sont fermées.
app.MapPut("/api/admin/password", async (PasswordDto body, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    if (!await CheckPasswordAsync(body.Current)) return Results.BadRequest("Mot de passe actuel incorrect.");
    if (string.IsNullOrEmpty(body.New) || body.New.Length < 8) return Results.BadRequest("Le nouveau mot de passe doit comporter au moins 8 caractères.");

    var (hash, salt) = HashPassword(body.New);
    var s = await store.ReadSettingsAsync();
    s.PasswordHash = hash;
    s.PasswordSalt = salt;
    await store.WriteSettingsAsync(s);

    // Nouveau jeton de session : les autres navigateurs doivent se reconnecter.
    sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    SetAdminCookie(ctx);
    return Results.Ok();
});

// ---------- Admin : planifications ----------

app.MapGet("/api/admin/planifs", async (HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();

    var today = Store.Today();
    var list = new List<object>();
    foreach (var entry in await store.ReadIndexAsync())
    {
        var p = await store.ReadPlanAsync(entry.Id);
        if (p == null) continue;
        list.Add(new { p.Id, p.Slug, p.Name, p.PublishDate, p.EndDate, p.Editable, Status = PlanifStatus.Of(p, today) });
    }
    return Results.Ok(list);
});

app.MapPost("/api/admin/planifs", async (HttpContext ctx, CreateDto body) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();

    if (string.IsNullOrWhiteSpace(body.Name)) return Results.BadRequest("Le nom est obligatoire.");
    var dateErr = ValidateDates(body.PublishDate, body.EndDate);
    if (dateErr != null) return Results.BadRequest(dateErr);

    var slug = string.IsNullOrWhiteSpace(body.Slug) ? null : body.Slug.Trim().ToLowerInvariant();
    if (slug != null && ValidateSlug(slug) is string slugErr) return Results.BadRequest(slugErr);

    var plan = await store.CreateAsync(body.Name.Trim(), body.PublishDate!, body.EndDate!, slug);
    if (plan == null) return Results.BadRequest("Cet identifiant est déjà utilisé.");
    return Results.Created($"/api/admin/planifs/{plan.Id}", plan);
});

app.MapGet("/api/admin/planifs/{id}", async (string id, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();

    var p = await store.ReadPlanAsync(id);
    return p == null ? Results.NotFound() : Results.Ok(p);
});

app.MapPut("/api/admin/planifs/{id}", async (string id, PlanifUpdate body, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();

    var current = await store.ReadPlanAsync(id);
    if (current == null) return Results.NotFound();

    var today = Store.Today();
    if (!current.Editable)
    {
        // Figée : seule la date de publication peut être repoussée dans le futur, ce qui la rend à nouveau modifiable.
        if (!ValidDate(body.PublishDate, out var nouvelle) || nouvelle <= today)
            return Results.Conflict("Planification figée : la date de publication est atteinte. Repoussez-la dans le futur pour la modifier.");
        var dateErr = ValidateDates(body.PublishDate, body.EndDate);
        if (dateErr != null) return Results.BadRequest(dateErr);

        var moved = await store.ModifyAsync(id, plan => { plan.PublishDate = body.PublishDate; plan.EndDate = body.EndDate; });
        return moved == null ? Results.NotFound() : Results.Ok(moved);
    }

    var err = ValidateUpdate(body);
    if (err != null) return Results.BadRequest(err);
    if (!string.IsNullOrEmpty(body.Theme) && (await store.ReadThemesAsync()).Themes.All(x => x.Id != body.Theme))
        return Results.BadRequest("Thème inconnu.");
    if (!ValidDate(body.PublishDate, out var pub) || pub < today)
        return Results.BadRequest("La date de publication ne peut pas être dans le passé. La planification se fige à cette date, aujourd'hui compris.");

    var slug = string.IsNullOrWhiteSpace(body.Slug) ? current.Slug : body.Slug.Trim().ToLowerInvariant();
    if (slug != current.Slug)
    {
        if (ValidateSlug(slug) is string slugErr) return Results.BadRequest(slugErr);
        if (await store.SlugTakenAsync(slug, id)) return Results.BadRequest("Cet identifiant est déjà utilisé.");
    }

    var p = await store.ModifyAsync(id, plan => ApplyUpdate(plan, body, slug));
    return p == null ? Results.NotFound() : Results.Ok(p);
});

// URL de base déduite de l'adresse utilisée pour ouvrir l'admin (protocole et domaine).
app.MapGet("/api/admin/config", (HttpContext ctx) =>
    IsAdmin(ctx) ? Results.Ok(new { publicBaseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}/" }) : Results.Unauthorized());

// Suppression : seulement pour les planifications à venir (pas encore en cours ni terminées).
app.MapDelete("/api/admin/planifs/{id}", async (string id, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    var plan = await store.ReadPlanAsync(id);
    if (plan == null) return Results.NotFound();
    if (PlanifStatus.Of(plan, Store.Today()) != PlanifStatus.AVenir)
        return Results.Conflict("Seules les planifications à venir peuvent être supprimées.");
    await store.DeleteAsync(id);
    return Results.NoContent();
});

// ---------- Thèmes ----------

// Liste des thèmes et thème actif : lus par toutes les pages (pas d'authentification).
app.MapGet("/api/theme", async () =>
{
    var t = await store.ReadThemesAsync();
    var settings = await store.ReadSettingsAsync();
    return Results.Ok(new { active = ActiveTheme(t)?.Id ?? "", themes = t.Themes.Select(x => new { x.Id, x.Name, x.Colors }), fontScale = settings.FontScale });
});

app.MapGet("/api/admin/themes", async (HttpContext ctx) =>
    IsAdmin(ctx) ? Results.Ok(await store.ReadThemesAsync()) : Results.Unauthorized());

app.MapPost("/api/admin/themes", async (ThemeDto body, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    var name = (body.Name ?? "").Trim();
    if (name.Length == 0) return Results.BadRequest("Le nom du thème est obligatoire.");
    // Sans couleurs : le thème démarre avec les couleurs par défaut (et non celles du thème affiché).
    var colors = body.Colors == null ? ThemeDefaults.Create().Themes[0].Colors : ThemeDefaults.CheckColors(body.Colors);
    if (colors == null) return Results.BadRequest("Couleurs invalides.");
    var entry = new ThemeEntry { Id = Guid.NewGuid().ToString("N")[..8], Name = name, Colors = colors };
    await store.ModifyThemesAsync(t => t.Themes.Add(entry));
    return Results.Ok(entry);
});

app.MapPut("/api/admin/themes/{id}", async (string id, ThemeDto body, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    var current = (await store.ReadThemesAsync()).Themes.FirstOrDefault(x => x.Id == id);
    if (current == null) return Results.NotFound();
    var name = (body.Name ?? current.Name).Trim();
    if (name.Length == 0) return Results.BadRequest("Le nom du thème est obligatoire.");
    var colors = body.Colors == null ? current.Colors : ThemeDefaults.CheckColors(body.Colors);
    if (colors == null) return Results.BadRequest("Couleurs invalides.");
    await store.ModifyThemesAsync(t =>
    {
        var e = t.Themes.FirstOrDefault(x => x.Id == id);
        if (e != null) { e.Name = name; e.Colors = colors; }
    });
    return Results.Ok(new ThemeEntry { Id = id, Name = name, Colors = colors });
});

app.MapPost("/api/admin/themes/{id}/activate", async (string id, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    if ((await store.ReadThemesAsync()).Themes.All(x => x.Id != id)) return Results.NotFound();
    await store.ModifyThemesAsync(t => t.Active = id);
    return Results.Ok();
});

app.MapDelete("/api/admin/themes/{id}", async (string id, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    var t = await store.ReadThemesAsync();
    if (t.Themes.All(x => x.Id != id)) return Results.NotFound();
    if (t.Themes.Count <= 1) return Results.BadRequest("Il faut garder au moins un thème.");
    if (t.Active == id) return Results.BadRequest("Activez un autre thème avant de supprimer celui-ci.");
    await store.ModifyThemesAsync(x => x.Themes.RemoveAll(e => e.Id == id));
    return Results.NoContent();
});

// Réglages généraux : taille des textes.
app.MapGet("/api/admin/settings", async (HttpContext ctx) =>
    IsAdmin(ctx) ? Results.Ok(await store.ReadSettingsAsync()) : Results.Unauthorized());

app.MapPut("/api/admin/settings", async (AppSettings body, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Unauthorized();
    if (body.FontScale < 70 || body.FontScale > 130) return Results.BadRequest("La taille doit être comprise entre 70 et 130 %.");
    var settings = await store.ReadSettingsAsync();
    settings.FontScale = body.FontScale;
    await store.WriteSettingsAsync(settings);
    return Results.Ok(new { fontScale = settings.FontScale });
});

// ---------- Public ----------

app.MapGet("/api/planifs/{slug}", async (string slug, HttpContext ctx) =>
{
    var p = await store.FindBySlugAsync(slug);
    if (p == null || !CanView(p, ctx)) return Results.NotFound();

    // Couleurs du thème choisi pour cette planification (null : thème du site).
    var planTheme = (await store.ReadThemesAsync()).Themes.FirstOrDefault(x => x.Id == p.Theme);
    return Results.Ok(new
    {
        p.Slug, p.Title, p.Comment, p.PublishDate, p.EndDate,
        Status = PlanifStatus.Of(p, Store.Today()),
        p.Invitees, p.OpenList, p.Hybrid, p.Slots, p.Options, p.Responses,
        themeColors = planTheme?.Colors,
    });
});

app.MapPost("/api/planifs/{slug}/reponses", async (string slug, ResponseInput body) =>
{
    var found = await store.FindBySlugAsync(slug);
    if (found == null) return Results.NotFound();

    if (PlanifStatus.Of(found, Store.Today()) != PlanifStatus.EnCours)
        return Results.Problem("Les réponses ne sont pas ouvertes pour cette planification.", statusCode: 403);

    var name = (body.Name ?? "").Trim();
    if (name.Length == 0 || name.Length > 60) return Results.BadRequest("Nom invalide.");

    if (!found.OpenList)
    {
        var invitee = found.Invitees.FirstOrDefault(i => string.Equals(i, name, StringComparison.OrdinalIgnoreCase));
        if (invitee == null)
            return Results.Problem("Ce nom ne figure pas dans la liste des invités.", statusCode: 403);
        name = invitee;
    }

    // Ne garde que les créneaux et options qui existent encore.
    var slotIds = found.Slots.Select(s => s.Id).ToHashSet();
    var optionKeys = found.Options.Select(o => o.Key).ToHashSet();
    var answers = body.Answers
        .Where(kv => slotIds.Contains(kv.Key) && optionKeys.Contains(kv.Value))
        .ToDictionary(kv => kv.Key, kv => kv.Value);

    await store.ModifyAsync(found.Id, plan =>
    {
        plan.Responses.RemoveAll(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        plan.Responses.Add(new Response { Name = name, Answers = answers });
    });
    return Results.Ok();
});

// Racine du site : mène à l'admin. Redirection temporaire (302), que les navigateurs
// ne mémorisent pas : une page d'accueil pourra la remplacer plus tard.
app.MapGet("/", () => Results.Redirect("/admin/"));

// Page publique : même fichier HTML pour tous les identifiants.
app.MapGet("/{slug}", async (string slug, HttpContext ctx) =>
{
    var p = await store.FindBySlugAsync(slug);
    if (p == null || !CanView(p, ctx)) return Results.NotFound();

    return Results.File(Path.Combine(app.Environment.WebRootPath, "planing", "index.html"), "text/html; charset=utf-8");
});

app.Run();

// ---------- Outils ----------

static (string hash, string salt) HashPassword(string password)
{
    var salt = RandomNumberGenerator.GetBytes(16);
    var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100000, HashAlgorithmName.SHA256, 32);
    return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
}

static bool VerifyPassword(string password, string saltB64, string hashB64)
{
    var actual = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(saltB64), 100000, HashAlgorithmName.SHA256, 32);
    return CryptographicOperations.FixedTimeEquals(actual, Convert.FromBase64String(hashB64));
}

static ThemeEntry? ActiveTheme(ThemeFile t) =>
    t.Themes.FirstOrDefault(x => x.Id == t.Active) ?? t.Themes.FirstOrDefault();

static bool ValidDate(string? s, out DateOnly d) =>
    DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);

static string? ValidateDates(string? publish, string? end)
{
    if (!ValidDate(publish, out var pub)) return "Date de publication invalide.";
    if (!ValidDate(end, out var fin)) return "Date de fin invalide.";
    if (fin < pub) return "La date de fin doit être après la date de publication.";
    return null;
}

static string? ValidateUpdate(PlanifUpdate u)
{
    if (string.IsNullOrWhiteSpace(u.Name)) return "Le nom est obligatoire.";
    var dateErr = ValidateDates(u.PublishDate, u.EndDate);
    if (dateErr != null) return dateErr;
    if (u.Slots.Any(s => !ValidDate(s.Date, out _))) return "Une date de créneau est invalide.";
    if (u.Slots.Any(s => !string.IsNullOrEmpty(s.Time) &&
        !TimeOnly.TryParseExact(s.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
        return "Une heure est invalide (format HH:mm).";
    var opts = u.Options ?? new List<ResponseOption>();
    if (opts.Count == 0) return "Il faut au moins une option de réponse.";
    if (opts.Any(o => string.IsNullOrWhiteSpace(o.Key) || string.IsNullOrWhiteSpace(o.Label)))
        return "Chaque option doit avoir un nom et un code.";
    if (opts.Select(o => o.Key.Trim()).Distinct().Count() != opts.Count)
        return "Les codes des options doivent être uniques.";
    if (opts.Any(o => o.Kind is not ("refus" or "simple" or "complexe")))
        return "Type d'option inconnu.";
    if (!opts.Any(o => o.Kind == "refus")) return "Il faut au moins une option de refus.";
    var simples = opts.Where(o => o.Kind == "simple").ToList();
    if (simples.Count == 0) return "Il faut au moins une option simple.";
    if (simples.Any(o => o.Weight < 1)) return "Le poids d'une option simple doit être un entier de 1 ou plus.";
    var simpleKeys = simples.Select(o => o.Key.Trim()).ToHashSet();
    foreach (var c in opts.Where(o => o.Kind == "complexe"))
    {
        var parts = (c.Parts ?? new List<string>()).Select(k => k.Trim()).ToList();
        if (parts.Count == 0) return $"L'option complexe « {c.Label} » doit combiner au moins une option simple.";
        if (parts.Any(k => !simpleKeys.Contains(k))) return $"L'option complexe « {c.Label} » contient une option simple inconnue.";
    }
    return null;
}

static string? ValidateSlug(string s)
{
    if (!Regex.IsMatch(s, @"^[a-z0-9](?:[a-z0-9-]{1,62}[a-z0-9])?$"))
        return "Identifiant : 3 à 64 caractères, lettres minuscules sans accents, chiffres et tirets (ni au début ni à la fin).";
    // Dossiers de wwwroot et préfixe de l'API : ces adresses ne mènent pas à une planification.
    if (s is "admin" or "api" or "assets" or "planing") return "Cet identifiant est réservé.";
    return null;
}

static void ApplyUpdate(Planif p, PlanifUpdate u, string slug)
{
    p.Name = u.Name.Trim();
    p.Slug = slug;
    p.PublishDate = u.PublishDate;
    p.EndDate = u.EndDate;
    p.Title = u.Title.Trim();
    p.Comment = u.Comment;
    p.Theme = u.Theme ?? "";
    p.OpenList = u.OpenList;
    p.Hybrid = u.Hybrid && u.OpenList;
    p.Invitees = u.Invitees.Select(x => x.Trim()).Where(x => x.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    p.Slots = u.Slots.Select(s => new Slot
    {
        Id = string.IsNullOrEmpty(s.Id) ? "s" + Guid.NewGuid().ToString("N")[..8] : s.Id,
        Date = s.Date,
        Time = s.Time ?? "",
    }).ToList();
    p.Options = (u.Options ?? new List<ResponseOption>()).Select(o => new ResponseOption
    {
        Key = o.Key.Trim(),
        Label = o.Label.Trim(),
        Kind = o.Kind,
        Weight = o.Kind == "simple" ? o.Weight : 0,
        Parts = o.Kind == "complexe" ? (o.Parts ?? new List<string>()).Select(k => k.Trim()).ToList() : new List<string>(),
    }).ToList();

    // Retire les réponses qui ne correspondent plus à un créneau ou à une option existants.
    var slotIds = p.Slots.Select(s => s.Id).ToHashSet();
    var optionKeys = p.Options.Select(o => o.Key).ToHashSet();
    foreach (var r in p.Responses)
    {
        var obsolete = r.Answers.Where(kv => !slotIds.Contains(kv.Key) || !optionKeys.Contains(kv.Value))
            .Select(kv => kv.Key).ToList();
        foreach (var k in obsolete) r.Answers.Remove(k);
    }
}

record LoginDto(string? Password);
record PasswordDto(string? Current, string? New);
record ThemeDto(string? Name, Dictionary<string, string>? Colors);
record CreateDto(string? Name, string? PublishDate, string? EndDate, string? Slug);
