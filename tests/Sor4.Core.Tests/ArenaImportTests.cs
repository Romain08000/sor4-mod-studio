using System.Text.Json;
using Sor4.Core.Levels;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public sealed class ArenaImportTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "arenes_" + Guid.NewGuid().ToString("N"));
    private const string Volcano = "survival_volcano_2", Temple = "survival_temple_5";
    private static readonly SurvivalBiome[] Places = { new("survival_dojo_0", "Dojo", true, 1), new("survival_retro_6", "Rétro", false, 0), new("survival_factory_1", "Usine", false, 4), new(Volcano, "Volcan", false, 2), new(Temple, "Temple", false, 3) };

    public ArenaImportTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    private static RgbaImage Img(int w, int h) { var px = new byte[w * h * 4]; Array.Fill(px, (byte)255); return new RgbaImage(w, h, px, false); }
    private static RgbaImage Decode(string f) => TextureCodec.DecodePng(File.ReadAllBytes(f));

    private string Map(string folder, CustomLevel lv, RgbaImage? img, string image = LevelLibrary.ImageFile)
    {
        string d = Path.Combine(_dir, folder); Directory.CreateDirectory(d);
        if (img != null) File.WriteAllBytes(Path.Combine(d, image), TextureCodec.EncodePng(img));
        string f = Path.Combine(d, LevelLibrary.LevelFile); File.WriteAllBytes(f, JsonSerializer.SerializeToUtf8Bytes(lv));
        return f;
    }

    [Fact]
    public void Image_d_une_carte_choisie_n_est_pas_importee_deux_fois()
    {
        string a = Path.Combine(_dir, "a", "niveau.json"), b = Path.Combine(_dir, "a", "fond.png"), c = Path.Combine(_dir, "usine.jpg");
        Assert.Equal(new[] { a, c }.Order(), ArenaImport.Sources(new[] { b, a, c, c }).Order());
    }

    [Fact]
    public void Dossier_depose_donne_ses_images_et_ses_cartes()
    {
        string img = Path.Combine(_dir, "a.PNG"); File.WriteAllText(img, ""); File.WriteAllText(Path.Combine(_dir, "notes.txt"), "");
        string map = Map("carte", new CustomLevel(), Img(4, 4));
        Assert.Equal(new[] { img, map }.Order(), ArenaImport.Sources(new[] { _dir }).Order());
        Assert.Equal(new[] { map }, ArenaImport.Sources(new[] { Path.Combine(_dir, "carte") }));
    }

    [Theory]
    [InlineData("Mon Usine-02", "survival_factory_1")]
    [InlineData("volcan_rouge", Volcano)]
    [InlineData("RÉTRO", "survival_retro_6")]
    [InlineData("esclave", null)]      // « lave » seulement en mot entier
    [InlineData("gladiateur", null)]   // lieu absent de la liste
    public void Lieu_d_apres_le_nom(string name, string? expected) => Assert.Equal(expected, ArenaImport.BiomeFromName(name, Places));

    [Fact]
    public void Images_reparties_dans_les_lieux_les_moins_remplis_retro_en_dernier()
    {
        var mine = new List<string?>();
        for (int i = 0; i < 4; i++) mine.Add(ArenaImport.EmptiestBiome(Places, mine));
        Assert.Equal(new[] { "survival_dojo_0", "survival_dojo_0", Volcano, "survival_dojo_0" }, mine);
    }

    [Fact]
    public void Survie_reste_dans_la_limite_par_lieu()
    {
        CustomLevel A() => new() { Map = NewMapBuilder.NewArena(Volcano) };
        var few = ArenaImport.Survival("s", Enumerable.Range(0, 6).Select(_ => A()), Places, out int none);
        Assert.False(few.ArenasOnly); Assert.Equal((6, 0), (few.Arenas.Count, none));
        var many = ArenaImport.Survival("s", Enumerable.Range(0, 10).Select(_ => A()), Places, out int left);
        Assert.True(many.ArenasOnly); Assert.Equal((8, 2), (many.Arenas.Count, left));
    }

    [SampleFact]
    public void Image_seule_devient_une_arene_que_le_jeu_accepte()
    {
        var bf = Samples.Vanilla(); string f = Path.Combine(_dir, "temple perdu.png"); File.WriteAllBytes(f, TextureCodec.EncodePng(Img(1600, 700)));
        var a = ArenaImport.Read(f, Decode, bf, null, Volcano);
        Assert.Equal(("temple perdu", Temple), (a.Level.Name, a.Level.Map!.Arena));
        Assert.Equal((a.Level.Map.WidthPx, a.Level.Map.HeightPx), (a.Image.Width, a.Image.Height));
        Assert.Equal(3, NewMapBuilder.WriteArena(bf, a.Level.Id, a.Level.StagePath(0), a.Level.Map).Count());
        Assert.Equal(Volcano, ArenaImport.Read(f, Decode, bf, Volcano, Temple).Level.Map!.Arena);   // le lieu choisi l'emporte
    }

    [SampleFact]
    public void Arene_avec_ses_reglages_est_gardee_sous_un_nouvel_identifiant()
    {
        var bf = Samples.Vanilla(); var lv = new CustomLevel { Id = "ancien", Name = "Cratère", FolderName = "x", Map = NewMapBuilder.NewArena(Volcano) };
        var st = lv.Map!.Stops[0]; st.Trap = TrapKind.Lava; st.GroundItems = 2; st.Props.Add(new MapProp { Kind = "boule_pierre", Spot = new MapSpot { X = 0.3, Depth = 0.4 } });
        lv.Map.Lights.Add(new MapLight { XPx = 500, YPx = 600 }); lv.Map.FloorTopPx = 380;
        string f = Map("Cratère", lv, Img(lv.Map.WidthPx, lv.Map.HeightPx)); var before = File.ReadAllBytes(f);
        var a = ArenaImport.Read(f, Decode, bf, null, Temple); var m = a.Level.Map!;
        Assert.NotEqual("ancien", a.Level.Id); Assert.Null(a.Level.FolderName); Assert.Null(a.Note);
        Assert.Equal((Volcano, 380, TrapKind.Lava, 2), (m.Arena, m.FloorTopPx, m.Stops[0].Trap, m.Stops[0].GroundItems));
        Assert.Equal(0.3, Assert.Single(m.Stops[0].Props).Spot.X); Assert.Single(m.Lights);
        Assert.Equal(before, File.ReadAllBytes(f));
        NewMapBuilder.WriteArena(bf, a.Level.Id, a.Level.StagePath(0), m);
    }

    [SampleFact]
    public void Niveau_devient_une_arene_sans_ses_etapes()
    {
        var bf = Samples.Vanilla(); var map = new NewMapSpec { WidthPx = 6000, FloorBottomPx = 50, FloorTopPx = 400, GameArt = true, Ambience = "pluie", Source = NewMapSpec.SourceAi };
        for (int i = 0; i < 3; i++) map.Stops.Add(new MapStop { Enemies = { new StopEnemy { Character = "x", Count = 3 } } });
        var a = ArenaImport.Read(Map("Quai", new CustomLevel { Name = "Quai", Map = map }, Img(6000, 1400)), Decode, bf, null, Volcano); var m = a.Level.Map!;
        Assert.Equal((Volcano, 50, 400, "pluie", (bool?)true), (m.Arena, m.FloorBottomPx, m.FloorTopPx, m.Ambience, m.GameArt));
        Assert.Empty(Assert.Single(m.Stops).Enemies); Assert.InRange(a.Image.Width, NewMapBuilder.ArenaMinWidthPx, NewMapBuilder.ArenaMaxWidthPx); Assert.NotNull(a.Note);
        NewMapBuilder.WriteArena(bf, a.Level.Id, a.Level.StagePath(0), m);
    }

    [SampleFact]
    public void Fichiers_inutilisables_refuses_en_clair()
    {
        var bf = Samples.Vanilla(); var ok = new CustomLevel { Name = "A", Map = NewMapBuilder.NewArena(Volcano) };
        string Err(string f) => Assert.Throws<InvalidDataException>(() => ArenaImport.Read(f, Decode, bf, null, Volcano)).Message;
        Assert.Contains("même dossier", Err(Map("sans", ok, null)));
        string bad = Path.Combine(_dir, "autre.json"); File.WriteAllText(bad, "[1,2]"); Assert.Contains("ne décrit pas", Err(bad));
        File.WriteAllText(bad, "{\"Map\":{\"Stops\":null}}"); Assert.Contains("ne décrit pas", Err(bad));
        var prop = ok.Clone(); prop.Map!.Stops[0].Props.Add(new MapProp { Kind = "inconnu" }); Assert.Contains("élément de décor", Err(Map("prop", prop, Img(3200, 1400))));
    }
}
