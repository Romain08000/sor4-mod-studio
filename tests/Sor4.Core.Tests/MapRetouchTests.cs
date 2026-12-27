using Sor4.Core.Story;
using Sor4.Core.Textures;
using Xunit;

namespace Sor4.Core.Tests;

public class MapRetouchTests
{
    static RgbaImage Flat(int w, int h, byte v)
    {
        var px = new byte[w * h * 4];
        for (int i = 0; i < px.Length; i += 4) { px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; }
        return new RgbaImage(w, h, px, false);
    }

    [Theory]
    [InlineData("le raccordement entre l'image 2 et l'image 3 est trop voyant", RetouchKind.Seam)]
    [InlineData("un personnage est présent", RetouchKind.Remove)]
    [InlineData("Ajoute un distributeur contre le mur", RetouchKind.Add)]
    [InlineData("remplace la porte par une fenêtre", RetouchKind.Change)]
    public void DevineLeType(string s, RetouchKind k) => Assert.Equal(k, MapRetouch.Guess(s));

    [Fact]
    public void NumeroEtPlaceDesRaccords()
    {
        Assert.Equal(3, MapRetouch.SeamNumber("Raccord 3 trop visible"));
        Assert.Null(MapRetouch.SeamNumber("un personnage"));
        Assert.Equal(2, MapRetouch.SeamNumber("le raccordement entre l'image 2 et l'image 3 est trop voyant"));
        Assert.Empty(MapRetouch.Joins(9000, -1));
        Assert.Equal(new[] { 3258, 6516 }, MapRetouch.Joins(9000, 0));
    }

    [Fact]
    public void LeDefautAEffacerNestPasNomme()
    {
        Assert.DoesNotContain("clown", MapRetouch.Prompt(RetouchKind.Remove, "un clown est présent", false));
        Assert.Contains("distributeur", MapRetouch.Prompt(RetouchKind.Add, "un distributeur", false));
    }

    [Theory]
    [InlineData(1500, 500, 300, 400)]
    [InlineData(0, 0, 200, 1400)]
    [InlineData(2900, 1300, 400, 400)]
    public void SeuleLaZoneChange(int x, int y, int w, int h)
    {
        var map = Flat(3000, 1400, 100);
        var zone = MapRetouch.Clamp(new PxZone(x, y, w, h), 3000, 1400);
        var win = MapRetouch.Window(zone, 3000, 1400);
        Assert.True(win.X >= 0 && win.Y >= 0 && win.Right <= 3000 && win.Bottom <= 1400);
        var (aw, ah) = MapRetouch.AiSize(win);
        Assert.True(aw % 16 == 0 && ah % 16 == 0 && Math.Max(aw, ah) <= MapRetouch.MaxSide);
        // Réponse : même décor autour, zone plus claire.
        var ans = Flat(win.W, win.H, 100);
        for (int yy = 0; yy < win.H; yy++) for (int xx = 0; xx < win.W; xx++)
            if (MapRetouch.Alpha(zone, win.X + xx, win.Y + yy) > 0) { int i = (yy * win.W + xx) * 4; ans.Pixels[i] = ans.Pixels[i + 1] = ans.Pixels[i + 2] = 200; }
        var made = MapRetouch.Apply(map, win, zone, ans);
        Assert.All(map.Pixels.Where((_, i) => i % 4 != 3), v => Assert.Equal(100, v));   // l'original reste intact
        for (int yy = 0; yy < 1400; yy += 7) for (int xx = 0; xx < 3000; xx += 7)
        {
            byte v = made.Pixels[(yy * 3000 + xx) * 4]; double a = MapRetouch.Alpha(zone, xx, yy);
            if (a <= 0) Assert.Equal(100, v); else if (a >= 1) Assert.Equal(200, v);
        }
    }

    [Fact]
    public void LEsquisseNeMontrePlusLeDefaut()
    {
        var map = Flat(2000, 1400, 100); var zone = new PxZone(900, 500, 200, 400);
        for (int y = zone.Y; y < zone.Bottom; y++) for (int x = zone.X; x < zone.Right; x++) map.Pixels[(y * 2000 + x) * 4] = 250;
        var win = MapRetouch.Window(zone, 2000, 1400);
        var part = MapRetouch.Crop(map, win);
        Assert.DoesNotContain((byte)250, MapRetouch.Sketch(part, win, zone, RetouchKind.Remove).Pixels);
        Assert.Contains((byte)250, MapRetouch.Sketch(part, win, zone, RetouchKind.Add).Pixels);
    }

    [Theory]
    [InlineData(3258)]
    [InlineData(100)]
    public void RaccordRecolleSeulementLaBande(int join)
    {
        var map = Flat(6000, 1400, 100); var win = MapRetouch.SeamWindow(join, 6000, 1400);
        var made = MapRetouch.ApplySeam(map, win, Flat(1024, 880, 200), (int)Math.Round((join - win.X) * 1024.0 / win.W), 176);
        Assert.Equal(200, made.Pixels[(700 * 6000 + join) * 4]);
        Assert.Equal(100, made.Pixels[(700 * 6000 + join + 600) * 4]);
        MapRetouch.Restore(made, win, MapRetouch.Crop(map, win));
        Assert.Equal(map.Pixels, made.Pixels);   // annulation : identique au pixel près
    }

    [Fact]
    public void RelancerChangeLaFenetreSansPerdreLaZone()
    {
        var z = new PxZone(3000, 400, 1400, 500);
        var all = Enumerable.Range(0, 5).Select(k => MapRetouch.Window(z, 9000, 1400, k)).ToList();
        Assert.Equal(5, all.Distinct().Count());
        Assert.All(all, w => Assert.True(w.X <= z.X - MapRetouch.Feather && w.Right >= z.Right + MapRetouch.Feather));
    }

    [Fact]
    public void RaccordNeRepeintQueLeMur()
    {
        var mask = MapRetouch.WallMask(Flat(64, 880, 255), 600);
        Assert.Equal(255, mask.Pixels[(500 * 64 + 5) * 4]); Assert.Equal(0, mask.Pixels[(700 * 64 + 5) * 4]);
        var both = MapRetouch.WallOver(Flat(64, 880, 200), Flat(64, 880, 50), 600);
        Assert.Equal(200, both.Pixels[(500 * 64 + 5) * 4]); Assert.Equal(50, both.Pixels[(700 * 64 + 5) * 4]);
    }

    /// <summary>Un rail à 600 px à gauche et 640 px à droite : la bande le fait glisser, sans rupture aux bords ni interruption.</summary>
    [Fact]
    public void LesLignesDuSolSeRejoignent()
    {
        var img = Flat(1024, 880, 100);
        for (int x = 0; x < 1024; x++) for (int y = 0; y < 12; y++) { int i = (((x < 512 ? 600 : 640) + y) * 1024 + x) * 4; img.Pixels[i] = img.Pixels[i + 1] = img.Pixels[i + 2] = 230; }
        var s = MapRetouch.SeamSketch(img, 512, 200);
        int prev = 600;
        for (int x = 300; x < 730; x++)
        {
            int top = Enumerable.Range(560, 120).FirstOrDefault(y => s.Pixels[(y * 1024 + x) * 4] > 165);
            Assert.InRange(top, prev - 2, prev + 3); prev = top;
        }
        Assert.InRange(prev, 639, 641);
    }
}
