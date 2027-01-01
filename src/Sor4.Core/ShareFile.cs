using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Sor4.Core.Characters;
using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.Core;

/// <summary>Contenu d'un fichier de partage : un personnage, ou des niveaux avec éventuellement l'histoire qui les enchaîne.</summary>
public sealed class SharePack
{
    /// <summary>2 = avec une survie (1.7.0). Les autres partages restent au format 1, que les versions 1.3.0 et suivantes savent ouvrir.</summary>
    public const int CurrentFormat = 2;
    public int Format { get; set; } = 1;
    public string AppVersion { get; set; } = "";
    public NewCharacter? Character { get; set; }
    public PhotoColors? Colors { get; set; }
    public List<CustomLevel> Levels { get; set; } = new();
    public CustomStory? Story { get; set; }
    public CustomSurvival? Survival { get; set; }
}

public sealed record ShareReport(IReadOnlyList<CustomLevel> Levels, CustomStory? Story, CustomSurvival? Survival = null);

/// <summary>
/// Partage dans un seul fichier. Un personnage part avec ses têtes dessinées, ses couleurs et ses réglages : ses images,
/// tirées du jeu, sont repeintes sur l'autre PC. Ni la photo ni aucune image du jeu n'y figure.
/// Un fichier reçu n'est pas de confiance : identifiants et dossiers sont refaits, tout est contrôlé avant d'être ajouté,
/// et rien d'existant n'est remplacé.
/// </summary>
public static class ShareFile
{
    public const string Extension = ".sor4partage";
    private const string Entry = "partage.json";
    private const int MaxJson = 8_000_000, MaxImage = 400_000_000, MaxLevels = 60, MaxName = 60;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private static string HeadEntry(HeadView v) => $"tetes/{v}.png";
    private static string LevelEntry(string id, bool jpeg = false) => $"niveaux/{id}.{(jpeg ? "jpg" : "png")}";
    /// <summary>Largeur ou hauteur maximale d'un JPEG.</summary>
    private const int MaxJpegSide = 65535;

    // ---------- Écriture ----------

    /// <summary>Vrai si le personnage peut être partagé : créé d'après une photo, ses têtes sont encore là.</summary>
    public static bool CanShare(string characterDir) => PhotoSave.Exists(characterDir);

    public static void ExportCharacter(NewCharacter c, string dir, string file, string appVersion)
    {
        if (!CanShare(dir)) throw new InvalidDataException("Seul un personnage créé d'après une photo peut être partagé : les autres sont faits d'images du jeu, qui ne peuvent pas être distribuées.");
        var save = PhotoSave.Read(dir); var info = c.Clone(); info.Id = "";
        Write(file, new SharePack { AppVersion = appVersion, Character = info, Colors = save.Colors }, zip =>
        {
            foreach (var v in PhotoHeads.Order) Put(zip, HeadEntry(v), TextureCodec.EncodePng(save.Heads[v]));
        });
    }

    public static void ExportLevel(CustomLevel level, LevelLibrary lib, string file, string appVersion, Func<RgbaImage, byte[]>? jpeg = null) => ExportLevels(new[] { level }, null, lib, file, appVersion, jpeg);

    /// <summary>L'histoire part avec les niveaux créés qu'elle utilise ; ceux du jeu sont seulement cités.</summary>
    public static int ExportStory(CustomStory story, IEnumerable<CustomLevel> all, LevelLibrary lib, string file, string appVersion, Func<RgbaImage, byte[]>? jpeg = null)
    {
        var used = story.Chapters.SelectMany(c => c).ToHashSet(); var levels = LevelsOf(story, all);
        var known = levels.SelectMany(l => l.StagePaths()).ToHashSet();
        if (used.Any(p => p.StartsWith(CustomLevel.Folder, StringComparison.Ordinal) && !known.Contains(p))) throw new InvalidDataException("Cette histoire utilise un niveau supprimé. Retirez-le de l'histoire, puis recommencez.");
        ExportLevels(levels, story, lib, file, appVersion, jpeg); return levels.Count;
    }

    /// <summary>Niveaux dont l'origine de l'image est inconnue : l'utilisateur doit confirmer qu'elle ne vient pas du jeu.</summary>
    public static IReadOnlyList<CustomLevel> Unsure(IEnumerable<CustomLevel> levels) => levels.Where(l => l.Map is { GameArt: null, Source: NewMapSpec.SourceImage }).ToList();

    public static IReadOnlyList<CustomLevel> LevelsOf(CustomStory story, IEnumerable<CustomLevel> all)
    {
        var used = story.Chapters.SelectMany(c => c).ToHashSet(); return all.Where(l => l.StagePaths().Any(used.Contains)).ToList();
    }

    public static IReadOnlyList<CustomLevel> ArenasOf(CustomSurvival survival, IEnumerable<CustomLevel> all) => all.Where(l => l.IsArena && survival.Arenas.Contains(l.Id)).ToList();

    /// <summary>La survie part avec ses réglages et toutes les arènes créées qu'elle utilise.</summary>
    public static int ExportSurvival(CustomSurvival survival, IEnumerable<CustomLevel> all, LevelLibrary lib, string file, string appVersion, Func<RgbaImage, byte[]>? jpeg = null)
    {
        var levels = ArenasOf(survival, all); var c = survival.Clone(); c.Arenas = levels.Select(l => l.Id).ToList();
        ExportLevels(levels, null, lib, file, appVersion, jpeg, c); return levels.Count;
    }

    private static void ExportLevels(IReadOnlyList<CustomLevel> levels, CustomStory? story, LevelLibrary lib, string file, string appVersion, Func<RgbaImage, byte[]>? jpeg, CustomSurvival? survival = null)
    {
        if (levels.FirstOrDefault(l => l.Map is { GameArt: true, Source: NewMapSpec.SourceImage }) is { } game) throw new InvalidDataException($"La carte du niveau « {game.Name} » est faite de décors du jeu : elle ne peut pas être partagée. Donnez-lui une autre image, puis recommencez.");
        foreach (var lv in levels.Where(l => l.Map != null))
            if (!File.Exists(Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile))) throw new InvalidDataException($"L'image du niveau « {lv.Name} » est introuvable.");
        var pack = new SharePack { Format = survival == null ? 1 : 2, AppVersion = appVersion, Story = story?.Clone(), Survival = survival, Levels = levels.Select(l => { var c = l.Clone(); c.FolderName = null; return c; }).ToList() };
        Write(file, pack, zip =>
        {
            // Image réencodée : ce qu'un appareil photo ou un logiciel aurait noté dans le fichier (lieu, auteur) ne part pas.
            // En JPEG quand c'est possible : une histoire de 12 niveaux dépasserait 1 Go en PNG.
            foreach (var lv in levels.Where(l => l.Map != null))
            {
                var img = TextureCodec.DecodePng(File.ReadAllBytes(Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile)));
                bool small = jpeg != null && img.Width <= MaxJpegSide && img.Height <= MaxJpegSide && Opaque(img);
                Put(zip, LevelEntry(lv.Id, small), small ? jpeg!(img) : TextureCodec.EncodePng(img));
            }
        });
    }

    private static void Write(string file, SharePack pack, Action<ZipArchive> images)
    {
        string tmp = file + ".tmp";
        try
        {
            File.Delete(tmp);
            using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create)) { Put(zip, Entry, JsonSerializer.SerializeToUtf8Bytes(pack, Json), CompressionLevel.Optimal); images(zip); }
            File.Move(tmp, file, overwrite: true);
        }
        catch { try { File.Delete(tmp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* reste sans conséquence */ } throw; }
    }

    private static void Put(ZipArchive zip, string name, byte[] data, CompressionLevel level = CompressionLevel.NoCompression)
    {
        using var s = zip.CreateEntry(name, level).Open(); s.Write(data);
    }

    // ---------- Lecture ----------

    public static SharePack Read(string file) => Guard(() =>
    {
        using var zip = ZipFile.OpenRead(file);
        var pack = JsonSerializer.Deserialize<SharePack>(Bytes(zip, Entry, MaxJson, "Ce fichier n'est pas un partage de SOR4 Mod Studio."), Json) ?? throw new InvalidDataException("Fichier de partage vide.");
        if (pack.Format > SharePack.CurrentFormat) throw new InvalidDataException($"Ce partage vient d'une version plus récente ({pack.AppVersion}). Mettez d'abord le logiciel à jour.");
        if (pack.Character == null && pack.Levels.Count == 0 && pack.Story == null && pack.Survival == null) throw new InvalidDataException("Fichier de partage vide.");
        if (pack.Levels.Count > MaxLevels) throw new InvalidDataException($"Au plus {MaxLevels} niveaux par fichier.");
        return pack;
    });

    /// <summary>Personnage reçu, avec un nouvel identifiant et un nom libre. Ses images restent à peindre.</summary>
    public static (NewCharacter Character, PhotoSave Save) ReadCharacter(string file, IEnumerable<NewCharacter> existing) => Guard(() =>
    {
        var pack = Read(file); var c = pack.Character ?? throw new InvalidDataException("Ce fichier ne contient pas de personnage.");
        if (pack.Colors == null) throw new InvalidDataException("Les couleurs du personnage manquent.");
        if (PhotoBody.All.All(b => b.Outfit != c.Outfit)) throw new InvalidDataException("Le corps de ce personnage est inconnu de cette version du logiciel.");
        if (!double.IsFinite(c.Health) || !double.IsFinite(c.Damage)) throw new InvalidDataException("Les réglages du personnage sont illisibles.");
        c.Id = "p" + Guid.NewGuid().ToString("N")[..10];
        c.Health = Math.Clamp(c.Health, NewCharacter.MinHealth, NewCharacter.MaxHealth); c.Damage = Math.Clamp(c.Damage, NewCharacter.MinDamage, NewCharacter.MaxDamage);
        c.Name = FreeCharacterName(c.Name, existing.Select(x => NewCharacter.GameName(x.Name)).ToHashSet());
        using var zip = ZipFile.OpenRead(file);
        var heads = PhotoHeads.Order.ToDictionary(v => v, v => Image(zip, HeadEntry(v), (w, h) => w == PhotoCharacter.HeadSize && h == PhotoCharacter.HeadSize));
        return (c, new PhotoSave(pack.Colors, heads));
    });

    private static string FreeCharacterName(string name, HashSet<string> taken)
    {
        string shown = Short(name, 24), game = NewCharacter.GameName(shown); if (game.Length == 0) shown = game = "INVITE";
        if (!taken.Contains(game)) return shown;
        for (int n = 2; ; n++)
        {
            // Le jeu coupe les noms longs : le numéro doit rester visible.
            string end = " " + n, start = game.Length + end.Length > NewCharacter.MaxNameLength ? game[..(NewCharacter.MaxNameLength - end.Length)].Trim() : game;
            if (!taken.Contains(start + end)) return start + end;
        }
    }

    /// <summary>Ajoute les niveaux et l'histoire du fichier. Tout ou rien : en cas d'échec, les dossiers déjà créés sont effacés.</summary>
    public static ShareReport ImportLevels(StudioState state, LevelLibrary lib, string file, Bigfile bf) => Guard(() =>
    {
        var pack = Read(file); if (pack.Levels.Count == 0 && pack.Story == null && pack.Survival == null) throw new InvalidDataException("Ce fichier ne contient ni niveau, ni histoire, ni survie.");
        foreach (var lv in pack.Levels) Check(lv, bf);
        if (pack.Levels.Select(l => l.Id).Distinct().Count() != pack.Levels.Count) throw new InvalidDataException("Deux niveaux du fichier portent le même identifiant.");

        if (pack.Survival is { } checkedSurvival) Check(checkedSurvival, pack.Levels, bf);

        // Nouveaux identifiants : un niveau reçu ne remplace jamais un des vôtres, même s'il en est une copie.
        var paths = new Dictionary<string, string>(); var entries = new Dictionary<CustomLevel, string>(); var names = state.Levels.Select(l => l.Name).ToHashSet();
        foreach (var lv in pack.Levels)
        {
            var old = lv.StagePaths().ToList(); entries[lv] = lv.Id;
            lv.Id = Guid.NewGuid().ToString("N")[..8]; lv.Name = FreeName(lv.Name, "Niveau reçu", names); lv.FolderName = null;
            foreach (var (a, b) in old.Zip(lv.StagePaths())) paths[a] = b;
        }
        if (pack.Story is { } st)
        {
            if (st.Chapters.Count is 0 or > 60 || st.Chapters.Any(c => c.Count is 0 or > 60)) throw new InvalidDataException("Les chapitres de l'histoire sont illisibles.");
            st.Name = FreeName(st.Name, "Histoire reçue", state.Stories.Select(s => s.Name).ToHashSet());
            st.Chapters = st.Chapters.Select(c => c.Select(p => paths.TryGetValue(p, out var mine) ? mine
                : bf.Find(LevelBuilder.LevelType, p) != null ? p : throw new InvalidDataException("L'histoire utilise un niveau absent de votre jeu (peut-être celui d'un mod) : " + p)).ToList()).ToList();
        }

        if (pack.Survival is { } sv)
        {
            var mine = entries.ToDictionary(e => e.Value, e => e.Key.Id);
            sv.Arenas = sv.Arenas.Select(id => mine[id]).ToList();
            sv.Name = FreeName(sv.Name, "Survie reçue", state.Survivals.Select(s => s.Name).ToHashSet());
        }

        var made = new List<string>();
        try
        {
            using var zip = ZipFile.OpenRead(file);
            foreach (var lv in pack.Levels.Where(l => l.Map != null))
            {
                var img = Image(zip, zip.GetEntry(LevelEntry(entries[lv], true)) != null ? LevelEntry(entries[lv], true) : LevelEntry(entries[lv]), (w, h) => w == lv.Map!.WidthPx && h == lv.Map.HeightPx);
                lv.FolderName = lib.FreeFolderName(lv.Name); made.Add(lib.FolderOf(lv));
                lib.Save(lv, img);
            }
        }
        catch
        {
            foreach (var dir in made) try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* dossier occupé */ }
            throw;
        }
        state.Levels.AddRange(pack.Levels); if (pack.Story != null) state.Stories.Add(pack.Story); if (pack.Survival != null) state.Survivals.Add(pack.Survival);
        return new ShareReport(pack.Levels, pack.Story, pack.Survival);
    });

    /// <summary>Réglages ramenés dans les limites de la page Survie ; arènes toutes présentes, et pas plus par lieu que le jeu n'en accepte.</summary>
    private static void Check(CustomSurvival c, IReadOnlyList<CustomLevel> levels, Bigfile bf)
    {
        if (c.Arenas.Distinct().Count() != c.Arenas.Count || c.Arenas.Any(id => !levels.Any(l => l.Id == id && l.IsArena))) throw new InvalidDataException("Une arène de cette survie manque dans le fichier.");
        if (SurvivalConfig.HealingItems.All(h => h.Path != c.HealingItem)) throw new InvalidDataException("Le soin de cette survie est inconnu de cette version du logiciel.");
        if (!double.IsFinite(c.PauseSeconds)) throw new InvalidDataException("Les réglages de la survie sont illisibles.");
        c.StartPercent = Math.Clamp(c.StartPercent, 25, 400); c.GrowthPercent = Math.Clamp(c.GrowthPercent, 25, 400); c.MaxPercent = Math.Clamp(c.MaxPercent, 25, 400);
        c.BossLevelPercent = Math.Clamp(c.BossLevelPercent, 0, 100); c.StarsPerLevel = Math.Clamp(c.StarsPerLevel, 0, 5);
        c.PauseSeconds = Math.Clamp(c.PauseSeconds, .5, 10); c.WeaponPercent = Math.Clamp(c.WeaponPercent, 0, 100);
        foreach (var b in SurvivalConfig.Biomes(bf))
        {
            int n = levels.Count(l => l.Map?.Arena == b.Key && c.Arenas.Contains(l.Id)); if (n == 0) continue;
            if ((c.ArenasOnly ? 0 : b.Levels) + n > SurvivalConfig.MaxArenasPerBiome) throw new InvalidDataException($"Trop d'arènes dans le lieu « {b.Label} » : le jeu en accepte {SurvivalConfig.MaxArenasPerBiome} au plus.");
        }
    }

    internal static void Check(CustomLevel lv, Bigfile bf)
    {
        bool Exists(string p) => bf.Find(LevelBuilder.CharacterType, p) != null;
        if (lv.Id.Length is 0 or > 40 || !lv.Id.All(char.IsAsciiLetterOrDigit)) throw new InvalidDataException("Identifiant de niveau illisible.");
        if (lv.Map is not { } m)
        {
            if (lv.Stages.Count is 0 or > LevelBuilder.MaxStages || lv.Stages.Any(p => bf.Find(LevelBuilder.LevelType, p) == null)) throw new InvalidDataException($"Le niveau « {lv.Name} » utilise une carte absente de votre jeu.");
            if (lv.Enemies.Any(e => !Exists(e)) || (!string.IsNullOrEmpty(lv.Boss) && !Exists(lv.Boss))) throw new InvalidDataException($"Le niveau « {lv.Name} » utilise un personnage absent de votre jeu.");
            if (!double.IsFinite(lv.EnemyFactor)) throw new InvalidDataException("Nombre d'ennemis illisible.");
            lv.EnemyFactor = Math.Clamp(lv.EnemyFactor, LevelBuilder.MinFactor, LevelBuilder.MaxFactor); return;
        }
        if (m.Stops.Any(s => !double.IsFinite(s.Position) || s.Position is < 0 or > 1 || s.Enemies.Any(e => e.Count < 0))) throw new InvalidDataException($"Les étapes du niveau « {lv.Name} » sont illisibles.");
        if (lv.IsArena)
        {
            NewMapBuilder.ValidateArena(m);
            if (Survival.SurvivalConfig.Biomes(bf).All(b => b.Key != m.Arena)) throw new InvalidDataException("Le lieu de cette arène n'existe pas dans votre Survie.");
        }
        else NewMapBuilder.Validate(m, Exists);
        if (!string.IsNullOrEmpty(m.FinalBoss) && !Exists(m.FinalBoss)) throw new InvalidDataException("Adversaire de fin inconnu : " + m.FinalBoss);
        foreach (var s in m.Stops)
        {
            if (s.Props.Any(p => MapProps.Find(p.Kind) == null)) throw new InvalidDataException("Un élément de décor est inconnu de cette version du logiciel.");
            foreach (var spot in (s.CrateSpots ?? new()).Concat(s.GroundSpots ?? new()))
                if (!string.IsNullOrEmpty(spot?.Item) && bf.Find("PickupData", spot.Item) == null) throw new InvalidDataException("Objet à ramasser absent de votre jeu : " + spot.Item);
            if (s.GroundItems is < 0 or > 3 || s.Traps is < 0 or > 3 || s.Props.Count > 40) throw new InvalidDataException("Trop d'objets dans une étape.");
        }
        if (m.Lights.Count > 400 || m.Lights.Any(l => MapEffects.LightKinds.All(k => k.Key != l.Kind))) throw new InvalidDataException("Les flammes du niveau sont illisibles.");
    }

    // ---------- Outils ----------

    private static string Short(string? s, int max) { s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > max ? s[..max].Trim() : s; }

    private static string FreeName(string? name, string fallback, HashSet<string> taken)
    {
        string b = Short(name, MaxName); if (b.Length == 0) b = fallback; string n = b;
        for (int i = 2; !taken.Add(n); i++) n = $"{b} ({i})";
        return n;
    }

    private static bool Opaque(RgbaImage img) { for (int i = 3; i < img.Pixels.Length; i += 4) if (img.Pixels[i] != 255) return false; return true; }

    private static byte[] Bytes(ZipArchive zip, string name, int max, string missing)
    {
        var e = zip.GetEntry(name) ?? throw new InvalidDataException(missing);
        if (e.Length > max) throw new InvalidDataException("Un élément du fichier est trop gros.");
        using var s = e.Open(); using var ms = new MemoryStream(); var buffer = new byte[81920]; int n;
        while ((n = s.Read(buffer)) > 0) { if (ms.Length + n > max) throw new InvalidDataException("Un élément du fichier est trop gros."); ms.Write(buffer, 0, n); }
        return ms.ToArray();
    }

    /// <summary>Taille lue dans l'en-tête avant de décoder : une image démesurée ne remplit pas la mémoire.</summary>
    private static RgbaImage Image(ZipArchive zip, string name, Func<int, int, bool> size)
    {
        var png = Bytes(zip, name, MaxImage, "Une image manque dans le fichier.");
        using (var ms = new MemoryStream(png))
        {
            var info = StbImageSharp.ImageInfo.FromStream(ms) ?? throw new InvalidDataException("Une image du fichier est illisible.");
            if (!size(info.Width, info.Height)) throw new InvalidDataException("Une image du fichier n'a pas la taille attendue.");
        }
        return TextureCodec.DecodePng(png);
    }

    /// <summary>Un fichier abîmé ou bricolé donne toujours un message clair.</summary>
    private static T Guard<T>(Func<T> read)
    {
        try { return read(); }
        catch (Exception ex) when (ex is JsonException or NullReferenceException or ArgumentException or OverflowException or IndexOutOfRangeException or NotSupportedException)
        { throw new InvalidDataException("Ce fichier de partage est abîmé.", ex); }
    }
}
