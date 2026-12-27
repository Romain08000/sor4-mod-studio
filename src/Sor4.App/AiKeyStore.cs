using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sor4.Core.Ai;

namespace Sor4.App;

/// <summary>
/// Clés des IA, chiffrées pour l'utilisateur Windows (DPAPI) dans %LOCALAPPDATA%\SOR4ModStudio\cles-ia.bin.
/// Elles ne sont jamais écrites en clair, ni dans l'état de l'appli, ni dans le journal.
/// </summary>
public static class AiKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SOR4ModStudio/cles-ia/v1");

    private static string FilePath => Path.Combine(Services.Paths.Root, "cles-ia.bin");

    private sealed class Data
    {
        public string? OpenAi { get; set; }
        public string? Anthropic { get; set; }
        public string? Local { get; set; }
        public string? Groq { get; set; }
        public string? Gemini { get; set; }
        public string? Cloudflare { get; set; }
        public string? Nexus { get; set; }
    }

    public static AiKeys Load()
    {
        var d = Read();
        return new AiKeys(d.OpenAi, d.Anthropic, d.Local, d.Groq, d.Gemini, d.Cloudflare);
    }

    /// <summary>Clé personnelle Nexus Mods : même fichier chiffré que les clés des IA.</summary>
    public static string? Nexus => Read().Nexus;

    public static void SaveNexus(string value)
    {
        var d = Read();
        d.Nexus = Pick(value, null);
        Write(d);
    }

    private static Data Read()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Data();
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Data>(plain) ?? new Data();
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            return new Data();
        }
    }

    /// <summary>Enregistre les clés ; une valeur null garde l'ancienne, une chaîne vide l'efface.</summary>
    public static void Save(string? openAi, string? anthropic, string? local, string? groq = null, string? gemini = null, string? cloudflare = null)
    {
        var old = Read();
        var d = new Data
        {
            OpenAi = Pick(openAi, old.OpenAi), Anthropic = Pick(anthropic, old.Anthropic), Local = Pick(local, old.Local),
            Groq = Pick(groq, old.Groq), Gemini = Pick(gemini, old.Gemini), Cloudflare = Pick(cloudflare, old.Cloudflare), Nexus = old.Nexus,
        };
        Write(d);
    }

    private static void Write(Data d)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(d);
        var enc = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        Array.Clear(plain);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllBytes(FilePath, enc);
    }

    private static string? Pick(string? value, string? old) => value == null ? old : value.Trim().Length == 0 ? null : value.Trim();

    /// <summary>IA habituelle (essais de connexion, choix du modèle local). Pour un traitement, préciser sa longueur.</summary>
    public static AiClient Client() => new(Services.Http, Services.Studio!.State.Ai, Load());

    /// <summary>IA chargée d'une demande de cette longueur : Cloudflare si elle lui est confiée, sinon l'IA habituelle.</summary>
    public static AiClient Client(AiJob job) => new(Services.Http, Services.Studio!.State.Ai.For(job), Load());
}
