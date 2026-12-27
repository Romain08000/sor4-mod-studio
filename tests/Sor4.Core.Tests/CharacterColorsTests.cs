using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

/// <summary>Aucune partie ne doit rester impossible à recolorer : vêtements noirs, ombres des dessins rétro, tenues à palette.</summary>
public class CharacterColorsTests
{
    private const int W = 24, H = 100;
    private static int Part(PartModel m, string key) => m.Parts.Select((p, i) => (p, i)).First(x => x.p.Key == key).i;

    private static RgbaImage Draw(Func<int, int, (int R, int G, int B)?> color)
    {
        var px = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (color(x, y) is { } c) { int i = (y * W + x) * 4; px[i] = (byte)c.R; px[i + 1] = (byte)c.G; px[i + 2] = (byte)c.B; px[i + 3] = 255; }
        return new RgbaImage(W, H, px, premultiplied: false);
    }

    private static (int R, int G, int B) At(RgbaImage im, int x, int y) { int i = (y * W + x) * 4; return (im.Pixels[i], im.Pixels[i + 1], im.Pixels[i + 2]); }

    /// <summary>Max SOR2 simplifié : peau, pantalon bleu, bottes, et la même ombre foncée partout.</summary>
    private static RgbaImage RetroMax() => Draw((x, y) =>
        x < 4 || x >= 20 || y < 2 || y >= 98 ? null
        : x >= 16 ? (0x20, 0x20, 0x20)
        : y < 45 ? (0xA0, 0x60, 0x20) : y < 85 ? (0x60, 0x60, 0xC0) : (0xE0, 0x20, 0x00));

    [Fact]
    public void L_ombre_d_un_dessin_retro_suit_le_vetement_voisin()
    {
        var max = PartModel.Catalog["sprsor2max"]; var owner = max.Classify(RetroMax());
        Assert.Equal(Part(max, "bas"), owner[65 * W + 17]);
        Assert.Equal(Part(max, "peau"), owner[25 * W + 17]);
    }

    [Fact]
    public void Un_pantalon_noir_se_recolore()
    {
        var max = PartModel.Catalog["sprsor2max"]; var origin = RetroMax();
        // Autre tenue : même dessin, pantalon devenu presque noir.
        var black = Draw((x, y) => origin.Pixels[(y * W + x) * 4 + 3] == 0 ? null : At(origin, x, y) == (0x60, 0x60, 0xC0) ? (9, 8, 10) : At(origin, x, y));
        var model = max.Derive(origin, black); int pants = Part(model, "bas");
        var rule = CharacterLook.ModelParts(model, black).First(z => z.Rule.Part == pants).Rule;
        var after = CharacterLook.Recolor(black, new[] { CharacterLook.WithColor(rule, new Hsv(120, 0.8, 0.7)) });
        var c = At(after, 10, 65);
        Assert.True(c.G > 100 && c.G > c.R + 40 && c.G > c.B + 40, $"pantalon resté sombre : {c}");
        Assert.Equal(At(black, 10, 25), At(after, 10, 25));                         // peau intacte
    }

    private static RgbaImage NeutralPalette()
    {
        var px = new byte[512 * 512 * 4];
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
            { int i = (y * 512 + x) * 4; px[i] = (byte)(x % 64 * 4); px[i + 1] = (byte)(y % 64 * 4); px[i + 2] = (byte)((y / 64 * 8 + x / 64) * 4); px[i + 3] = 255; }
        return new RgbaImage(512, 512, px, premultiplied: false);
    }

    [Fact]
    public void Une_tenue_a_palette_se_recolore_par_parties()
    {
        var max = PartModel.Catalog["sprsor2max"]; var pose = RetroMax(); int pants = Part(max, "bas");
        var palette = new CharacterPalette(max, NeutralPalette(), new[] { pose });
        var shown = palette.Show(pose);
        var rule = CharacterLook.ModelParts(max, shown, max.Classify(pose), pose).First(z => z.Rule.Part == pants).Rule;
        var after = CharacterPalette.Apply(pose, palette.Recolor(new[] { CharacterLook.WithColor(rule, new Hsv(120, 0.8, 0.8)) }));
        var c = At(after, 10, 65);
        Assert.True(c.G > c.R + 40 && c.G > c.B + 40, $"pantalon : {c}");
        Assert.Equal(At(shown, 10, 25), At(after, 10, 25));                         // peau
        Assert.Equal(At(shown, 10, 92), At(after, 10, 92));                         // bottes
    }

    [Fact]
    public void Les_couleurs_proposees_pour_du_noir_ou_du_blanc_se_voient()
    {
        Assert.All(new[] { new Hsv(0, 0, 0.05), new Hsv(0, 0, 1) }, start =>
        { var v = ColorMath.Vivid(start with { H = 200 }); Assert.True(v.S >= 0.35 && v.V >= 0.45); });
        Assert.Equal(new Hsv(30, 0.8, 0.7), ColorMath.Vivid(new Hsv(30, 0.8, 0.7)));
    }
}
