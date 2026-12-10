using System.Text.Json;

namespace PlanificationRdV;

// Lecture et écriture des fichiers JSON (index.json et planifications/{id}.json).
public class Store
{
    private readonly string _root;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private const string SlugChars = "abcdefghjkmnpqrstuvwxyz23456789"; // sans caractères ambigus

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public Store(IConfiguration config, IWebHostEnvironment env)
    {
        var path = config["Storage:Path"] ?? "data";
        _root = Path.IsPathRooted(path) ? path : Path.Combine(env.ContentRootPath, path);
        Directory.CreateDirectory(Path.Combine(_root, "planifications"));
    }

    private string IndexFile => Path.Combine(_root, "index.json");
    private string ThemesFile => Path.Combine(_root, "themes.json");
    private string SettingsFile => Path.Combine(_root, "settings.json");

    public async Task<AppSettings> ReadSettingsAsync()
    {
        if (!File.Exists(SettingsFile)) return new AppSettings();
        return JsonSerializer.Deserialize<AppSettings>(await File.ReadAllTextAsync(SettingsFile), Json) ?? new AppSettings();
    }

    public async Task WriteSettingsAsync(AppSettings settings)
    {
        await _gate.WaitAsync();
        try { await WriteAtomicAsync(SettingsFile, settings); }
        finally { _gate.Release(); }
    }

    // Lit les thèmes ; crée les thèmes par défaut au premier accès.
    public async Task<ThemeFile> ReadThemesAsync()
    {
        if (!File.Exists(ThemesFile)) return await ModifyThemesAsync(_ => { });
        return ParseThemes(await File.ReadAllTextAsync(ThemesFile));
    }

    private static ThemeFile ParseThemes(string text)
    {
        var t = JsonSerializer.Deserialize<ThemeFile>(text, Json) ?? ThemeDefaults.Create();
        ThemeDefaults.Normalize(t);
        return t;
    }

    // Modifie les thèmes sous verrou et retourne le résultat.
    public async Task<ThemeFile> ModifyThemesAsync(Action<ThemeFile> change)
    {
        await _gate.WaitAsync();
        try
        {
            var t = File.Exists(ThemesFile)
                ? ParseThemes(await File.ReadAllTextAsync(ThemesFile))
                : ThemeDefaults.Create();
            change(t);
            await WriteAtomicAsync(ThemesFile, t);
            return t;
        }
        finally { _gate.Release(); }
    }

    private string PlanFile(string id) => Path.Combine(_root, "planifications", id + ".json");

    // Fuseau de Suisse romande (Windows et Linux).
    public static DateOnly Today()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz));
    }

    public async Task<List<IndexEntry>> ReadIndexAsync()
    {
        if (!File.Exists(IndexFile)) return new();
        var text = await File.ReadAllTextAsync(IndexFile);
        return JsonSerializer.Deserialize<List<IndexEntry>>(text, Json) ?? new();
    }

    public async Task<Planif?> ReadPlanAsync(string id)
    {
        var file = PlanFile(id);
        if (!File.Exists(file)) return null;
        var plan = JsonSerializer.Deserialize<Planif>(await File.ReadAllTextAsync(file), Json);
        plan?.NormalizeOptions();
        return plan;
    }

    public async Task<Planif?> FindBySlugAsync(string slug)
    {
        var entry = (await ReadIndexAsync()).FirstOrDefault(e => e.Slug == slug);
        return entry == null ? null : await ReadPlanAsync(entry.Id);
    }

    // Écrit un fichier sans jamais laisser un JSON à moitié écrit.
    private static async Task WriteAtomicAsync(string path, object value)
    {
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(value, Json));
        File.Move(tmp, path, overwrite: true);
    }

    // Supprime une planification (entrée d'index et fichier). Retourne false si elle n'existe pas.
    public async Task<bool> DeleteAsync(string id)
    {
        await _gate.WaitAsync();
        try
        {
            var index = await ReadIndexAsync();
            if (index.RemoveAll(e => e.Id == id) == 0) return false;
            await WriteAtomicAsync(IndexFile, index);
            var file = PlanFile(id);
            if (File.Exists(file)) File.Delete(file);
            return true;
        }
        finally { _gate.Release(); }
    }

    // Modifie une planification sous verrou : lecture, changement, écriture.
    // Retourne null si l'identifiant n'existe pas.
    public async Task<Planif?> ModifyAsync(string id, Action<Planif> change)
    {
        await _gate.WaitAsync();
        try
        {
            var plan = await ReadPlanAsync(id);
            if (plan == null) return null;

            change(plan);
            await WriteAtomicAsync(PlanFile(id), plan);

            var index = await ReadIndexAsync();
            var entry = index.FirstOrDefault(e => e.Id == id);
            if (entry != null && (entry.Name != plan.Name || entry.Slug != plan.Slug))
            {
                entry.Name = plan.Name;
                entry.Slug = plan.Slug;
                await WriteAtomicAsync(IndexFile, index);
            }
            return plan;
        }
        finally { _gate.Release(); }
    }

    // Crée une planification avec un identifiant d'URL unique.
    // Si slug est fourni et déjà utilisé, retourne null.
    public async Task<Planif?> CreateAsync(string name, string publishDate, string endDate, string? slug = null)
    {
        await _gate.WaitAsync();
        try
        {
            var index = await ReadIndexAsync();
            var used = index.Select(e => e.Slug).ToHashSet();
            if (slug != null && used.Contains(slug)) return null;
            if (slug == null)
            {
                do { slug = RandomSlug(8); } while (used.Contains(slug));
            }

            var plan = new Planif
            {
                Id = Guid.NewGuid().ToString("N"),
                Slug = slug,
                Name = name,
                PublishDate = publishDate,
                Schema = 2,
                EndDate = endDate,
            };
            await WriteAtomicAsync(PlanFile(plan.Id), plan);
            index.Add(new IndexEntry { Id = plan.Id, Slug = slug, Name = name });
            await WriteAtomicAsync(IndexFile, index);
            return plan;
        }
        finally { _gate.Release(); }
    }

    // Vrai si l'identifiant est déjà pris par une autre planification.
    public async Task<bool> SlugTakenAsync(string slug, string exceptId)
    {
        var index = await ReadIndexAsync();
        return index.Any(e => e.Slug == slug && e.Id != exceptId);
    }

    private static string RandomSlug(int length)
    {
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(length);
        return new string(bytes.Select(b => SlugChars[b % SlugChars.Length]).ToArray());
    }
}
