using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Sor4.Core.Catalog;

/// <summary>
/// Lien « Mod Manager Download » de Nexus Mods : nxm://streetsofrage4/mods/12/files/34?key=…&amp;expires=…&amp;user_id=…
/// La clé du lien est provisoire et personnelle : elle ne doit pas aller dans le journal.
/// </summary>
public sealed record NexusLink(long ModId, long FileId, string? Key, long? Expires)
{
    public string PageUrl => $"{NexusMods.GameUrl}/mods/{ModId}";
    public bool IsExpired(DateTimeOffset now) => Expires is { } e && now.ToUnixTimeSeconds() >= e;

    /// <summary>Sans la clé du lien.</summary>
    public override string ToString() => $"mod {ModId}, fichier {FileId}";

    /// <summary>Lit un lien ; explique en français pourquoi il est refusé.</summary>
    public static NexusLink Parse(string text)
    {
        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != "nxm")
            throw new FormatException("Ce n'est pas un lien « Mod Manager Download » de Nexus Mods.");
        if (!uri.Host.Equals(NexusMods.GameDomain, StringComparison.OrdinalIgnoreCase))
            throw new FormatException($"Ce lien concerne un autre jeu ({uri.Host}), pas Streets of Rage 4.");
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4 || parts[0] != "mods" || parts[2] != "files" || !Id(parts[1], out long mod) || !Id(parts[3], out long file))
            throw new FormatException("Ce lien Nexus Mods ne désigne pas un fichier de mod.");
        string? key = null; long? expires = null;
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0) continue;
            string value = Uri.UnescapeDataString(pair[(eq + 1)..]);
            if (pair[..eq] == "key" && value.Length > 0) key = value;
            else if (pair[..eq] == "expires" && Id(value, out long e)) expires = e;
        }
        return new NexusLink(mod, file, key, expires);
    }

    private static bool Id(string s, out long v) => long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v > 0;
}

public sealed record NexusFile(string ModName, string Author, string FileName, long Size, string DownloadUrl);

/// <summary>Nexus Mods : API officielle v1, avec la clé personnelle (gratuite) de l'utilisateur.</summary>
public sealed class NexusMods
{
    public const string GameDomain = "streetsofrage4";
    public const string GameUrl = "https://www.nexusmods.com/" + GameDomain;
    public const string KeyPageUrl = "https://www.nexusmods.com/settings/api-keys";
    private const string Api = "https://api.nexusmods.com/v1/";
    private readonly HttpClient _http;
    private readonly string _apiKey, _version;

    public NexusMods(HttpClient http, string apiKey, string version)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("La clé Nexus Mods manque.");
        _http = http; _apiKey = apiKey.Trim(); _version = version;
    }

    /// <summary>Vérifie la clé et renvoie le nom du compte.</summary>
    public async Task<string> CheckKeyAsync(CancellationToken ct = default)
    {
        using var doc = await GetAsync("users/validate.json", ct);
        return Str(doc.RootElement, "name") ?? "compte Nexus Mods";
    }

    /// <summary>Fiche du fichier et adresse de téléchargement.</summary>
    public async Task<NexusFile> ResolveAsync(NexusLink link, CancellationToken ct = default)
    {
        if (link.IsExpired(DateTimeOffset.UtcNow)) throw new InvalidOperationException(Expired);
        string mod = $"games/{GameDomain}/mods/{link.ModId}";
        using var m = await GetAsync(mod + ".json", ct);
        using var f = await GetAsync($"{mod}/files/{link.FileId}.json", ct);
        string query = link.Key != null && link.Expires != null ? $"?key={Uri.EscapeDataString(link.Key)}&expires={link.Expires}" : "";
        using var d = await GetAsync($"{mod}/files/{link.FileId}/download_link.json{query}", ct);
        string? url = d.RootElement.ValueKind != JsonValueKind.Array ? null : d.RootElement.EnumerateArray()
            .Select(x => Str(x, "URI")).FirstOrDefault(u => Uri.TryCreate(u, UriKind.Absolute, out var a) && a.Scheme == Uri.UriSchemeHttps);
        if (url == null) throw new InvalidOperationException("Nexus Mods n'a donné aucune adresse de téléchargement pour ce fichier.");
        // Le nom vient du site : on n'en garde que le dernier morceau, jamais un chemin.
        string name = (Str(f.RootElement, "file_name") ?? "").Replace('\\', '/').Split('/')[^1];
        if (name.Length == 0) throw new InvalidOperationException("Nexus Mods n'a pas donné le nom du fichier.");
        long size = f.RootElement.TryGetProperty("size_in_bytes", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out long n) ? n : 0;
        return new NexusFile(Str(m.RootElement, "name") ?? $"Mod {link.ModId}", Str(m.RootElement, "author") ?? "", name, size, url);
    }

    private const string Expired = "Ce lien a expiré. Retournez sur la page du mod et cliquez de nouveau sur « Mod Manager Download ».";

    private async Task<JsonDocument> GetAsync(string path, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, Api + path);
        req.Headers.Add("apikey", _apiKey);
        req.Headers.Add("Application-Name", "SOR4ModStudio");
        req.Headers.Add("Application-Version", _version);
        req.Headers.Accept.ParseAdd("application/json");
        using var res = await _http.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException(res.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Nexus Mods refuse la clé personnelle. Vérifiez-la dans la page Mods.",
                HttpStatusCode.Forbidden => "Nexus Mods refuse ce téléchargement. Sans compte Premium, passez par « Mod Manager Download » puis « Slow download » sur la page du mod, avec le même compte que votre clé.",
                HttpStatusCode.Gone or HttpStatusCode.BadRequest => Expired,
                HttpStatusCode.NotFound => "Ce fichier n'existe plus sur Nexus Mods.",
                HttpStatusCode.TooManyRequests => "Trop de demandes à Nexus Mods. Réessayez dans une heure.",
                _ => $"Nexus Mods ne répond pas correctement (erreur {(int)res.StatusCode}). Réessayez plus tard.",
            });
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
