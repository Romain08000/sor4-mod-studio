using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class MapPlacesTests
{
    private const string Galsia = "characters/sor4_enemies/galsia/chrsor4_l0_galsia";

    private static NewMapSpec Spec(string? scene, StopEvent e = StopEvent.None)
    {
        var s = new NewMapSpec { WidthPx = NewMapBuilder.WidthFor(2), HeightPx = MapImage.StandardHeight, Prompt = scene };
        for (int i = 0; i < 2; i++) s.Stops.Add(new MapStop { Position = i, Crates = 3, Event = i == 0 ? e : StopEvent.None, Enemies = { new() { Character = Galsia, Count = 4 } } });
        return s;
    }

    [Theory]
    [InlineData("Une ruelle urbaine étroite pavée, encombrée de poubelles et éclairée par de vieux lampadaires vacillants.", "rue")]
    [InlineData("Des quais de chargement rouillés au bord d'un fleuve sombre, bordés de conteneurs métalliques et de grues.", "port")]
    [InlineData("Une grande avenue commerçante de la ville, envahie par les enseignes lumineuses au néon et les vitrines brisées.", "rue")]
    [InlineData("Un quai de station de métro souterrain carrelé de blanc, jonché de journaux et traversé par des rails électrifiés.", "metro")]
    [InlineData("Un vaste chantier de construction en plein air avec des échafaudages en acier et des tas de matériaux de chantier.", "chantier")]
    [InlineData("La piste de danse survoltée d'une discothèque branchée, avec des jeux de lumière aveuglants et un bar saccagé.", "club")]
    [InlineData("Un centre commercial de luxe à plusieurs étages, avec de larges escalators en panne et des fontaines asséchées.", "luxe")]
    [InlineData("Les toits plats de gratte-ciels interconnectés par des passerelles de secours, dominant l'horizon urbain nocturne.", "toits")]
    [InlineData("Un immense entrepôt logistique sombre rempli de caisses en bois empilées jusqu'au plafond et de chariots élévateurs.", "usine")]
    [InlineData("Un laboratoire souterrain high-tech aux parois métalliques, rempli d'ordinateurs centraux et de cuves de produits chimiques.", "labo")]
    [InlineData("L'étage supérieur d'une tour ultra-moderne aux immenses baies vitrées offrant une vue panoramique sur la ville en flammes.", "bureau")]
    [InlineData("Le luxueux salon du chef suprême, somptueusement décoré avec des tapis épais, des statues de marbre et des œuvres d'art.", "luxe")]
    public void The_place_is_read_from_the_description(string scene, string key) => Assert.Equal(key, MapPlaces.Detect(scene)?.Key);

    [Fact]
    public void Every_arena_and_story_scene_has_a_place()
    {
        foreach (var (name, scene, _) in Sor4.Core.Story.StoryGenerator.Scenes) Assert.True(MapPlaces.Detect(scene) != null, name);
        Assert.Equal("temple", MapPlaces.Detect(NewMapBuilder.ArenaScene("survival_gladiator_3"))?.Key);
        Assert.Null(MapPlaces.Detect("zzz"));
    }

    [Fact]
    public void Crates_follow_the_place_unless_chosen_by_hand()
    {
        var s = Spec("salon luxueux d'un penthouse");
        foreach (var st in s.Stops) st.CrateKind = "objects/object_garbage_standart";
        var luxe = MapPlaces.All.First(p => p.Key == "luxe").Crates;
        Assert.All(s.Stops.SelectMany(st => NewMapBuilder.CratePlaces(s, st)), c => Assert.Contains(c.Object, luxe));
        s.Stops[0].CrateChosen = true;
        Assert.All(NewMapBuilder.CratePlaces(s, s.Stops[0]), c => Assert.Equal("objects/object_garbage_standart", c.Object));
        Assert.True(s.Clone().Stops[0].CrateChosen);
        s.Place = "club";                                                          // lieu imposé
        Assert.Equal("club", MapPlaces.Of(s.Clone())!.Key);
        Assert.Contains("bar_", NewMapBuilder.CratePlaces(s, s.Stops[1])[0].Object);
        var unknown = Spec(null); unknown.Stops[0].CrateKind = "objects/object_vase";
        Assert.All(NewMapBuilder.CratePlaces(unknown, unknown.Stops[0]), c => Assert.Equal("objects/object_vase", c.Object));
    }

    [Fact]
    public void Every_place_has_its_drawings_and_known_crates()
    {
        foreach (var p in MapPlaces.All)
        {
            var art = MapPlaces.Art("buse_" + p.Nozzle);
            var (x, y) = MapPlaces.Mouths[p.Nozzle];
            Assert.InRange(art.Width, 60, 260);
            Assert.InRange(x, art.Width * 2 / 3, art.Width);
            Assert.InRange(art.Height - y, MapSupports.JetAbove - 5, MapSupports.JetAbove + 45);   // posé là où le feu brûle
            Assert.True(MapPlaces.Art("mur_" + p.Wall).Width >= 700);
            Assert.NotNull(MapPlaces.Art("feu_" + p.Fire)); Assert.NotNull(MapPlaces.Art("torche_" + p.Torch));
            Assert.All(p.Crates, c => Assert.Contains(NewMapBuilder.CrateKinds, k => k.Path == c));
        }
    }

    [Fact]
    public void Crates_leave_the_flame_throwers_clear()
    {
        var s = Spec("ruelle", StopEvent.FlameThrowers); s.Stops[0].Crates = NewMapBuilder.MaxCrates;
        foreach (var f in MapEffects.StopFlames(s))
            Assert.All(NewMapBuilder.CratePlaces(s, s.Stops[0]), c => Assert.True(Math.Abs(c.X - f.X) >= 2.5));
    }

    [SampleFact]
    public void Every_crate_exists_in_the_game()
    {
        var bf = Samples.Vanilla();
        Assert.All(NewMapBuilder.CrateKinds, k => Assert.NotNull(bf.Find("DestroyableObjectData", k.Path)));
    }

    [Fact]
    public void Flame_throwers_are_painted_with_their_mouth_where_the_fire_starts()
    {
        var img = new RgbaImage(NewMapBuilder.WidthFor(2), MapImage.StandardHeight, Enumerable.Repeat((byte)200, NewMapBuilder.WidthFor(2) * MapImage.StandardHeight * 4).ToArray(), premultiplied: false);
        var street = Spec("ruelle sombre", StopEvent.FlameThrowers); var palace = Spec("penthouse luxueux", StopEvent.FlameThrowers);
        var a = MapSupports.Paint(img, street); var b = MapSupports.Paint(img, palace);
        Assert.NotEqual(a.Pixels, b.Pixels);                                        // une matière par lieu
        foreach (var f in MapEffects.StopFlames(palace))
        {
            int x = (int)((f.X - NewMapBuilder.Left) * 100), y = img.Height - (int)((f.Y - NewMapBuilder.Bottom) * 100) - MapSupports.JetAbove;
            bool Painted(int px) { for (int dy = -6; dy <= 6; dy++) if (b.Pixels[((y + dy) * img.Width + px) * 4 + 2] < 190) return true; return false; }
            Assert.True(Painted(x + (f.FacingLeft ? 40 : -40)));                    // le dessin derrière le départ du feu
            Assert.False(Painted(x + (f.FacingLeft ? -60 : 60)));                   // rien devant
        }
    }

    [Fact]
    public void LEntreeDeLaPorteDescendJusquAuSol()
    {
        int w = NewMapBuilder.WidthFor(2), h = MapImage.StandardHeight;
        var img = new RgbaImage(w, h, Enumerable.Repeat((byte)200, w * h * 4).ToArray(), premultiplied: false);
        var s = Spec("toits de la ville", StopEvent.DoorBreak);
        var b = MapSupports.Paint(img, s); int x = MapEffects.DoorwaysPx(s)[0], floor = h - s.FloorTopPx;
        foreach (int px in new[] { x - 200, x + 80, x + 350 })            // pan gauche, sous la porte, pan droit
            for (int y = floor - 100; y <= floor; y++)
                Assert.False(b.Pixels.AsSpan((y * w + px) * 4, 3).SequenceEqual(img.Pixels.AsSpan((y * w + px) * 4, 3)) && b.Pixels.AsSpan(((y + 1) * w + px) * 4, 3).SequenceEqual(img.Pixels.AsSpan(((y + 1) * w + px) * 4, 3)), $"vide sous l'entrée en {px},{y}");
    }
}
