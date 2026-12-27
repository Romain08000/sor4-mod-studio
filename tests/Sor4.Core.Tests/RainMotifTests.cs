using Sor4.Core.Levels;
namespace Sor4.Core.Tests;
public class RainMotifTests
{
    [Fact]
    public void Rain_covers_the_whole_screen_height_and_width()
    {
        // Carte de 8 000 px de large et 1 400 px de haut, bas de la carte à -4 unités (-400 px).
        var c = MapEffects.RainCurtains(-13, -13 + 80, -4, 1400);
        foreach (var (x, y) in c)
        {
            Assert.True(y - MapEffects.RainSpriteHeight / 2 <= -400, "le bas du sol doit être couvert");
            Assert.True(y + MapEffects.RainSpriteHeight / 2 >= 1000 + 200, "le haut de l'écran doit être couvert");
        }
        var xs = c.Select(p => p.X).OrderBy(x => x).ToList();
        Assert.True(xs[0] <= -1300 && xs[^1] >= -1300 + 8000);
        Assert.All(xs.Zip(xs.Skip(1)), p => Assert.True(p.Second - p.First < 208, "pas de bande sans pluie"));
    }
}

public class AiImageLightsTests
{
    [Fact]
    public void No_automatic_drawn_supports_on_an_ai_painted_image()
    {
        var spec = new NewMapSpec { WidthPx = 8000, HeightPx = 1400, FloorTopPx = 700, FloorBottomPx = 1350, AutoLights = "feu" };
        Assert.NotEmpty(MapSupports.Effective(spec));                 // image dessinée par le logiciel : tonneaux posés
        spec.Source = NewMapSpec.SourceAi;
        Assert.Empty(MapSupports.Effective(spec));                    // image peinte par l'IA : aucun
        spec.Lights.Add(new MapLight { Kind = "torche", XPx = 900, YPx = 800 });
        Assert.Single(MapSupports.Effective(spec));                   // celles posées à la main restent
    }
}

public class GateThemeTests
{
    [Fact]
    public void Prison_gate_is_only_drawn_for_prisons()
    {
        var rnd = new Random(3);
        var draws = Enumerable.Range(0, 300).Select(_ => MapEffects.SuggestEvent("un chantier de construction en plein centre-ville", rnd)).ToList();
        Assert.DoesNotContain(StopEvent.Gate, draws);
        Assert.Contains(StopEvent.FlameThrowers, draws.Concat(Enumerable.Range(0, 300).Select(_ => MapEffects.RandomEvent("un entrepôt", rnd))));
        Assert.True(MapEffects.EventFits("le commissariat et ses cellules", StopEvent.Gate));
        Assert.False(MapEffects.EventFits("un entrepôt sur les quais", StopEvent.Gate));
        Assert.True(MapEffects.EventFits("un entrepôt sur les quais", StopEvent.DoorBreak));
    }
}
