using System.IO.Compression;
using Sor4.Core.Characters;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

/// <summary>Partage d'un personnage, d'un niveau ou d'une histoire dans un seul fichier.</summary>
public class ShareFileTests
{
    private static RgbaImage Plain(int w, int h, byte v = 90) { var px = new byte[w * h * 4]; Array.Fill(px, v); for (int i = 3; i < px.Length; i += 4) px[i] = 255; return new RgbaImage(w, h, px, premultiplied: false); }

    private static CustomLevel Level(string name, bool? gameArt = false)
    {
        var s = new NewMapSpec { WidthPx = 9000, HeightPx = MapImage.StandardHeight, Source = NewMapSpec.SourceImage, GameArt = gameArt };
        s.Stops.Add(new MapStop { Enemies = { new() { Character = "characters/sor4_enemies/galsia/chrsor4_l0_galsia", Count = 3 } } });
        s.Stops.Add(new MapStop { Enemies = { new() { Character = "characters/sor4_enemies/galsia/chrsor4_l0_galsia", Count = 2 } } });
        NewMapBuilder.Spread(s);
        return new CustomLevel { Name = name, Map = s };
    }

    private static NewCharacter Hero(string dir)
    {
        var body = PhotoBody.All[0];
        new PhotoSave(PhotoColors.Default, PhotoHeads.Order.ToDictionary(v => v, _ => Plain(PhotoCharacter.HeadSize, PhotoCharacter.HeadSize))).Write(dir);
        return new NewCharacter { Id = "pabc", Name = "Testeur", Source = "characters/sor4_playables/chrsor4axel", Outfit = body.Outfit, Health = 120, Damage = 1.2 };
    }

    [Fact]
    public void Un_personnage_arrive_avec_ses_reglages_un_nouvel_identifiant_et_un_nom_libre()
    {
        using var t = new TempDir(); string dir = t.Sub("perso"), file = Path.Combine(t.Path, "a" + ShareFile.Extension); var c = Hero(dir);
        ShareFile.ExportCharacter(c, dir, file, "1.3.0");
        var (got, save) = ShareFile.ReadCharacter(file, new[] { c });
        Assert.NotEqual(c.Id, got.Id); Assert.Equal((120d, 1.2), (got.Health, got.Damage)); Assert.Equal(PhotoColors.Default, save.Colors);
        Assert.NotEqual(NewCharacter.GameName(c.Name), NewCharacter.GameName(got.Name)); Assert.EndsWith(" 2", NewCharacter.GameName(got.Name));
        // Rien d'autre que les têtes dessinées et le descriptif : ni photo, ni image du jeu.
        using var zip = ZipFile.OpenRead(file);
        Assert.Equal(PhotoHeads.Order.Select(v => $"tetes/{v}.png").Append("partage.json").Order(), zip.Entries.Select(e => e.FullName).Order());
    }

    [SampleFact]
    public void Une_histoire_arrive_avec_ses_niveaux_sans_rien_remplacer()
    {
        using var t = new TempDir(); var a = new StudioState(); var libA = new LevelLibrary(t.Sub("a")); var bf = Samples.Vanilla(); var lv = Level("Docks");
        libA.Save(lv, Plain(9000, MapImage.StandardHeight)); a.Levels.Add(lv);
        string game = StoryCampaign.ReadChapters(bf)[0][0];
        var story = new CustomStory { Name = "Saga", Chapters = { new() { game, lv.StagePath(0) } } }; a.Stories.Add(story);
        string file = Path.Combine(t.Path, "s" + ShareFile.Extension);
        Assert.Equal(1, ShareFile.ExportStory(story, a.Levels, libA, file, "1.3.0"));

        // Ouvert sur le même PC : une copie s'ajoute, l'original ne bouge pas.
        var r = ShareFile.ImportLevels(a, libA, file, bf);
        Assert.Equal(new[] { "Docks", "Docks (2)" }, a.Levels.Select(l => l.Name)); Assert.Equal(new[] { "Saga", "Saga (2)" }, a.Stories.Select(s => s.Name));
        Assert.NotEqual(lv.Id, r.Levels[0].Id); Assert.Equal(new[] { game, r.Levels[0].StagePath(0) }, r.Story!.Chapters[0]);
        Assert.NotEqual(libA.FolderOf(lv), libA.FolderOf(r.Levels[0])); Assert.True(File.Exists(Path.Combine(libA.FolderOf(r.Levels[0]), LevelLibrary.ImageFile)));
    }

    [SampleFact]
    public void Une_survie_arrive_avec_ses_arenes_et_ses_reglages()
    {
        using var t = new TempDir(); var a = new StudioState(); var lib = new LevelLibrary(t.Sub("a")); var bf = Samples.Vanilla(); string file = Path.Combine(t.Path, "v" + ShareFile.Extension);
        var places = SurvivalConfig.Biomes(bf);
        foreach (var p in new[] { places[0], places[2] })
        {
            var spec = NewMapBuilder.RandomArena(p.Key, new Random(3)); spec.Source = NewMapSpec.SourceImage; spec.GameArt = false;
            var lv = new CustomLevel { Name = "Arène " + p.Key, Map = spec }; lib.Save(lv, Plain(spec.WidthPx, spec.HeightPx)); a.Levels.Add(lv);
        }
        var sv = new CustomSurvival { Name = "Nuit", StartPercent = 60, PauseSeconds = 4, HealingItem = SurvivalConfig.Chicken, ArenasOnly = true, Arenas = a.Levels.Select(l => l.Id).ToList() }; a.Survivals.Add(sv);
        Assert.Equal(2, ShareFile.ExportSurvival(sv, a.Levels, lib, file, "1.7.0"));
        Assert.Equal(2, ShareFile.Read(file).Format);

        var r = ShareFile.ImportLevels(a, lib, file, bf); var got = r.Survival!;
        Assert.Equal(new[] { "Nuit", "Nuit (2)" }, a.Survivals.Select(s => s.Name)); Assert.Equal((60, 4d, SurvivalConfig.Chicken, true), (got.StartPercent, got.PauseSeconds, got.HealingItem, got.ArenasOnly));
        Assert.Equal(4, a.Levels.Count); Assert.Equal(r.Levels.Select(l => l.Id), got.Arenas); Assert.Empty(got.Arenas.Intersect(sv.Arenas));

        // Sans arène, seuls les réglages partent ; les autres partages gardent le format des versions précédentes.
        Assert.Equal(0, ShareFile.ExportSurvival(new CustomSurvival { Name = "Simple" }, a.Levels, lib, file, "1.7.0")); Assert.Equal("Simple", ShareFile.ImportLevels(a, lib, file, bf).Survival!.Name);
        ShareFile.ExportLevel(a.Levels[0], lib, file, "1.7.0"); Assert.Equal(1, ShareFile.Read(file).Format);
    }

    [Fact]
    public void Une_carte_faite_de_decors_du_jeu_ne_part_pas()
    {
        using var t = new TempDir(); var lib = new LevelLibrary(t.Sub("a")); string file = Path.Combine(t.Path, "n" + ShareFile.Extension);
        var game = Level("Rue", gameArt: true); lib.Save(game, Plain(100, 100));
        Assert.Throws<InvalidDataException>(() => ShareFile.ExportLevel(game, lib, file, "1.3.0")); Assert.False(File.Exists(file));
        Assert.Single(ShareFile.Unsure(new[] { Level("Ancienne", gameArt: null), Level("À moi") }));
    }

    [SampleFact]
    public void Un_fichier_bricole_est_refuse_sans_laisser_de_trace()
    {
        using var t = new TempDir(); var lib = new LevelLibrary(t.Sub("a")); var bf = Samples.Vanilla(); string file = Path.Combine(t.Path, "n" + ShareFile.Extension);
        var lv = Level("Docks"); lib.Save(lv, Plain(64, 64)); ShareFile.ExportLevel(lv, lib, file, "1.3.0");   // image d'une autre taille que celle annoncée
        var s = new StudioState(); string rootB = t.Sub("b"); var libB = new LevelLibrary(rootB);
        Assert.Contains("taille attendue", Assert.Throws<InvalidDataException>(() => ShareFile.ImportLevels(s, libB, file, bf)).Message);
        Assert.Empty(s.Levels); Assert.Empty(Directory.GetDirectories(rootB));

        lib.Save(lv, Plain(9000, MapImage.StandardHeight)); lv.Map!.Stops[0].Enemies[0].Character = "characters/inconnu"; ShareFile.ExportLevel(lv, lib, file, "1.3.0");
        Assert.Contains("characters/inconnu", Assert.Throws<InvalidDataException>(() => ShareFile.ImportLevels(s, libB, file, bf)).Message);

        foreach (var json in new[] { "{}", "pas du json", "{\"Format\":99}", "{\"Levels\":[null]}", "{\"Levels\":null}" })
        {
            File.Delete(file); using (var zip = ZipFile.Open(file, ZipArchiveMode.Create)) using (var w = new StreamWriter(zip.CreateEntry("partage.json").Open())) w.Write(json);
            Assert.Throws<InvalidDataException>(() => ShareFile.ImportLevels(s, libB, file, bf));
        }
        File.WriteAllText(file, "rien"); Assert.Throws<InvalidDataException>(() => ShareFile.Read(file));
        Assert.Empty(s.Levels); Assert.Empty(Directory.GetDirectories(rootB));
    }
}
