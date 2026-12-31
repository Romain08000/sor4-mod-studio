using Sor4.Core.Characters;
using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Textures;
using Xunit;

namespace Sor4.Core.Tests;

/// <summary>Taille réelle des éléments, aperçu animé et mise à jour des personnages.</summary>
public class RealSizeTests
{
    private static RgbaImage Block(int w, int h, int x0, int y0, int x1, int y1)
    {
        var px = new byte[w * h * 4];
        for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int o = (y * w + x) * 4; px[o] = 200; px[o + 3] = 255; }
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    [Fact]
    public void Un_dessin_garde_sa_taille_et_son_point_d_appui()
    {
        // Cadre de 100 × 100, dessin de 40 × 60 posé en bas ; centre du cadre à 0,5 unité (50 pixels) au-dessus des pieds.
        var img = Block(100, 100, 30, 40, 70, 100);
        var part = new SpritePart("a", 0, 0.5, 0, 1, 1, 1);
        var b = AnimatedSprites.Bounds(new[] { part }, _ => img);
        Assert.Equal(new SpriteBounds(-20, -60, 20, 0), b);
        var full = AnimatedSprites.Render(new[] { part }, _ => img, b, 1);
        Assert.Equal((40, 60), (full.Width, full.Height));
        Assert.All(Enumerable.Range(0, 40 * 60), i => Assert.Equal(255, full.Pixels[i * 4 + 3]));
        var half = AnimatedSprites.Render(new[] { part }, _ => img, b, 0.5);
        Assert.Equal((20, 30), (half.Width, half.Height));
        // Agrandi deux fois autour de son centre.
        var big = AnimatedSprites.Bounds(new[] { part with { ScaleX = 2, ScaleY = 2 } }, _ => img);
        Assert.Equal((80, 120), (big.Width, big.Height));
    }

    [SampleFact]
    public void Chaque_element_a_poser_a_un_dessin_dans_le_jeu()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        var looks = new ObjectLooks(bf, _ => Block(100, 100, 0, 0, 100, 100));
        foreach (var k in MapProps.All) Assert.True(looks.Object(k.Key == "rocher" ? MapProps.Liana : k.Object) != null, k.Key);
        foreach (var k in MapEffects.LightKinds)
        {
            Assert.True(looks.Flame(k.Key) != null, k.Key);
            var (x, y) = MapEffects.FlameScale(bf, k);
            Assert.True(x != 0 && y != 0, k.Key);
        }
        Assert.Null(looks.Object("objects/inconnu"));
        // Une boule pend à sa chaîne : son dessin est tout entier au-dessus de son point au sol.
        foreach (var k in MapProps.All.Where(k => k.Type == "BallData")) { var l = looks.Object(k.Object)!; Assert.True(l.AnchorY > l.Image.Height, k.Key); }
    }

    [SampleFact]
    public void Les_corps_des_personnages_photo_ont_tous_leurs_mouvements()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw()); var sources = NewCharacterBuilder.Sources(bf);
        foreach (var body in PhotoBody.All)
            Assert.Equal(11, new CharacterPreview(bf, sources[body.Outfit].Character, body.Outfit, _ => null).Moves.Count);
        var p = new CharacterPreview(bf, sources[PhotoCharacter.BodyOutfit].Character, PhotoCharacter.BodyOutfit, _ => Block(300, 300, 100, 50, 200, 300));
        var clip = p.Draw(p.Moves.First(m => m.Animations[0] == "Walk"), 0.5);
        Assert.True(clip.Order.Count > clip.Images.Count && clip.Images.Count > 1);
        Assert.All(clip.Images, i => Assert.Equal((clip.Images[0].Width, clip.Images[0].Height), (i.Width, i.Height)));
        Assert.All(clip.Order, i => Assert.InRange(i, 0, clip.Images.Count - 1));
    }

    [Fact]
    public void Un_ancien_dessin_est_signale_puis_ne_l_est_plus()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sor4-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(PhotoSave.Outdated(dir));   // pas un personnage d'après photo
            new PhotoSave(PhotoColors.Default, PhotoHeads.Order.ToDictionary(v => v, _ => Block(64, 64, 10, 10, 50, 50))).Write(dir);
            Assert.False(PhotoSave.Outdated(dir));
            string file = Directory.EnumerateFiles(dir, "dessin.txt", SearchOption.AllDirectories).Single();
            File.WriteAllText(file, (PhotoCharacter.DrawingRevision - 1).ToString()); Assert.True(PhotoSave.Outdated(dir));
            File.Delete(file); Assert.True(PhotoSave.Outdated(dir));   // créé avant la 1.1.0
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Un_personnage_refait_garde_sa_place_et_ses_reglages()
    {
        var list = new List<NewCharacter> { new() { Id = "a", Name = "A" }, new() { Id = "b", Name = "B", Health = 160 }, new() { Id = "c", Name = "C" } };
        var made = list[1].Clone(); made.Id = "b2";
        var renewed = new Dictionary<string, NewCharacter> { ["b"] = made, ["absent"] = new() { Id = "x", Name = "X" } };
        Assert.Equal(1, ModStudio.SwapCharacters(list, renewed));
        Assert.Equal(new[] { "a", "b2", "c" }, list.Select(c => c.Id));
        Assert.Equal(("B", 160), (list[1].Name, (int)list[1].Health));
        Assert.NotSame(made, list[1]);
    }

    [Fact]
    public void Images_du_jeu_occupees_rien_n_est_ecrit()
    {
        string dir = Directory.CreateTempSubdirectory("sor4-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "textures"), "x"); File.WriteAllText(Path.Combine(dir, "textures02"), "y");
            ModStudio.EnsureTexturesFree(dir);
            using (new FileStream(Path.Combine(dir, "textures02"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.Contains("textures02", Assert.Throws<IOException>(() => ModStudio.EnsureTexturesFree(dir)).Message);
            ModStudio.EnsureTexturesFree(dir);
            Assert.Equal("y", File.ReadAllText(Path.Combine(dir, "textures02")));
        }
        finally { Directory.Delete(dir, true); }
    }
}
