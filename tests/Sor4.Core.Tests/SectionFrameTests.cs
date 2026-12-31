using Sor4.Core.Story;
using Sor4.Core.Textures;
namespace Sor4.Core.Tests;

public class SectionFrameTests
{
    static RgbaImage Noise(int w, int h, int seed) { var r = new Random(seed); var px = new byte[w * h * 4]; r.NextBytes(px); for (int i = 3; i < px.Length; i += 4) px[i] = 255; return new RgbaImage(w, h, px, false); }

    /// <summary>Décor lisse (taches larges), comme une peinture : le bruit pur n'a pas de pente à suivre.</summary>
    static RgbaImage Scene(int w, int h) { var px = new byte[w * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; px[i] = px[i + 1] = px[i + 2] = (byte)(128 + 60 * Math.Sin(x / 23.0 + y / 71.0) + 50 * Math.Cos(y / 19.0 - x / 90.0)); px[i + 3] = 255; } return new RgbaImage(w, h, px, false); }

    [Fact]
    public void LesVehiculesSortentDuLieu()
    {
        var (s, v) = SectionFrame.SplitVehicles("rue sale au crépuscule : boutiques éclairées, graffitis, voitures garées");
        Assert.Equal("rue sale au crépuscule : boutiques éclairées, graffitis", s); Assert.Equal("voiture", v);
        Assert.Equal(("un dojo en bois", (string?)null), SectionFrame.SplitVehicles("un dojo en bois"));
    }

    [Theory]
    [InlineData("Un large boulevard commerçant de nuit", true)]
    [InlineData("Une ruelle urbaine étroite pavée de briques, encombrée de poubelles", true)]
    [InlineData("La piste de danse d'une discothèque branchée, avec un bar", false)]
    [InlineData("Un quai de station de métro souterrain", false)]
    [InlineData("Un salon, avec vue sur la rue", false)]
    public void SeulesLesRuesOntUnTrottoir(string scene, bool street)
    {
        Assert.Equal(street, SectionFrame.IsStreet(scene));
        Assert.Equal(!street, SectionFrame.DraftPrompt(scene, 0, null, 7).Contains("sans trottoir")); Assert.Equal(!street, SectionFrame.FinalPrompt(scene, null).Contains("sans trottoir"));
        // Une seule teinte sous le mur hors des rues.
        var s = SectionFrame.Sketch(0.7, 40, 100, street); Assert.Equal(!street, s.Pixels[(80 * 40 + 5) * 4] == s.Pixels[(97 * 40 + 5) * 4]);
    }

    [Theory]
    [InlineData("Les toits plats de gratte-ciels, dominant l'horizon nocturne", true)]
    [InlineData("Un vaste chantier de construction en plein air", true)]
    [InlineData("Des quais de chargement rouillés au bord d'un fleuve sombre", true)]
    [InlineData("Un quai de station de métro souterrain carrelé de blanc", false)]
    [InlineData("L'étage supérieur d'une tour ultra-moderne", false)]
    [InlineData("Une ruelle sur les toits", false)]
    public void LesLieuxACielOuvertNontNiPieceNiMeubles(string scene, bool outdoor)
    {
        Assert.Equal(outdoor, SectionFrame.IsOutdoor(scene));
        for (int part = 0; part < 6 && !SectionFrame.IsStreet(scene); part++)
        {
            string p = SectionFrame.DraftPrompt(scene, part, null, 7);
            Assert.Equal(outdoor, p.Contains("à ciel ouvert")); Assert.DoesNotContain("meubl", p); Assert.DoesNotContain("mobilier", p); Assert.DoesNotContain("étagères", p);
        }
    }

    [Fact]
    public void LesFenetresCouvrentLaCarteEtSeChevauchent()
    {
        var z = SectionFrame.Windows(18400, 1400, 1909);
        Assert.Equal(10, z.Count); Assert.Equal(0, z[0].X); Assert.Equal(18400, z[^1].X + z[^1].W);
        for (int k = 1; k < z.Count; k++) Assert.True(z[k - 1].X + z[k - 1].W - z[k].X >= 2 * SectionFrame.Overlap);
    }

    [Fact]
    public void LaCoutureRendLeMontageQuandRienNeChange()
    {
        var map = Scene(3000, 80); var z = SectionFrame.Windows(3000, 80, 1000);
        var made = SectionFrame.Sew(map, z, z.Select(x => MapRetouch.Crop(map, x)).ToList(), 1000);
        Assert.Equal(map.Pixels, made.Pixels);
    }

    [Fact]
    public void LeSolCommunEffaceLaCoupureEtGardeLesMurs()
    {
        // Trois tronçons de teinte différente : une marche à chaque raccord, plus aucune après.
        const int w = 1200, h = 300, step = 400; var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 4; c++) px[(y * w + x) * 4 + c] = (byte)(c == 3 ? 255 : 60 + 50 * (x / step));
        var map = new RgbaImage(w, h, px, false); var o = SectionFrame.CommonFloor(map, step, 150);
        for (int x = 1; x < w; x++) Assert.InRange(Math.Abs(o.Pixels[(280 * w + x) * 4] - o.Pixels[(280 * w + x - 1) * 4]), 0, 1);
        Assert.Equal(map.Pixels[(100 * w + 900) * 4], o.Pixels[(100 * w + 900) * 4]);
    }

    [Fact]
    public void LePiedDuMurEstTrouveMalgreUnRebordDeVitrine()
    {
        // Mur détaillé jusqu'à 76 %, rebord partiel à 69 %, sol calme dessous.
        const int w = 640, h = 500; var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int v = y >= 380 ? 150 : y >= 345 && x % 160 < 90 ? 95 : 60 + 25 * ((x / 6 + y / 40) % 2);
            for (int c = 0; c < 4; c++) px[(y * w + x) * 4 + c] = (byte)(c == 3 ? 255 : v);
        }
        Assert.InRange(SectionFrame.WallFoot(new RgbaImage(w, h, px, false), 0.7), 374, 386);
    }

    [Fact]
    public void LaCoutureRejointUnTrottoirPeintPlusBas()
    {
        // La seconde fenêtre a son trottoir 10 px plus bas : une marche nette sans recalage.
        const int w = 2400, h = 600, step = 1200;
        static RgbaImage Flat(int width, int edge)
        {
            var px = new byte[width * h * 4];
            for (int y = 0; y < h; y++) for (int x = 0; x < width; x++) for (int c = 0; c < 4; c++) px[(y * width + x) * 4 + c] = (byte)(c == 3 ? 255 : y < edge ? 60 : 160);
            return new RgbaImage(width, h, px, false);
        }
        var z = SectionFrame.Windows(w, h, step);
        var made = SectionFrame.Sew(Flat(w, 400), z, new[] { Flat(z[0].W, 400), Flat(z[1].W, 410) }, step);
        int Edge(int x) { for (int y = 1; y < h; y++) if (made.Pixels[(y * w + x) * 4] > 110) return y; return -1; }
        Assert.InRange(Edge(100), 399, 401); Assert.InRange(Edge(2300), 409, 411);
        for (int x = 1; x < w; x++) Assert.InRange(Math.Abs(Edge(x) - Edge(x - 1)), 0, 1);
    }

    [Fact]
    public void LePilierCouvreLaRencontreEtLeMurVoisinResteIntact()
    {
        var map = Scene(2400, 300); var g = SectionFrame.Bridge(map, 1200, 210);
        Assert.NotEqual(map.Pixels[(100 * 2400 + 1200) * 4], g.Pixels[(100 * 2400 + 1200) * 4]);
        int near = (100 * 2400 + 1200 + SectionFrame.PillarHalf + 5) * 4, far = (280 * 2400 + 1200 + SectionFrame.FloorSlide + 5) * 4;
        Assert.Equal(map.Pixels[near], g.Pixels[near]); Assert.Equal(map.Pixels[far], g.Pixels[far]);
    }

    [Fact]
    public void LaReparationSeRecaleEtNeToucheQueSaZone()
    {
        var map = Scene(3000, 700); var win = SectionFrame.RepairWindow(1500, 3000, 700); var part = MapRetouch.Crop(map, win);
        var moved = new RgbaImage(win.W, win.H, new byte[part.Pixels.Length], false);
        for (int y = 0; y < win.H; y++) for (int x = 0; x < win.W; x++)
            Buffer.BlockCopy(part.Pixels, (Math.Clamp(y - 4, 0, win.H - 1) * win.W + Math.Clamp(x - 6, 0, win.W - 1)) * 4, moved.Pixels, (y * win.W + x) * 4, 4);
        int c = 1500 - win.X;
        Assert.Equal((6, 4), SectionFrame.Offset(part, moved, c, 200));
        var made = SectionFrame.ApplyRepair(map, win, part, moved, c, 200);
        int far = (300 * 3000 + 1500 + 200 + SectionFrame.RepairFeather + 2) * 4;
        Assert.Equal(map.Pixels[far], made.Pixels[far]);
    }
}
