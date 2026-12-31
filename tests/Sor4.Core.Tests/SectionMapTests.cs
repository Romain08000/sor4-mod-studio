using Sor4.Core.Story;
using Sor4.Core.Textures;
namespace Sor4.Core.Tests;

public class SectionMapTests
{
    static RgbaImage Plain(int w, int h, byte v) { var px = new byte[w * h * 4]; for (int i = 0; i < px.Length; i += 4) { px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; } return new RgbaImage(w, h, px, false); }

    [Fact]
    public void Plan_covers_the_width_with_whole_sections()
    {
        Assert.Equal(3258, SectionMap.SectionWidth(2048, 880));
        Assert.Equal((7, 21300), SectionMap.Plan(21300, 0, 2048, 880, 6000, 40000));
        // Une longue carte a assez de tronçons pour ne pas répéter son début.
        foreach (int width in new[] { 24400, 27500, 40000 }) { var (k, _) = SectionMap.Plan(width, 0, 1920, 1408, 6000, 40000); Assert.True(k * SectionMap.SectionWidth(1920, 1408) >= width); }
        var (n, w) = SectionMap.Plan(8000, 4, 2048, 880, 6000, 40000);
        Assert.Equal(4, n); Assert.Equal(4 * 3258, w);
    }

    [Fact]
    public void Stitch_and_seam_paste_only_touch_the_band()
    {
        var map = SectionMap.Stitch(new[] { Plain(2048, 880, 10), Plain(2048, 880, 200) });
        Assert.Equal(4096, map.Width);
        Assert.Equal(new[] { 2048 }, SectionMap.Joins(2, 2048));
        int x0 = SectionMap.WindowX(2048, map.Width), c = 2048 - x0;
        Assert.Equal(512, c);
        SectionMap.PasteSeam(map, x0, Plain(1024, 880, 120), c);
        byte At(int x) => map.Pixels[(400 * map.Width + x) * 4];
        Assert.Equal(120, At(2048)); Assert.Equal(120, At(2048 - SectionMap.SeamHalf)); Assert.Equal(10, At(x0)); Assert.Equal(200, At(x0 + 1023));
        Assert.Equal(10, At(2048 - SectionMap.SeamHalf - SectionMap.SeamFeather - 1));
        var mask = SectionMap.SeamMask(1024, 880, c);
        Assert.Equal(255, mask.Pixels[(10 * 1024 + c) * 4]); Assert.Equal(0, mask.Pixels[(10 * 1024 + 5) * 4]);
    }

    [Fact]
    public void Prompts_vary_by_section_and_stay_french()
    {
        var a = SectionMap.SectionPrompt("ruelle sombre", 0, 3, null, 7); var b = SectionMap.SectionPrompt("ruelle sombre", 1, 3, null, 7);
        Assert.NotEqual(a, b); Assert.Contains("Tronçon 1 sur 3", a); Assert.Contains("ruelle sombre", SectionMap.SeamPrompt("ruelle sombre", null));
    }
}

public class SectionSeamInitTests
{
    [Fact]
    public void Seam_init_blurs_only_the_band()
    {
        var px = new byte[1024 * 64 * 4];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 1024; x++) { int i = (y * 1024 + x) * 4; byte v = (byte)(x < 512 ? 0 : 255); px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; }
        var win = new Sor4.Core.Textures.RgbaImage(1024, 64, px, false);
        var o = SectionMap.SeamInit(win, 512);
        byte At(int x) => o.Pixels[(32 * 1024 + x) * 4];
        Assert.InRange(At(512), 100, 155); Assert.Equal(0, At(0)); Assert.Equal(255, At(1023));
    }
}

public class MapTimeTests
{
    [Fact]
    public void Estimates_grow_with_quality_and_length()
    {
        var f3 = Sor4.Core.Ai.ImageModelPreset.Best;
        double low = Sor4.Core.Ai.MapTime.Seconds(f3, 13032, false, false)!.Value, high = Sor4.Core.Ai.MapTime.Seconds(f3, 13032, false, true)!.Value;
        Assert.InRange(low, 300, 420);          // mesuré : environ 6 min pour 4 tronçons
        Assert.True(high >= low + 600);
        Assert.True(Sor4.Core.Ai.MapTime.Seconds(f3, 21300, false, false) > low);
        Assert.Null(Sor4.Core.Ai.MapTime.Seconds(null, 13032, false, true));
        Assert.Equal("environ 6 min", Sor4.Core.Ai.MapTime.Text(355));
        Assert.Equal("environ 1 h 05", Sor4.Core.Ai.MapTime.Text(3900));
        var widths = StoryGenerator.StoryWidths(6, 1);
        Assert.Equal(6, widths.Count); Assert.True(widths[^1] > widths[0]);
    }
}

public class SectionAlignFloorTests
{
    static RgbaImage Edge(int w, int h, int y0)
    {
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; byte v = (byte)(y < y0 ? 200 : 40); px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; }
        return new RgbaImage(w, h, px, false);
    }

    [Fact]
    public void Floor_edges_are_moved_to_the_median()
    {
        var s = new List<RgbaImage> { Edge(200, 880, 600), Edge(200, 880, 620), Edge(200, 880, 640), Edge(200, 880, 200) };
        var found = SectionMap.AlignFloor(s, 0.7);
        Assert.InRange(found[0], 598, 602); Assert.InRange(found[2], 638, 642);
        foreach (var k in new[] { 0, 1, 2 }) Assert.InRange(SectionMap.FloorEdge(s[k], 0.7, 0.12), 617, 623);
        Assert.Equal(40, s[3].Pixels[(350 * 200) * 4]);   // ligne trouvée hors zone : tronçon laissé tel quel
    }
}

public class SceneForImageTests
{
    [Theory]
    [InlineData("Une grande avenue commerçante, envahie par les enseignes lumineuses au néon et les vitrines brisées.", "Une grande avenue bordée de vitrines éclairées, envahie par les tubes lumineux colorés et les vitrines brisées")]
    [InlineData("Un club aux néons roses, couvert d'affiches déchirées et de graffitis", "Un club aux tubes lumineux roses, couvert de traces de peinture et de graffitis abstraits")]
    [InlineData("Des toits avec des panneaux publicitaires", "Des toits avec des tubes lumineux")]
    [InlineData("Un dojo en bois", "Un dojo en bois")]
    [InlineData("Un quai de station de métro souterrain carrelé de blanc, jonché de journaux et traversé par des rails électrifiés.", "Un quai de station de métro souterrain carrelé de blanc, jonché de journaux")]
    [InlineData("Des quais de chargement rouillés au bord d'un fleuve sombre, bordés de containers", "Des quais de chargement rouillés près du port, bordés de containers")]
    public void Sign_words_are_replaced(string scene, string expected) => Assert.Equal(expected, StoryGenerator.SceneForImage(scene));
}

public class ShopFrontsTests
{
    [Fact]
    public void Awnings_only_for_shop_streets()
    {
        Assert.Contains("stores en toile", StoryGenerator.ImagePrompt("Une grande avenue commerçante", 0, 1));
        Assert.Contains("stores en toile", StoryGenerator.ImagePrompt("Un centre commercial de luxe", 0, 1));
        Assert.DoesNotContain("stores en toile", StoryGenerator.ImagePrompt("La piste de danse d'une discothèque", 0, 1));
        Assert.DoesNotContain("stores en toile", StoryGenerator.ImagePrompt("Un laboratoire souterrain", 0, 1));
    }
}
