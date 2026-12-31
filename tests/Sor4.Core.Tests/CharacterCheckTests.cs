using Sor4.Core.Characters;
using Sor4.Core.Textures;
using Xunit;

namespace Sor4.Core.Tests;

/// <summary>Contrôle des images d'un personnage avant son enregistrement.</summary>
public class CharacterCheckTests
{
    private static readonly PhotoColors Colors = PhotoColors.Default with { Skin = new(249, 189, 131), Shirt = new(196, 44, 44), Jacket = new(196, 44, 44), Trousers = new(40, 80, 140) };

    private static byte[] Canvas() => new byte[200 * 200 * 4];
    private static void Fill(byte[] px, int x0, int y0, int x1, int y1, int r, int g, int b, int a = 255)
    {
        for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int o = (y * 200 + x) * 4; (px[o], px[o + 1], px[o + 2], px[o + 3]) = ((byte)r, (byte)g, (byte)b, (byte)a); }
    }
    private static IReadOnlyList<Flaw> Check(byte[] game, byte[] painted, bool stains = true, (double, double)? chin = null) =>
        CharacterCheck.Check(new RgbaImage(200, 200, game, premultiplied: false), new RgbaImage(200, 200, painted, premultiplied: false), Colors, stains, chin);

    /// <summary>Tête (peau) posée sur un corps habillé.</summary>
    private static (byte[] Game, byte[] Painted) Body()
    {
        var g = Canvas(); Fill(g, 80, 20, 120, 60, 230, 130, 20); Fill(g, 50, 60, 150, 180, 200, 190, 160);
        var p = Canvas(); Fill(p, 80, 20, 120, 60, 249, 189, 131); Fill(p, 50, 60, 150, 180, 196, 44, 44);
        return (g, p);
    }

    [Fact]
    public void Un_dessin_sain_ne_donne_aucune_alerte() { var (g, p) = Body(); Assert.Empty(Check(g, p)); }

    [Fact]
    public void Un_trou_dans_un_vetement_est_trouve_au_bon_endroit()
    {
        var (g, p) = Body(); Fill(p, 90, 100, 110, 120, 0, 0, 0, 0);
        var f = Assert.Single(Check(g, p)); Assert.Equal(FlawKind.Hole, f.Kind);
        Assert.Equal((90, 100, 110, 120), (f.Left, f.Top, f.Right, f.Bottom));
    }

    [Fact]
    public void Une_tete_detachee_est_trouvee_mais_pas_si_le_jeu_la_dessine_ainsi()
    {
        var (g, p) = Body(); Fill(p, 0, 50, 200, 75, 0, 0, 0, 0);
        Assert.Equal(FlawKind.Detached, Assert.Single(Check(g, p)).Kind);
        Fill(g, 0, 50, 200, 75, 0, 0, 0, 0); Assert.Empty(Check(g, p));
    }

    [Fact]
    public void Une_tache_est_un_tissu_du_jeu_peint_en_peau_pas_une_vraie_main()
    {
        var (g, p) = Body(); Fill(g, 90, 100, 105, 115, 150, 110, 70); Fill(p, 90, 100, 105, 115, 249, 189, 131);
        Assert.Equal(FlawKind.Stain, Assert.Single(Check(g, p)).Kind);
        Assert.Empty(Check(g, p, stains: false));
        Assert.Empty(Check(g, p, chin: (100, 60)));   // cou dessiné sous le menton
        Fill(g, 90, 100, 105, 115, 230, 130, 20);   // vraie main devant le tissu
        Assert.Empty(Check(g, p));
    }
}
