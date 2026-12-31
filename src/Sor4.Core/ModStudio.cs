using System.Text.Json;
using Sor4.Core.Formats;
using Sor4.Core.Game;
using Sor4.Core.Mods;
using Sor4.Core.Textures;
using Sor4.Core.Players;
using Sor4.Core.Tweaks;

namespace Sor4.Core;

public enum GameState
{
    /// <summary>data/bigfile identique au jeu d'origine connu.</summary>
    Original,
    /// <summary>Dernière écriture faite par SOR4 Mod Studio.</summary>
    ModifiedByStudio,
    /// <summary>Différent du jeu d'origine et pas écrit par nous.</summary>
    ModifiedByOtherTool,
    /// <summary>Build inconnu : impossible de comparer.</summary>
    Unknown,
}

public enum BaseChoice
{
    /// <summary>Le bigfile tel qu'il était avant la première modification par SOR4 Mod Studio.</summary>
    SavedBackup,
    /// <summary>Le bigfile d'origine vérifié (référence « jeu d'origine »).</summary>
    Vanilla,
}

public sealed class ActiveModRecord
{
    public string Id { get; set; } = "";
    public bool HasBigfile { get; set; }
    /// <summary>Le mod remplace des textures (images ajoutées en fin de data/textures*).</summary>
    public bool HasTextures { get; set; }
    /// <summary>Fichiers réellement copiés dans le jeu (hors bigfile, réécrit à part).</summary>
    public List<string> Files { get; set; } = new();
}

/// <summary>Résultat de la reconstruction des textures (tous les mods de textures actifs).</summary>
public sealed class TextureInstallReport
{
    /// <summary>Nombre de textures du jeu remplacées.</summary>
    public int Replaced { get; set; }
    /// <summary>Textures remplacées par plusieurs mods actifs (le dernier de la bibliothèque l'emporte).</summary>
    public List<string> Conflicts { get; } = new();
    public List<string> Warnings { get; } = new();
    /// <summary>Fichiers textures* ramenés à l'origine.</summary>
    public List<string> Restored { get; } = new();
}

public sealed class StudioState
{
    /// <summary>Mods actifs, dans l'ordre d'activation (le dernier est prioritaire).</summary>
    public List<ActiveModRecord> ActiveMods { get; set; } = new();
    public TweakSettings Settings { get; set; } = new();
    public BaseChoice Base { get; set; } = BaseChoice.SavedBackup;
    public Dictionary<string, string> LastWritten { get; set; } = new();
    public List<PlayerSetup> Players { get; set; } = new();
    /// <summary>Révision du moteur de réglages qui a écrit le bigfile actuel (0 = avant 0.1.1).</summary>
    public int SettingsEngineRevision { get; set; }
    /// <summary>Reprise en Survie (agit en mémoire pendant la partie, aucun fichier du jeu modifié).</summary>
    public Sor4.Core.Survival.SurvivalResumeSettings SurvivalResume { get; set; } = new();
    /// <summary>Histoires personnalisées enregistrées (celle qui est jouée est dans Settings.Story).</summary>
    public List<Sor4.Core.Story.CustomStory> Stories { get; set; } = new();
    /// <summary>Niveaux placés dans la colonne « Histoire perso » de la page Niveaux, dans l'ordre (au plus 12 ; null = pas encore choisi).</summary>
    public List<string>? MyStoryIds { get; set; }
    /// <summary>Niveaux créés (page Niveaux).</summary>
    public List<Sor4.Core.Levels.CustomLevel> Levels { get; set; } = new();
    /// <summary>Survies personnalisées enregistrées (celle qui est jouée est dans Settings.Survival).</summary>
    public List<Sor4.Core.Survival.CustomSurvival> Survivals { get; set; } = new();
    /// <summary>Personnages créés (ceux qui sont dans le jeu sont dans Settings.Characters).</summary>
    public List<Sor4.Core.Characters.NewCharacter> Characters { get; set; } = new();
    /// <summary>Réglages de l'IA (sans les clés, rangées à part et chiffrées).</summary>
    public Sor4.Core.Ai.AiSettings Ai { get; set; } = new();
    /// <summary>Dossier des niveaux choisi dans Réglages (null = Documents\SOR4 Mod Studio\Niveaux).</summary>
    public string? LevelsFolder { get; set; }
}

public sealed record ApplyResult(TweakReport Report, string WrittenSha256, long WrittenSize, string BasePath);

public sealed class GameRunningException : InvalidOperationException
{
    public GameRunningException() : base("Streets of Rage 4 est en cours d'exécution. Fermez le jeu avant de modifier ses fichiers.") { }
}

/// <summary>
/// Orchestration : sauvegarde, application des réglages, activation des mods, restauration.
/// Toute écriture part du bigfile de base choisi, passe par un fichier temporaire + remplacement atomique, puis est relue.
/// </summary>
public sealed class ModStudio
{
    public const string BigfileRel = "data/bigfile";

    /// <summary>
    /// À augmenter dès que le résultat d'un même réglage change (ex. 2 = coups d'arme ajoutés à Roo).
    /// Au démarrage, un bigfile écrit par une révision plus ancienne est réécrit automatiquement.
    /// </summary>
    public const int TweakEngineRevision = 39; // 39 = entrée de la porte défoncée posée au sol, avec deux marches (1.3.4) ; 38 = armes calées dans la main de Shiva et Roo (0.3.12) ; 37 = éléments de décor et objets cassables selon le lieu, lance-flammes peints à la place de la buse du jeu (0.3.4) ; 36 = prisonniers de la grille : sortie tout droit, avant qu'elle se referme (0.3.4) ; 35 = grille : mise en attente, ouverture, libération puis fermeture au rythme du niveau 2-1 ; 34 = pluie posée à hauteur d'écran sur toute la largeur (0.3.2) ; 33 = pluie sur toute la hauteur, pas de flammes automatiques sur les images peintes par l'IA, grille ouverte dès l'arrivée et cellule ajustée (0.3.2) ; 32 = lance-flammes sans lien vers la buse (ils ne tiraient plus), buses aussi aux étapes des niveaux ; 31 = buses animées du jeu pour les lance-flammes, pas de pièges rétro dans les arènes (0.2.5) ; 30 = pièges du lieu dans les arènes, arène modèle la plus variée (0.2.5) ; 29 = arènes de Survie créées (0.2.4) ; 28 = objets au sol et pièges (0.2.3)

    /// <summary>Le bigfile du jeu a été écrit par une version plus ancienne du moteur de réglages.</summary>
    public bool SettingsOutdated =>
        State.LastWritten.ContainsKey(BigfileRel) && State.SettingsEngineRevision < TweakEngineRevision;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly Func<bool> _isGameRunning;

    public ModStudio(GameInstall game, AppPaths paths, Func<bool>? isGameRunning = null)
    {
        Game = game;
        Paths = paths;
        Backups = new BackupManager(paths.Backups);
        Mods = new ModLibrary(paths.Mods);
        _isGameRunning = isGameRunning ?? GameProcess.IsRunning;
        State = LoadState();
        State.Ai?.Upgrade();
    }

    public GameInstall Game { get; }
    public AppPaths Paths { get; }
    public BackupManager Backups { get; }
    public ModLibrary Mods { get; }
    public StudioState State { get; private set; }

    private string StatePath => Path.Combine(Backups.DirFor(Game), "etat.json");

    private StudioState LoadState()
    {
        try
        {
            if (File.Exists(StatePath))
                return JsonSerializer.Deserialize<StudioState>(File.ReadAllText(StatePath), Json) ?? new StudioState();
        }
        catch (JsonException) { }
        return new StudioState();
    }

    public void SaveState()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath + AtomicFile.TempSuffix, JsonSerializer.Serialize(State, Json));
        File.Move(StatePath + AtomicFile.TempSuffix, StatePath, overwrite: true);
    }

    private void EnsureNotRunning()
    {
        if (_isGameRunning()) throw new GameRunningException();
    }

    // ---------- État ----------

    public GameState DetectState()
    {
        if (!File.Exists(Game.BigfilePath)) return GameState.Unknown;
        string sha = FileHash.Sha256File(Game.BigfilePath);
        if (State.LastWritten.TryGetValue(BigfileRel, out var ours) && ours == sha) return GameState.ModifiedByStudio;
        var known = KnownBuilds.VanillaBigfile(Game.BuildId);
        var vanilla = Backups.LoadManifest(Game).Vanilla;
        if (known?.Sha256 == sha || (vanilla is { Verified: true } && vanilla.Sha256 == sha)) return GameState.Original;
        if (known != null || vanilla != null) return GameState.ModifiedByOtherTool;
        return GameState.Unknown;
    }

    // ---------- Base ----------

    /// <summary>Fichier bigfile de base : mod actif, sinon jeu d'origine (si choisi), sinon sauvegarde, sinon fichier actuel.</summary>
    public string BaseBigfilePath()
    {
        var mods = BigfileMods(State.ActiveMods.Select(m => m.Id));
        if (mods.Count == 1) return mods[0].Path;
        if (mods.Count > 1) return MergedBigfile(mods);
        if (State.Base == BaseChoice.Vanilla && Backups.GetVanillaBigfilePath(Game) is { } v) return v;
        return Backups.GetBackupPath(Game, BigfileRel) ?? Game.BigfilePath;
    }

    /// <summary>Mods de la liste qui contiennent un bigfile, dans l'ordre donné (le dernier est prioritaire).</summary>
    private List<(string Name, string Path, string Sha)> BigfileMods(IEnumerable<string> ids)
    {
        var list = new List<(string, string, string)>();
        foreach (var id in ids)
            if (Mods.Get(id) is { } mod && mod.Files.FirstOrDefault(x => x.Kind == ModFileKind.Bigfile) is { } f)
                list.Add((mod.Name, Mods.FilePath(mod.Id, f.GameRelativePath), f.Sha256));
        return list;
    }

    /// <summary>
    /// Jeu d'origine auquel les mods sont comparés pour les combiner ; null si on n'en a pas de copie sûre (avec un fichier
    /// déjà modifié, les changements d'un autre outil passeraient pour l'origine).
    /// </summary>
    private string? OriginForMerge()
    {
        if (Backups.GetVanillaBigfilePath(Game) is { } v) return v;
        string path = Backups.GetBackupPath(Game, BigfileRel) ?? Game.BigfilePath;
        var known = KnownBuilds.VanillaBigfile(Game.BuildId);
        if (known == null || known.Sha256 == FileHash.Sha256File(path)) return path;
        // Sauvegarde faite sur un jeu déjà modifié : une copie authentique a pu être laissée dans data\ par un autre outil.
        // On en garde un double chez nous ; le dossier du jeu est seulement lu.
        string kept = Path.Combine(Paths.Root, "origine", known.Sha256[..16] + ".bigfile");
        if (File.Exists(kept) && FileHash.Sha256File(kept) == known.Sha256) return kept;
        if (Backups.FindVanillaCandidates(Game).FirstOrDefault(c => c.Verified && c.Readable) is not { } found) return null;
        Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
        AtomicFile.Copy(found.Path, kept, found.Sha256);
        return kept;
    }

    private readonly object _mergeLock = new();

    /// <summary>Bigfile combiné, gardé dans le dossier « fusion » tant que les mods et leur ordre ne changent pas.</summary>
    private string MergedBigfile(List<(string Name, string Path, string Sha)> mods)
    {
        string origin = OriginForMerge() ?? throw new InvalidOperationException(NoOrigin);
        lock (_mergeLock)
        {
            string key = FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes(
                BigfileMerger.Revision + "|" + FileHash.Sha256File(origin) + "|" + string.Join("|", mods.Select(m => m.Name + ":" + m.Sha))))[..24];
            string dir = Path.Combine(Paths.Root, "fusion"), file = Path.Combine(dir, key + ".bigfile"), info = Path.Combine(dir, key + ".json");
            if (File.Exists(file) && File.Exists(info)) return file;
            var (bf, report) = BigfileMerger.Merge(Bigfile.Load(origin), mods.Select(m => (m.Name, Bigfile.Load(m.Path))).ToList());
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir)) File.Delete(old);
            AtomicFile.WriteAllBytes(file, bf.ToCompressed());
            File.WriteAllText(info, JsonSerializer.Serialize(report, Json));
            return file;
        }
    }

    private const string NoOrigin = "Pour combiner des mods, il faut une copie du jeu d'origine : faites « Vérifier l'intégrité des fichiers » " +
                                    "dans Steam, puis relancez SOR4 Mod Studio.";

    /// <summary>Compte rendu de la combinaison en cours, ou null si moins de deux mods « données du jeu » sont actifs.</summary>
    public MergeReport? MergeReport()
    {
        var mods = BigfileMods(State.ActiveMods.Select(m => m.Id));
        return mods.Count < 2 ? null
            : JsonSerializer.Deserialize<MergeReport>(File.ReadAllText(Path.ChangeExtension(MergedBigfile(mods), ".json")), Json);
    }

    /// <summary>Raison pour laquelle ce mod ne peut pas s'ajouter à ceux déjà actifs, ou null.</summary>
    public string? CombineRefusal(string modId)
    {
        if (OriginForMerge() is not { } path) return NoOrigin;
        var origin = Bigfile.Load(path);
        foreach (var m in BigfileMods(State.ActiveMods.Select(a => a.Id).Where(id => id != modId).Append(modId)))
        {
            string? why;
            try { why = BigfileMerger.Refusal(origin, Bigfile.Load(m.Path)); }
            catch (Exception ex) when (ex is InvalidDataException or IOException) { why = "ses données sont illisibles"; }
            if (why != null) return $"« {m.Name} » ne peut pas être combiné : {why}.";
        }
        return null;
    }

    /// <summary>Rend un mod actif prioritaire : en cas de désaccord, ses valeurs l'emportent.</summary>
    public void MakePriority(string modId)
    {
        EnsureNotRunning();
        var rec = State.ActiveMods.FirstOrDefault(m => m.Id == modId);
        if (rec == null || State.ActiveMods[^1] == rec) return;
        var before = State.ActiveMods.ToList();
        State.ActiveMods.Remove(rec);
        State.ActiveMods.Add(rec);
        try { ApplySettings(State.Settings); }
        catch { State.ActiveMods = before; throw; }
    }

    public Bigfile LoadBase() => Bigfile.Load(BaseBigfilePath());

    /// <summary>Valeurs actuelles des personnages jouables dans la base (pour pré-remplir l'écran Réglages).</summary>
    public IReadOnlyList<PlayableCharacter> ReadPlayables() => CharacterCatalog.Read(LoadBase());

    /// <summary>Chapitres de l'histoire d'origine (du jeu de base ou du mod actif) et niveaux disponibles pour une histoire.</summary>
    public (List<List<string>> Origin, List<Sor4.Core.Story.StoryLevel> Levels) ReadStory()
    {
        var bf = LoadBase();
        return (Sor4.Core.Story.StoryCampaign.ReadChapters(bf), Sor4.Core.Story.StoryCampaign.AvailableLevels(bf, State.Levels));
    }

    /// <summary>
    /// Ajoute aux réglages les arènes créées que la Survie choisie utilise (les histoires n'emportent que leurs propres niveaux).
    /// </summary>
    public TweakSettings WithArenas(TweakSettings settings)
    {
        var ids = settings.Survival?.Arenas ?? new List<string>();
        // Les arènes de la Survie précédente restent dans les réglages écrits : on les retire si la nouvelle ne les utilise
        // plus. Sans cela, revenir à la Survie d'origine échouait quand ces arènes avaient été mises à la corbeille
        // (« Image de la carte introuvable »), alors que la Survie d'origine n'en a pas besoin.
        bool stale = settings.Levels.Any(l => l.IsArena && !ids.Contains(l.Id));
        var missing = State.Levels.Where(l => l.IsArena && ids.Contains(l.Id) && settings.Levels.All(x => x.Id != l.Id)).ToList();
        if (!stale && missing.Count == 0) return settings;
        var s = settings.Clone();
        s.Levels.RemoveAll(l => l.IsArena && !ids.Contains(l.Id));
        s.Levels.AddRange(missing.Select(l => l.Clone()));
        return s;
    }

    /// <summary>Arènes de la Survie du jeu (base actuelle).</summary>
    public List<Sor4.Core.Survival.SurvivalBiome> ReadSurvivalBiomes() => Sor4.Core.Survival.SurvivalConfig.Biomes(LoadBase());

    /// <summary>Rythme de la Survie du jeu : niveaux avant le premier lieu (dojo) et niveaux joués de suite par lieu.</summary>
    public (int BeforePlaces, int ByPlace) ReadSurvivalRhythm() => Sor4.Core.Survival.SurvivalConfig.Rhythm(LoadBase());

    /// <summary>Fonds de carte, ennemis et boss proposés par la page Niveaux.</summary>
    public (List<Sor4.Core.Levels.LevelBase> Bases, List<Sor4.Core.Levels.EnemyKind> Enemies) ReadLevelCatalog()
    {
        var bf = LoadBase();
        var labels = Sor4.Core.Story.StoryCampaign.AvailableLevels(bf).ToDictionary(l => l.Path, l => l.Label);
        return (Sor4.Core.Levels.LevelBuilder.Bases(bf, p => labels.TryGetValue(p, out var l) ? l : p),
                Sor4.Core.Levels.LevelBuilder.EnemyKinds(bf));
    }

    // ---------- Écriture ----------

    /// <summary>Refuse d'écrire si un autre programme tient les images du jeu : mieux vaut le savoir avant de changer quoi que ce soit.</summary>
    internal static void EnsureTexturesFree(string dataDir)
    {
        foreach (var file in Directory.EnumerateFiles(dataDir, "textures*").Where(f => TexturesFileName.IsMatch(Path.GetFileName(f))))
            try { using var _ = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Les images du jeu ({Path.GetFileName(file)}) sont utilisées par un autre programme. " +
                                      "Attendez quelques secondes puis réessayez. Rien n'a été changé dans le jeu.", ex);
            }
    }

    public ApplyResult ApplySettings(TweakSettings settings)
    {
        EnsureNotRunning();
        settings = WithArenas(settings);
        // Une carte neuve sans son image ferait planter le jeu au chargement (texture introuvable) : on arrête avant d'écrire.
        var noImage = settings.Levels.Where(l => l.Map != null && !File.Exists(LevelImagePathIn(l))).ToList();
        if (noImage.Count > 0)
        {
            var arenas = noImage.Where(l => l.IsArena).Select(l => l.Name).ToList();
            var others = noImage.Where(l => !l.IsArena).Select(l => l.Name).ToList();
            string msg = "";
            if (arenas.Count > 0)
                msg += $"La survie « {settings.Survival?.Name} » utilise des arènes dont le dossier a disparu (supprimé ou mis à la corbeille) : " +
                       string.Join(", ", arenas) + ". Retirez-les de cette survie (✏️ Modifier) ou remettez leur dossier dans le dossier des niveaux. ";
            if (others.Count > 0)
                msg += "Image de la carte introuvable pour : " + string.Join(", ", others) + ". Vérifiez le dossier des niveaux (page Niveaux). ";
            throw new FileNotFoundException(msg + "Rien n'a été changé dans le jeu.");
        }
        bool hadMaps = State.Settings.Levels.Any(l => l.Map != null) || State.Settings.Characters.Count > 0;
        bool images = hadMaps || settings.Characters.Count > 0 || settings.Levels.Any(l => l.Map != null);
        if (images) EnsureTexturesFree(Game.DataDir);
        Backups.EnsureBackup(Game, BigfileRel);
        string basePath = BaseBigfilePath();
        TweakReport report;
        string sha;
        if (settings.IsNeutral)
        {
            report = new TweakReport(new Dictionary<string, IReadOnlyList<string>>());
            AtomicFile.Copy(basePath, Game.BigfilePath);
            Bigfile.Load(Game.BigfilePath); // relecture
            sha = FileHash.Sha256File(Game.BigfilePath);
        }
        else
        {
            var bf = Bigfile.Load(basePath);
            // Même règle pour un nouveau personnage : toutes ses images doivent exister avant la première écriture.
            foreach (var c in settings.Characters)
                if (Sor4.Core.Characters.NewCharacterBuilder.Missing(bf, c, CharacterDir(c.Id)) is { Count: > 0 } lost)
                    throw new FileNotFoundException($"Personnage « {c.Name} » : {lost.Count} image(s) introuvable(s). Recréez-le ou retirez-le (page Personnages). Rien n'a été changé dans le jeu.");
            report = TweakEngine.Apply(bf, settings);
            byte[] raw = bf.ToRaw();
            byte[] compressed = Bigfile.Compress(raw);
            AtomicFile.WriteAllBytes(Game.BigfilePath, compressed);
            // Relecture : le fichier écrit doit redonner exactement le flux attendu.
            byte[] reread = Bigfile.DecompressFile(Game.BigfilePath);
            if (FileHash.Sha256(reread) != FileHash.Sha256(raw))
                throw new IOException("Vérification échouée : le bigfile écrit ne se relit pas à l'identique.");
            Bigfile.ParseRaw(reread);
            sha = FileHash.Sha256(compressed);
        }
        State.Settings = settings.Clone();
        State.SettingsEngineRevision = TweakEngineRevision;
        State.LastWritten[BigfileRel] = sha;
        SaveState();
        // Images des cartes neuves : ajoutées aux textures du jeu (ou retirées s'il n'y en a plus).
        if (images)
        {
            try { RebuildTextures(); }
            catch when (settings.Characters.Count > 0)
            {
                // Un personnage sans ses images ferait planter le jeu : on le retire, le reste des réglages est gardé.
                var safe = settings.Clone(); safe.Characters.Clear();
                try { ApplySettings(safe); } catch { /* l'erreur d'origine est plus utile */ }
                throw;
            }
        }
        return new ApplyResult(report, sha, new FileInfo(Game.BigfilePath).Length, basePath);
    }

    // ---------- Mods ----------

    public bool IsActive(string modId) => State.ActiveMods.Any(m => m.Id == modId);

    /// <summary>Dernier compte rendu d'installation des textures (conflits, avertissements).</summary>
    public TextureInstallReport? LastTextureReport { get; private set; }

    /// <summary>Index des noms de textures du jeu (data/texture_table*).</summary>
    public TextureIndex LoadTextureIndex() => TextureIndex.Load(Game.DataDir);

    private static readonly System.Text.RegularExpressions.Regex TexturesFileName =
        new(@"^textures\d*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Vrai pour data/texture_table* et data/textures*.</summary>
    public static bool IsTextureGameFile(string gameRelativePath)
    {
        string name = gameRelativePath.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        return TextureIndex.TableFileName.IsMatch(name) || TexturesFileName.IsMatch(name);
    }

    /// <summary>
    /// Active un mod. S'il contient un bigfile, il est combiné avec ceux déjà actifs (il devient prioritaire), ou les remplace
    /// si <paramref name="combine"/> est faux.
    /// Les mods actifs qui remplacent les mêmes fichiers sont aussi désactivés. Les mods d'images (textures) se combinent
    /// entre eux ; ils sont incompatibles avec un mod qui remplace en entier texture_table* ou textures*.
    /// </summary>
    public ModInfo ActivateMod(string modId, IProgress<double>? progress = null, bool combine = true)
    {
        EnsureNotRunning();
        var mod = Mods.Get(modId) ?? throw new InvalidOperationException("Mod introuvable dans la bibliothèque.");
        bool modTextures = mod.TexturesRecognized > 0;
        if (mod.IsTextureMod && !modTextures && mod.Files.Count == 0)
            throw new InvalidOperationException("Aucune image de ce mod n'a été reconnue. Choisissez « Remplace quel personnage ? » " +
                                                "dans la bibliothèque, puis activez-le.");
        var paths = mod.Files.Select(f => f.GameRelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool modReplacesTextureFiles = paths.Any(IsTextureGameFile);
        bool rebuild = modTextures;
        if (mod.HasBigfile && combine)
        {
            // Combinaison préparée avant de toucher au jeu : si elle échoue, rien n'a changé.
            var together = BigfileMods(State.ActiveMods.Select(m => m.Id).Where(id => id != mod.Id).Append(mod.Id));
            if (together.Count > 1) { Backups.EnsureBackup(Game, BigfileRel); MergedBigfile(together); }
        }
        foreach (var other in State.ActiveMods.ToList())
        {
            if (other.Id == mod.Id || (mod.HasBigfile && other.HasBigfile && !combine) || other.Files.Any(paths.Contains)
                || (modTextures && other.Files.Any(IsTextureGameFile)) || (modReplacesTextureFiles && other.HasTextures))
            {
                rebuild |= other.HasTextures;
                DeactivateModCore(other);
            }
        }
        // Un mod qui remplace la table ou le fichier textures en entier : on retire d'abord nos ajouts.
        if (modReplacesTextureFiles && rebuild)
        {
            RebuildTextures(progress);
            rebuild = false;
        }

        var record = new ActiveModRecord { Id = mod.Id, HasBigfile = mod.HasBigfile, HasTextures = modTextures };
        foreach (var f in mod.Files)
        {
            string target = Path.Combine(new[] { Game.RootPath }.Concat(f.GameRelativePath.Split('/')).ToArray());
            // On garde la configuration Rage Bots existante de l'utilisateur.
            if (f.GameRelativePath.Equals(RageBotsConfig.RelativePath, StringComparison.OrdinalIgnoreCase) && File.Exists(target)) continue;
            Backups.EnsureBackup(Game, f.GameRelativePath);
            if (f.Kind == ModFileKind.Bigfile) continue;
            AtomicFile.Copy(Mods.FilePath(mod.Id, f.GameRelativePath), target, f.Sha256);
            State.LastWritten[f.GameRelativePath] = f.Sha256;
            record.Files.Add(f.GameRelativePath);
        }
        State.ActiveMods.Add(record);
        SaveState();
        if (rebuild)
        {
            try
            {
                RebuildTextures(progress);
            }
            catch
            {
                // Échec : le mod n'est pas marqué actif et on remet les textures dans l'état précédent.
                State.ActiveMods.Remove(record);
                SaveState();
                try { RebuildTextures(); } catch { /* l'erreur d'origine est plus utile */ }
                throw;
            }
        }
        if (mod.Files.Count > 0 && (mod.HasBigfile || State.LastWritten.ContainsKey(BigfileRel) || !State.Settings.IsNeutral))
        {
            try { ApplySettings(State.Settings); } // bigfile de base (celui du mod, ou la combinaison) + réglages
            catch when (mod.HasBigfile && State.ActiveMods.Count(m => m.HasBigfile) > 1)
            {
                // La combinaison ne supporte pas les réglages : le mod ajouté est retiré, les autres restent en place.
                DeactivateModCore(record);
                if (record.HasTextures) RebuildTextures();
                throw;
            }
        }
        return mod;
    }

    private void DeactivateModCore(ActiveModRecord rec)
    {
        foreach (var rel in rec.Files)
        {
            Backups.RestoreOne(Game, rel);
            State.LastWritten.Remove(rel);
        }
        State.ActiveMods.Remove(rec);
        SaveState();
    }

    public void DeactivateMod(string modId, IProgress<double>? progress = null)
    {
        EnsureNotRunning();
        var rec = State.ActiveMods.FirstOrDefault(m => m.Id == modId);
        if (rec == null) return;
        DeactivateModCore(rec);
        if (rec.HasTextures) RebuildTextures(progress);
        if (rec.HasBigfile && State.LastWritten.ContainsKey(BigfileRel)) ApplySettings(State.Settings);
    }

    /// <summary>
    /// Choisit à la main le dossier du jeu remplacé par les images d'un mod (null = automatique), recalcule la correspondance
    /// et, si le mod est actif, réinstalle les textures.
    /// </summary>
    public ModInfo SetTextureTarget(string modId, string? targetFolder, IProgress<double>? progress = null)
    {
        var mod = Mods.Get(modId) ?? throw new InvalidOperationException("Mod introuvable dans la bibliothèque.");
        var rec = State.ActiveMods.FirstOrDefault(m => m.Id == modId);
        if (rec != null) EnsureNotRunning();
        mod.TextureTarget = string.IsNullOrWhiteSpace(targetFolder) ? null : targetFolder;
        ModLibrary.ApplyMatch(mod, LoadTextureIndex());
        Mods.Save(mod);
        if (rec != null)
        {
            bool had = rec.HasTextures;
            rec.HasTextures = mod.TexturesRecognized > 0;
            if (!rec.HasTextures && !rec.HasBigfile && rec.Files.Count == 0) State.ActiveMods.Remove(rec);
            SaveState();
            if (had || rec.HasTextures) RebuildTextures(progress);
        }
        return mod;
    }

    /// <summary>
    /// Reconstruit les textures depuis l'origine : pour chaque fichier textures* concerné, tronque à la longueur d'origine,
    /// puis AJOUTE à la fin les images de tous les mods de textures actifs (du plus ancien au plus récent de la bibliothèque :
    /// le plus récent l'emporte, conflit signalé) et réécrit la table (fichier temporaire + remplacement).
    /// Le gros fichier n'est jamais réécrit en entier. Sans mod de textures actif, tout revient à l'origine (SHA-256 vérifié).
    /// </summary>
    public TextureInstallReport RebuildTextures(IProgress<double>? progress = null)
    {
        EnsureNotRunning();
        var report = new TextureInstallReport();
        var index = LoadTextureIndex();
        var activeIds = State.ActiveMods.Where(a => a.HasTextures).Select(a => a.Id).ToHashSet();
        var mods = Mods.List().Where(m => activeIds.Contains(m.Id)).OrderBy(m => m.ImportedUtc).ToList();

        var wanted = new Dictionary<string, (ModInfo Mod, ModTexture Tex)>(StringComparer.Ordinal);
        foreach (var mod in mods)
            foreach (var t in mod.Textures.Where(t => t.Status == TextureMatchStatus.Recognized && t.Entry != null))
            {
                if (!index.Contains(t.Entry!))
                {
                    report.Warnings.Add($"« {mod.Name} » : la texture {t.Entry} n'existe pas dans votre version du jeu (ignorée).");
                    continue;
                }
                if (wanted.TryGetValue(t.Entry!, out var prev) && prev.Mod.Id != mod.Id)
                    report.Conflicts.Add($"{t.Entry} : « {prev.Mod.Name} » est remplacé par « {mod.Name} »");
                wanted[t.Entry!] = (mod, t);
            }

        var byTable = wanted
            .GroupBy(kv => "data/" + index.TablesOf(kv.Key)[0])
            .ToDictionary(g => g.Key, g => g.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList());
        var known = Backups.LoadManifest(Game).TextureOrigins.Select(o => o.TableRelativePath);
        var levelTex = LevelTextures(report);
        var tables = byTable.Keys.Concat(known).Concat(levelTex.Count > 0 ? new[] { NewTexturesTable } : Array.Empty<string>())
            .Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
        int total = Math.Max(1, wanted.Count), done = 0;

        foreach (var tableRel in tables)
        {
            byTable.TryGetValue(tableRel, out var list);
            bool levelTable = tableRel == NewTexturesTable && levelTex.Count > 0;
            if (levelTable) list ??= new();
            var origin = list != null
                ? Backups.EnsureTextureOrigin(Game, tableRel, progress)
                : Backups.GetTextureOrigin(Game, tableRel)!;
            if (origin.ModifiedBeforeUs)
                report.Warnings.Add($"{origin.TexturesRelativePath} avait déjà été modifié par un autre outil avant SOR4 Mod Studio : " +
                                    "cet état est pris comme « origine ».");
            if (list == null)
            {
                // Plus aucun mod sur ce fichier : retour exact à l'origine, vérifié par SHA-256.
                Backups.TruncateTextures(Game, origin, verifySha: true, progress);
                Backups.RestoreOne(Game, tableRel);
                State.LastWritten.Remove(tableRel);
                report.Restored.Add(origin.TexturesRelativePath);
                continue;
            }
            Backups.TruncateTextures(Game, origin, verifySha: false);
            string backupTable = Backups.GetBackupPath(Game, tableRel) ?? throw new FileNotFoundException("Sauvegarde de " + tableRel + " introuvable.");
            var table = TextureTable.Load(backupTable);
            var positions = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < table.Entries.Count; i++) positions.TryAdd(table.Entries[i].Name.ToLowerInvariant(), i);
            string texturesPath = GamePath(origin.TexturesRelativePath);
            int replaced = 0;
            using (var fs = new FileStream(texturesPath, FileMode.Open, FileAccess.Write, FileShare.None, 1 << 20))
            {
                fs.Seek(0, SeekOrigin.End);
                foreach (var (entry, (mod, tex)) in list)
                {
                    done++;
                    progress?.Report(done / (double)total);
                    if (!positions.TryGetValue(entry, out int i)) continue;
                    byte[] data;
                    try { data = TextureCodec.PngToGameTexture(File.ReadAllBytes(Mods.TexturePath(mod, tex)), out _, out _); }
                    catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
                    {
                        report.Warnings.Add($"« {mod.Name} » : image {tex.ArchivePath} illisible ({ex.Message}), texture d'origine gardée.");
                        continue;
                    }
                    long offset = fs.Position;
                    fs.Write(data, 0, data.Length);
                    table.Entries[i] = table.Entries[i] with { Offset = offset, Size = data.Length };
                    replaced++;
                }
                if (levelTable)
                    foreach (var (name, data) in levelTex)
                    {
                        // Images des cartes neuves : de nouvelles entrées, ajoutées à la fin de la table.
                        long offset = fs.Position;
                        fs.Write(data, 0, data.Length);
                        // Cette table est triée par nom : on garde l'ordre.
                        var entryNew = new TextureEntry(name, offset, data.Length);
                        int at = table.Entries.FindIndex(e => string.CompareOrdinal(e.Name, name) > 0);
                        if (at < 0) table.Entries.Add(entryNew); else table.Entries.Insert(at, entryNew);
                    }
                fs.Flush(true);
            }
            // Les données sont écrites avant la table : en cas d'interruption, l'ancienne table reste valide.
            byte[] bytes = table.ToBytes();
            AtomicFile.WriteAllBytes(GamePath(tableRel), bytes);
            State.LastWritten[tableRel] = FileHash.Sha256(bytes);
            report.Replaced += replaced;
        }
        SaveState();
        LastTextureReport = report;
        return report;
    }

    /// <summary>Table qui reçoit les images des cartes neuves (la plus petite du jeu, pour une sauvegarde rapide).</summary>
    public const string NewTexturesTable = "data/texture_table08";

    /// <summary>Dossier des niveaux (un sous-dossier par niveau, avec niveau.json et ses images).</summary>
    public string LevelsFolder => string.IsNullOrWhiteSpace(State.LevelsFolder) ? Paths.DefaultLevels : State.LevelsFolder!;

    public Sor4.Core.Levels.LevelLibrary LevelLibrary => new(LevelsFolder);

    /// <summary>Ancien emplacement des images (avant 0.1.36), relu pour ranger les niveaux dans leur dossier.</summary>
    public string OldLevelImagePath(string levelId) => Path.Combine(Paths.Root, "niveaux", levelId, "fond.png");

    /// <summary>
    /// Actualise les niveaux depuis le dossier des niveaux : range les niveaux pas encore rangés, relit chaque sous-dossier
    /// (niveau.json modifié, dossier copié ou renommé), et crée un niveau pour chaque sous-dossier qui ne contient que des images.
    /// Renvoie le rapport, plus les niveaux dont le dossier a disparu (gardés dans la liste).
    /// </summary>
    public (Sor4.Core.Levels.LevelScanReport Report, List<Sor4.Core.Levels.CustomLevel> Missing) SyncLevelsFolder(
        Func<string, RgbaImage> decode, Func<string, int, Sor4.Core.Levels.CustomLevel> newLevel)
    {
        var lib = LevelLibrary;
        Directory.CreateDirectory(lib.Root);
        lib.Adopt(State.Levels.Where(l => l.Map != null && l.FolderName == null), l => OldLevelImagePath(l.Id));
        var rep = lib.Scan(decode, newLevel);
        foreach (var lv in rep.Found.Concat(rep.Imported))
        {
            int i = State.Levels.FindIndex(l => l.Id == lv.Id);
            if (i >= 0) State.Levels[i] = lv; else State.Levels.Add(lv);
        }
        var present = rep.Found.Concat(rep.Imported).Select(l => l.Id).ToHashSet();
        var missing = State.Levels.Where(l => l.Map != null && !present.Contains(l.Id)).ToList();
        SaveState();
        return (rep, missing);
    }

    /// <summary>
    /// Change le dossier des niveaux : les sous-dossiers des niveaux actuels y sont copiés (rien n'est effacé de l'ancien).
    /// Renvoie le nombre de niveaux copiés.
    /// </summary>
    public int ChangeLevelsFolder(string folder)
    {
        folder = Path.GetFullPath(folder);
        var old = LevelLibrary;
        if (string.Equals(Path.GetFullPath(old.Root).TrimEnd('\\', '/'), folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return 0;
        Directory.CreateDirectory(folder);
        var target = new Sor4.Core.Levels.LevelLibrary(folder);
        int n = 0;
        foreach (var lv in State.Levels.Where(l => l.Map != null))
        {
            string? src = lv.FolderName != null ? Path.Combine(old.Root, lv.FolderName) : null;
            if (src != null && Directory.Exists(src))
            {
                string name = target.FreeFolderName(lv.FolderName!);
                CopyDir(src, Path.Combine(folder, name));
                if (name != lv.FolderName) { lv.FolderName = name; target.Save(lv, null); }
                n++;
            }
            else { lv.FolderName = null; n += target.Adopt(new[] { lv }, l => OldLevelImagePath(l.Id)); }
        }
        State.LevelsFolder = folder;
        SaveState();
        return n;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), overwrite: false);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>Image de fond d'une carte neuve : « fond.png » dans le sous-dossier du niveau.</summary>
    public string LevelImagePath(string levelId)
    {
        var lv = State.Levels.FirstOrDefault(l => l.Id == levelId) ?? State.Settings.Levels.FirstOrDefault(l => l.Id == levelId);
        return lv == null ? OldLevelImagePath(levelId) : LevelImagePathIn(lv);
    }

    private string LevelImagePathIn(Sor4.Core.Levels.CustomLevel lv)
    {
        var known = State.Levels.FirstOrDefault(l => l.Id == lv.Id) ?? lv;
        if (known.FolderName is { Length: > 0 } f) return Path.Combine(LevelsFolder, f, Sor4.Core.Levels.LevelLibrary.ImageFile);
        string old = OldLevelImagePath(lv.Id);
        return File.Exists(old) ? old : Path.Combine(LevelsFolder, Sor4.Core.Levels.LevelLibrary.SafeName(known.Name), Sor4.Core.Levels.LevelLibrary.ImageFile);
    }

    private List<(string Name, byte[] Data)> LevelTextures(TextureInstallReport report)
    {
        var all = new List<(string, byte[])>();
        foreach (var lv in State.Settings.Levels.Where(l => l.Map != null))
        {
            string file = LevelImagePath(lv.Id);
            if (!File.Exists(file)) { report.Warnings.Add($"Niveau « {lv.Name} » : image de la carte introuvable ({file})."); continue; }
            try { all.AddRange(Sor4.Core.Levels.NewMapBuilder.BuildTextures(lv.Id, Sor4.Core.Levels.MapSupports.Paint(TextureCodec.DecodePng(File.ReadAllBytes(file)), lv.Map!))); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
            {
                report.Warnings.Add($"Niveau « {lv.Name} » : image de la carte illisible ({ex.Message}).");
            }
        }
        foreach (var c in State.Settings.Characters)
            all.AddRange(Sor4.Core.Characters.NewCharacterBuilder.BuildTextures(c.Id, CharacterDir(c.Id)));
        return all;
    }

    // ---------- Nouveaux personnages ----------

    /// <summary>Dossier d'un personnage créé : ses images, son portrait, sa case et son visage.</summary>
    public string CharacterDir(string id) => Path.Combine(Paths.Root, "personnages", "nouveaux", id);

    /// <summary>Garde un personnage déjà préparé sans le mettre dans le jeu (il n'y a plus de place).</summary>
    public void KeepCharacter(Sor4.Core.Characters.NewCharacter c) { PutCharacter(State.Characters, c, null); SaveState(); }

    /// <summary>Ajoute les niveaux et l'histoire d'un fichier de partage ; rien n'est écrit dans le jeu.</summary>
    public ShareReport ImportShare(string file)
    {
        var report = ShareFile.ImportLevels(State, LevelLibrary, file, LoadBase());
        SaveState(); return report;
    }

    /// <summary>Enregistre un personnage déjà préparé (images dans <see cref="CharacterDir"/>) et le met dans le jeu.</summary>
    public void AddCharacter(Sor4.Core.Characters.NewCharacter c, string? replaces = null)
    {
        var s = State.Settings.Clone();
        PutCharacter(s.Characters, c, replaces);
        ApplySettings(s);
        PutCharacter(State.Characters, c, replaces);
        SaveState();
        if (replaces != null && replaces != c.Id && Directory.Exists(CharacterDir(replaces))) Directory.Delete(CharacterDir(replaces), true);
    }

    /// <summary>Ajoute un personnage en fin de liste ; s'il en remplace un, il prend sa place : les parties enregistrées désignent les personnages par leur rang.</summary>
    internal static void PutCharacter(List<Sor4.Core.Characters.NewCharacter> list, Sor4.Core.Characters.NewCharacter c, string? replaces)
    {
        int at = list.FindIndex(x => x.Id == c.Id || x.Id == replaces);
        list.RemoveAll(x => x.Id == c.Id || x.Id == replaces);
        list.Insert(at < 0 ? list.Count : at, c.Clone());
    }

    /// <summary>
    /// Remplace des personnages par leur version refaite (images déjà prêtes), en une seule écriture dans le jeu.
    /// Chacun garde sa place ; ceux qui ne sont pas dans le jeu n'y entrent pas.
    /// </summary>
    public void ReplaceCharacters(IReadOnlyDictionary<string, Sor4.Core.Characters.NewCharacter> renewed)
    {
        var before = State.Settings.Clone(); var s = State.Settings.Clone();
        if (SwapCharacters(s.Characters, renewed) > 0)
            try { ApplySettings(s); }
            catch
            {
                // Échec en cours d'écriture : les anciens personnages, dont les images sont toujours là, reprennent leur place.
                if (State.Settings.Characters.Count != before.Characters.Count || State.Settings.Characters.Any(c => before.Characters.All(b => b.Id != c.Id)))
                    try { ApplySettings(before); } catch { /* l'erreur d'origine est plus utile */ }
                throw;
            }
        SwapCharacters(State.Characters, renewed);
        SaveState();
        foreach (var old in renewed.Keys)
            try { if (Directory.Exists(CharacterDir(old))) Directory.Delete(CharacterDir(old), true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* anciennes images occupées : elles ne servent plus */ }
    }

    internal static int SwapCharacters(List<Sor4.Core.Characters.NewCharacter> list, IReadOnlyDictionary<string, Sor4.Core.Characters.NewCharacter> renewed)
    {
        int n = 0;
        for (int i = 0; i < list.Count; i++) if (renewed.TryGetValue(list[i].Id, out var c)) { list[i] = c.Clone(); n++; }
        return n;
    }

    /// <summary>Autorise ou interdit à un personnage créé de ramasser les armes, sans refaire ses images.</summary>
    public void SetCharacterWeapons(string id, bool allowed, bool holds = false)
    {
        if (State.Settings.Characters.Any(c => c.Id == id && (c.CanPickupWeapons != allowed || c.HoldsWeapons != holds)))
        {
            var s = State.Settings.Clone();
            s.Characters = s.Characters.Select(c => { var n = c.Clone(); if (n.Id == id) { n.CanPickupWeapons = allowed; n.HoldsWeapons = holds; } return n; }).ToList();
            ApplySettings(s);
        }
        foreach (var c in State.Characters.Where(c => c.Id == id)) { c.CanPickupWeapons = allowed; c.HoldsWeapons = holds; }
        SaveState();
    }

    /// <summary>Retire un personnage du jeu ; il reste dans la liste et peut être remis.</summary>
    public void RemoveCharacterFromGame(string id)
    {
        if (State.Settings.Characters.All(c => c.Id != id)) return;
        var s = State.Settings.Clone();
        s.Characters.RemoveAll(c => c.Id == id);
        ApplySettings(s);
    }

    /// <summary>Retire un personnage du jeu et efface ses images.</summary>
    public void DeleteCharacter(string id)
    {
        RemoveCharacterFromGame(id);
        State.Characters.RemoveAll(c => c.Id == id);
        SaveState();
        if (Directory.Exists(CharacterDir(id))) Directory.Delete(CharacterDir(id), true);
    }

    /// <summary>Vrai si des cartes neuves ont besoin de leurs images dans les textures du jeu.</summary>
    public bool HasNewMaps => State.Levels.Any(l => l.Map != null);

    private string GamePath(string rel) => Path.Combine(new[] { Game.RootPath }.Concat(rel.Split('/')).ToArray());

    /// <summary>Désinstalle un mod : le désactive s'il est actif, puis le retire de la bibliothèque.</summary>
    public void UninstallMod(string modId, IProgress<double>? progress = null)
    {
        DeactivateMod(modId, progress);
        Mods.Delete(modId);
    }

    // ---------- Joueurs et bots ----------

    /// <summary>
    /// Applique les réglages des joueurs (par personnage choisi) par-dessus les réglages généraux,
    /// écrit le bigfile, puis la configuration Rage Bots si elle existe. Renvoie les avertissements de conflit.
    /// </summary>
    public PlayerPlan ApplyPlayers(IReadOnlyList<PlayerSetup> players, TweakSettings? general = null, Action<RageBotsConfig>? editBrain = null)
    {
        EnsureNotRunning();
        var plan = PlayerPlanner.Resolve(players);
        var s = (general ?? State.Settings).Clone();
        foreach (var (entry, cs) in plan.PerCharacter)
        {
            s.CanPickupWeapons[entry] = cs.CanPickupWeapons;
            s.HealthByCharacter[entry] = cs.HealthMultiplier;
        }
        ApplySettings(s);
        State.Players = players.Select(p => new PlayerSetup
        {
            Number = p.Number, Enabled = p.Enabled, Kind = p.Kind, CharacterEntry = p.CharacterEntry,
            HealthMultiplier = p.HealthMultiplier, CanPickupWeapons = p.CanPickupWeapons, Color = p.Color, Aggression = p.Aggression,
        }).ToList();
        SaveState();
        var bots = RageBotsConfig.Load(Game);
        if (bots != null)
        {
            var botWarnings = bots.ApplyPlayers(players);
            editBrain?.Invoke(bots);
            SaveBots(bots);
            plan = plan with { Warnings = plan.Warnings.Concat(botWarnings).ToList() };
        }
        return plan;
    }

    /// <summary>Enregistre SoR4Bots.ini (sauvegarde avant la première modification).</summary>
    public void SaveBots(RageBotsConfig bots)
    {
        string path = RageBotsConfig.PathFor(Game);
        byte[] bytes = bots.Doc.ToBytes();
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        Backups.EnsureBackup(Game, RageBotsConfig.RelativePath);
        AtomicFile.WriteAllBytes(path, bytes);
    }

    /// <summary>Tout remettre comme à l'origine (référence vérifiée si disponible, sinon sauvegarde).</summary>
    public RestoreReport RestoreOriginal(IProgress<double>? progress = null)
    {
        EnsureNotRunning();
        var report = Backups.RestoreAll(Game, useVanillaBigfile: true, progress);
        State = new StudioState { Base = State.Base, Stories = State.Stories, Levels = State.Levels, Survivals = State.Survivals, Characters = State.Characters, Ai = State.Ai, LevelsFolder = State.LevelsFolder }; // les histoires, niveaux, survies et réglages d'IA restent enregistrés
        SaveState();
        return report;
    }
}
