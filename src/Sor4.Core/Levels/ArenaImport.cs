using System.Text.Json;
using Sor4.Core.Formats;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>Arène lue dans un fichier de l'utilisateur, pas encore enregistrée. <paramref name="Note"/> : ce qui a été adapté, en clair.</summary>
public sealed record ImportedArena(CustomLevel Level, RgbaImage Image, string? Note);

/// <summary>
/// Import d'arènes de Survie : une image seule, ou une carte (« niveau.json » et son image dans le même dossier).
/// Rien n'est écrit ici, et les fichiers d'origine ne sont jamais modifiés.
/// </summary>
public static class ArenaImport
{
    private const long MaxJson = 8 * 1024 * 1024;

    private static readonly (string Biome, string[] Words)[] BiomeWords =
    {
        ("dojo", new[] { "dojo" }), ("factory", new[] { "usine", "factory", "fabrique" }), ("volcano", new[] { "volcan", "volcano", "lave" }),
        ("gladiator", new[] { "gladiateur", "gladiateurs", "gladiator", "colisee" }), ("carrier", new[] { "avions", "carrier", "navire" }),
        ("temple", new[] { "temple", "jungle" }), ("retro", new[] { "retro" }),
    };

    /// <summary>Vrai pour le fichier de réglages d'une carte.</summary>
    public static bool IsMap(string file) => Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".webp" };
    private static bool IsImage(string file) => ImageTypes.Contains(Path.GetExtension(file).ToLowerInvariant());

    /// <summary>Contenu utile d'un dossier : sa carte, sinon ses images et les cartes de ses sous-dossiers.</summary>
    private static IEnumerable<string> Expand(string path)
    {
        if (!Directory.Exists(path)) return IsMap(path) || IsImage(path) ? new[] { path } : Array.Empty<string>();
        string map = Path.Combine(path, LevelLibrary.LevelFile);
        if (File.Exists(map)) return new[] { map };
        return Directory.GetFiles(path).Where(IsImage)
            .Concat(Directory.GetDirectories(path).Select(d => Path.Combine(d, LevelLibrary.LevelFile)).Where(File.Exists));
    }

    /// <summary>Fichiers à importer (dossiers compris) : l'image d'une carte choisie en même temps que son niveau.json n'est pas importée deux fois.</summary>
    public static List<string> Sources(IEnumerable<string> files)
    {
        var all = files.SelectMany(Expand).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var maps = all.Where(IsMap).Select(f => Path.GetDirectoryName(Path.GetFullPath(f)) ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
        return all.Where(f => IsMap(f) || !maps.Contains(Path.GetDirectoryName(Path.GetFullPath(f)) ?? ""))
            .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Lieu cité dans le nom du fichier (« usine-2.png »), ou null.</summary>
    public static string? BiomeFromName(string name, IEnumerable<SurvivalBiome> biomes)
    {
        var plain = new string(name.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsLetter(c) ? char.ToLowerInvariant(c) : ' ').ToArray());
        var words = plain.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        foreach (var (key, known) in BiomeWords)
            if (known.Any(words.Contains) && biomes.FirstOrDefault(b => b.Key.Contains(key)) is { } b) return b.Key;
        return null;
    }

    /// <summary>
    /// Lieu le moins rempli, celles du jeu et <paramref name="mine"/> comprises : les images sans lieu précis se répartissent.
    /// Le lieu rétro passe en dernier (décor en pixels d'époque).
    /// </summary>
    public static string EmptiestBiome(IReadOnlyList<SurvivalBiome> biomes, IEnumerable<string?> mine)
    {
        var count = mine.OfType<string>().GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());
        return biomes.OrderBy(b => b.Key.Contains("retro")).ThenBy(b => b.Levels + count.GetValueOrDefault(b.Key)).First().Key;
    }

    /// <summary>
    /// Met l'image à la taille d'une arène ; le sol suit la mise à l'échelle. L'origine de l'image (<see cref="NewMapSpec.Source"/>)
    /// n'est pas changée.
    /// </summary>
    public static RgbaImage Fit(NewMapSpec spec, RgbaImage img)
    {
        var fit = NewMapBuilder.FitArena(img, out double k);
        spec.WidthPx = fit.Width; spec.HeightPx = fit.Height;
        spec.FloorBottomPx = (int)Math.Round(spec.FloorBottomPx * k); spec.FloorTopPx = (int)Math.Round(spec.FloorTopPx * k);
        if (spec.FloorTopPx > spec.HeightPx - 40) spec.FloorTopPx = 420;
        return fit;
    }

    /// <summary>
    /// Lit un fichier. <paramref name="biome"/> : lieu voulu ; null = celui de la carte s'il existe, puis celui que cite le nom,
    /// puis <paramref name="fallback"/>.
    /// </summary>
    public static ImportedArena Read(string file, Func<string, RgbaImage> decode, Bigfile bf, string? biome, string fallback)
    {
        var biomes = SurvivalConfig.Biomes(bf);
        return IsMap(file) ? ReadMap(file, decode, bf, biomes, biome, fallback) : ReadImage(file, decode, biomes, biome, fallback);
    }

    private static ImportedArena ReadImage(string file, Func<string, RgbaImage> decode, List<SurvivalBiome> biomes, string? biome, string fallback)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        // « fond.png » : l'image d'un dossier de carte, dont le nom utile est celui du dossier.
        if (Path.GetFileName(file).Equals(LevelLibrary.ImageFile, StringComparison.OrdinalIgnoreCase)) name = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(file))) ?? name;
        var spec = NewMapBuilder.NewArena(biome ?? BiomeFromName(name, biomes) ?? fallback);
        spec.Source = NewMapSpec.SourceImage; spec.GameArt = null;   // origine inconnue
        var fit = Fit(spec, decode(file));
        NewMapBuilder.ValidateArena(spec);
        return new ImportedArena(new CustomLevel { Name = LevelLibrary.SafeName(name), Map = spec }, fit, null);
    }

    private static ImportedArena ReadMap(string file, Func<string, RgbaImage> decode, Bigfile bf, List<SurvivalBiome> biomes, string? biome, string fallback)
    {
        if (new FileInfo(file).Length > MaxJson) throw new InvalidDataException("Ce fichier est trop gros pour une carte.");
        CustomLevel? lv;
        try { lv = JsonSerializer.Deserialize<CustomLevel>(File.ReadAllBytes(file)); }
        catch (JsonException) { throw new InvalidDataException("Ce fichier ne décrit pas une carte de SOR4 Mod Studio."); }
        if (lv?.Map is not { Stops: not null, Lights: not null } map || map.Stops.Any(s => s is not { Enemies: not null, Props: not null }))
            throw new InvalidDataException("Ce fichier ne décrit pas une carte de SOR4 Mod Studio.");

        string dir = Path.GetDirectoryName(Path.GetFullPath(file))!, folder = Path.GetFileName(dir);
        string name = LevelLibrary.SafeName(string.IsNullOrWhiteSpace(lv.Name) ? folder : lv.Name);
        string own = Path.Combine(dir, LevelLibrary.ImageFile);
        RgbaImage img;
        if (File.Exists(own)) img = decode(own);
        else
        {
            var others = LevelLibrary.Images(dir);
            if (others.Count == 0) throw new InvalidDataException($"L'image de la carte ({LevelLibrary.ImageFile}) n'est pas dans le même dossier.");
            if (others.Count > 1) throw new InvalidDataException($"Plusieurs images dans le dossier : gardez celle de la carte, ou nommez-la {LevelLibrary.ImageFile}.");
            img = decode(others[0]);
        }

        var notes = new List<string>();
        NewMapSpec spec;
        if (map.Arena != null)
        {
            spec = map.Clone();
            string place = biome ?? (biomes.Any(b => b.Key == map.Arena) ? map.Arena : BiomeFromName(name, biomes) ?? fallback);
            if (place != map.Arena && biome == null) notes.Add("son lieu n'existe pas dans votre jeu, un autre a été choisi");
            spec.Arena = place;
            if (spec.Source == NewMapSpec.SourceDrawn) spec.Source = NewMapSpec.SourceImage;
            // Image déjà à la bonne taille : gardée telle quelle, avec tout ce qui est posé dessus.
            bool same = img.Width == spec.WidthPx && img.Height == spec.HeightPx && img.Width is >= NewMapBuilder.ArenaMinWidthPx and <= NewMapBuilder.ArenaMaxWidthPx;
            if (!same)
            {
                img = Fit(spec, img);
                if (spec.Lights.Count > 0) { spec.Lights.Clear(); notes.Add("image recadrée, flammes retirées"); }
            }
        }
        else
        {
            // Un niveau devient une arène : le milieu de son image et son sol. Ses étapes et ses ennemis n'ont pas de sens en Survie.
            spec = NewMapBuilder.NewArena(biome ?? BiomeFromName(name, biomes) ?? fallback);
            spec.Source = map.Source == NewMapSpec.SourceDrawn ? NewMapSpec.SourceImage : map.Source; spec.GameArt = map.GameArt;
            spec.Ambience = map.Ambience; spec.Place = map.Place;
            if (!string.IsNullOrWhiteSpace(map.Prompt)) spec.Prompt = map.Prompt;
            double k = MapImage.StandardHeight / (double)Math.Max(1, img.Height);
            spec.FloorBottomPx = (int)Math.Round(map.FloorBottomPx * k); spec.FloorTopPx = (int)Math.Round(map.FloorTopPx * k);
            img = Fit(spec, img);
            notes.Add("c'était un niveau : le milieu de son décor est gardé, sans ses étapes ni ses ennemis");
        }
        var made = new CustomLevel { Name = name, Map = spec };   // nouvel identifiant : ne remplace jamais une carte existante
        ShareFile.Check(made, bf);
        return new ImportedArena(made, img, notes.Count == 0 ? null : string.Join(" ; ", notes));
    }

    /// <summary>
    /// Survie qui joue ces arènes. Si un lieu déborde avec celles du jeu, seules les arènes importées y sont jouées ;
    /// au-delà du maximum par lieu, les suivantes sont laissées de côté (<paramref name="left"/>).
    /// </summary>
    public static CustomSurvival Survival(string name, IEnumerable<CustomLevel> arenas, IReadOnlyList<SurvivalBiome> biomes, out int left)
    {
        var sv = new CustomSurvival { Name = name };
        left = 0;
        foreach (var g in arenas.Where(a => a.IsArena).GroupBy(a => a.Map!.Arena))
        {
            var ids = g.Select(a => a.Id).ToList();
            if ((biomes.FirstOrDefault(b => b.Key == g.Key)?.Levels ?? 0) + ids.Count > SurvivalConfig.MaxArenasPerBiome) sv.ArenasOnly = true;
            left += Math.Max(0, ids.Count - SurvivalConfig.MaxArenasPerBiome);
            sv.Arenas.AddRange(ids.Take(SurvivalConfig.MaxArenasPerBiome));
        }
        return sv;
    }
}
