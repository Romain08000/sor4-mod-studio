using Sor4.Core.Characters;
using Sor4.Core.Textures;
using Xunit;

namespace Sor4.Core.Tests;

public class ColorSaveTests
{
    [Fact]
    public void Couleurs_choisies_relues_a_l_identique()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sor4-couleurs-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(ColorSave.Exists(dir));
            var zone = new RecolorRule(210, 210, 2) { MinS = 0.2, MaxS = 0.9, MinV = 0.1, MaxV = 0.8, Grey = true, RegionBins = new HashSet<int> { 7, 3 }, Bins = new HashSet<int> { 3, 7, 9 }, Average = new Hsv(210, 0.5, 0.4), Name = "Bleu, en bas" };
            new ColorSave { Outfit = "tenue", Choices = { ColorChoice.Of(zone, new Hsv(12, 0.7, 0.6)) } }.Write(dir);

            var read = ColorSave.Read(dir); var choice = Assert.Single(read.Choices); var back = choice.Zone(Array.Empty<Zone>())!;
            Assert.Equal("tenue", read.Outfit); Assert.Equal(new Hsv(12, 0.7, 0.6), choice.Chosen);
            Assert.Equal((210d, 2d, 0.2, 0.9, 0.1, 0.8, true, "Bleu, en bas"), (back.FromHue, back.Tolerance, back.MinS, back.MaxS, back.MinV, back.MaxV, back.Grey, back.Name));
            Assert.Equal(zone.Average, back.Average); Assert.True(back.RegionBins!.SetEquals(zone.RegionBins)); Assert.True(back.Bins!.SetEquals(zone.Bins));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Partie_nommee_retrouvee_sur_la_tenue()
    {
        var model = PartModel.For("animatedsprites/sor4/playables/sprsor4axel")!;
        var named = Enumerable.Range(0, model.Parts.Count).Select(i => new Zone(new RecolorRule(0, 0) { Model = model, Part = i }, i == 1 ? 0 : 10)).ToList();
        Assert.Same(named[2].Rule, ColorChoice.Of(named[2].Rule, new Hsv(1, 1, 1)).Zone(named));
        Assert.Null(ColorChoice.Of(named[1].Rule, new Hsv(1, 1, 1)).Zone(named));      // pas visible sur cette tenue
    }

    [Fact]
    public void Fichier_abime_signale_clairement()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sor4-couleurs-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try { new ColorSave().Write(dir); File.WriteAllText(Directory.GetFiles(dir).Single(), "{"); Assert.Throws<InvalidDataException>(() => ColorSave.Read(dir)); }
        finally { Directory.Delete(dir, true); }
    }
}
