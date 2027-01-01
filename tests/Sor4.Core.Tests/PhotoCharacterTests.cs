using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Sor4.Core.Ai;
using Sor4.Core.Characters;
using Sor4.Core.Formats;
using Sor4.Core.Textures;
using Xunit;

namespace Sor4.Core.Tests;

public class PhotoCharacterTests
{
    /// <summary>Tête simplifiée tournée vers la droite, sur fond vert : crâne rond, menton en avant, cou étroit.</summary>
    private static RgbaImage Head(int n = 256)
    {
        var px = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double dx = (x - n * .5) / (n * .25), dy = (y - n * .4) / (n * .3); int o = (y * n + x) * 4;
                bool on = dx * dx + dy * dy <= 1 || (x > n * .4 && x < n * .55 && y > n * .5 && y < n * .9);
                (px[o], px[o + 1], px[o + 2]) = on ? ((byte)230, (byte)170, (byte)130) : ((byte)0, (byte)177, (byte)64); px[o + 3] = 255;
            }
        return new RgbaImage(n, n, px, premultiplied: false);
    }
    private static Dictionary<HeadView, RgbaImage> Heads() => PhotoHeads.Order.ToDictionary(v => v, _ => PhotoHeads.CutOut(Head()));

    [Fact]
    public void Fond_vert_retire_et_tete_gardee()
    {
        var h = PhotoHeads.CutOut(Head());
        Assert.Equal(0, h.Pixels[3]);
        Assert.Equal(255, h.Pixels[(100 * 256 + 128) * 4 + 3]);
        Assert.Throws<InvalidDataException>(() => PhotoHeads.CutOut(new RgbaImage(64, 64, Enumerable.Repeat((byte)200, 64 * 64 * 4).ToArray(), premultiplied: false)));
    }

    [Fact]
    public void Cheveux_ras_recolores_sans_teinter_les_verres()
    {
        // Crâne à peine plus gris que la peau, et un « verre » de la même couleur que lui au milieu du visage.
        const int n = 256; var px = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double dx = (x - n * .5) / (n * .25), dy = (y - n * .4) / (n * .3); int o = (y * n + x) * 4;
                if (dx * dx + dy * dy > 1 && !(x > n * .4 && x < n * .55 && y > n * .5 && y < n * .9)) continue;
                bool grey = y < n * .25 || (x > 150 && x < 175 && y > 95 && y < 115);
                (px[o], px[o + 1], px[o + 2], px[o + 3]) = grey ? ((byte)92, (byte)70, (byte)52, (byte)255) : ((byte)110, (byte)67, (byte)41, (byte)255);
            }
        var heads = PhotoHeads.Order.ToDictionary(v => v, _ => new RgbaImage(n, n, px, premultiplied: false));
        var drawn = PhotoHeads.MatchColors(PhotoColors.Default, heads) with { Hair = new(92, 70, 52) };
        var t = PhotoHeads.Tint(heads, drawn with { Hair = new(60, 90, 220) })[HeadView.ThreeQuarter];
        int lens = (105 * n + 162) * 4;
        Assert.True(t.Pixels[lens + 2] < 100, "le verre ne doit pas devenir bleu");
    }

    [Fact]
    public void Tete_baissee_garde_son_contour()
    {
        var h = PhotoHeads.CutOut(Head()); var m = PhotoHeads.FindMarks(Heads())[HeadView.Down]; var low = HeadBow.Lower(h, m);
        for (int i = 3; i < h.Pixels.Length; i += 4) Assert.Equal(h.Pixels[i], low.Pixels[i]);
    }

    [Fact]
    public void Crane_en_haut_et_menton_au_dessus_du_cou()
    {
        var m = PhotoHeads.FindMarks(Heads());
        Assert.Equal(5, m.Count);
        foreach (var (_, k) in m) { Assert.InRange(k.Y1, .08, .13); Assert.InRange(k.Y2, .55, .8); }
    }

    [Fact]
    public void Consigne_sans_ce_que_la_personne_ne_porte_pas()
    {
        var p = new PhotoPerson("un homme de 30 ans", "crâne rasé", "", false);
        foreach (var v in PhotoHeads.Order) { Assert.DoesNotContain("lunettes", PhotoHeads.Prompt(p, v)); Assert.DoesNotContain("barbe", PhotoHeads.Prompt(p, v)); }
        Assert.DoesNotContain("moustache", PhotoHeads.Prompt(p with { FacialHair = "moustache", Glasses = true }, HeadView.Back));
    }

    [Fact]
    public void Couleurs_prises_sur_la_photo_et_defaut_en_dehors()
    {
        var px = new byte[100 * 100 * 4];
        for (int i = 0; i < 100 * 100; i++) { px[i * 4] = (byte)(i / 100 < 50 ? 200 : 20); px[i * 4 + 3] = 255; }
        var c = PhotoColors.Guess(new RgbaImage(100, 100, px, premultiplied: false), 30, 5, 40);
        Assert.Equal(new Rgb(200, 0, 0), c.Skin); Assert.Equal(new Rgb(20, 0, 0), c.Jacket); Assert.Equal(PhotoColors.Default.Trousers, c.Trousers);
        var w = PhotoColors.Guess(new RgbaImage(100, 100, px, premultiplied: false), 30, 5, 40, PhotoBody.ByOutfit(PhotoCharacter.BlazeOutfit)); Assert.Equal(w.Shirt, w.Trousers);
    }

    [Fact]
    public void Peau_et_cheveux_suivent_les_tetes_dessinees_et_pas_la_photo()
    {
        static RgbaImage Plain(byte r, byte g, byte b)
        {
            var px = new byte[200 * 200 * 4];
            for (int y = 20; y < 180; y++) for (int x = 50; x < 150; x++) { int o = (y * 200 + x) * 4; px[o] = r; px[o + 1] = g; px[o + 2] = b; px[o + 3] = 255; }
            return new RgbaImage(200, 200, px, premultiplied: false);
        }
        var heads = PhotoHeads.Order.ToDictionary(v => v, v => v == HeadView.Back ? Plain(170, 78, 34) : Plain(249, 205, 159));
        var before = PhotoColors.Default with { Skin = new(150, 110, 70) }; var c = PhotoHeads.MatchColors(before, heads);
        Assert.Equal(new Rgb(249, 205, 159), c.Skin); Assert.Equal(new Rgb(170, 78, 34), c.Hair);
        Assert.Equal((before.Jacket, before.Shirt, before.Trousers), (c.Jacket, c.Shirt, c.Trousers));
    }

    [Fact]
    public void Couleurs_modifiables_apres_la_creation_et_le_visage_suit()
    {
        static RgbaImage Plain(byte r, byte g, byte b)
        {
            var px = new byte[200 * 200 * 4];
            for (int y = 20; y < 180; y++) for (int x = 50; x < 150; x++) { int o = (y * 200 + x) * 4; px[o] = r; px[o + 1] = g; px[o + 2] = b; px[o + 3] = 255; }
            return new RgbaImage(200, 200, px, premultiplied: false);
        }
        var heads = PhotoHeads.Order.ToDictionary(v => v, v => v == HeadView.Back ? Plain(170, 78, 34) : Plain(249, 205, 159));
        var colors = PhotoHeads.MatchColors(PhotoColors.Default, heads);
        string dir = Path.Combine(Path.GetTempPath(), "sor4-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(PhotoSave.Exists(dir)); new PhotoSave(colors, heads).Write(dir); Assert.True(PhotoSave.Exists(dir));
            var back = PhotoSave.Read(dir); Assert.Equal(colors, back.Colors);
            Assert.Equal(heads[HeadView.Front].Pixels, back.Heads[HeadView.Front].Pixels);
            Assert.Same(back.Heads, PhotoHeads.Tint(back.Heads, back.Colors));
            var tinted = PhotoHeads.Tint(back.Heads, back.Colors with { Skin = new(120, 78, 52), Hair = new(40, 60, 160) }); int o = (100 * 200 + 100) * 4;
            Assert.Equal(new byte[] { 120, 78, 52, 255 }, tinted[HeadView.Front].Pixels[o..(o + 4)]);
            Assert.Equal(new byte[] { 40, 60, 160, 255 }, tinted[HeadView.Back].Pixels[o..(o + 4)]);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Dessin_inutilisable_redemande()
    {
        int calls = 0; var bad = TextureCodec.EncodePng(new RgbaImage(64, 64, Enumerable.Repeat((byte)200, 64 * 64 * 4).ToArray(), premultiplied: false));
        var seeds = new List<long>();
        await PhotoHeads.DrawAsync(new("un homme de 30 ans", "crâne rasé", "", false), HeadView.Front, Head(), 7, (_, _, s) => { seeds.Add(s); return Task.FromResult(calls++ == 0 ? bad : TextureCodec.EncodePng(Head())); });
        Assert.Equal(2, calls); Assert.Equal(2, seeds.Distinct().Count());
    }

    private sealed class Fake(List<(string, string)> log) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            log.Add((r.Method + " " + r.RequestUri!.AbsolutePath, r.Content == null ? "" : await r.Content.ReadAsStringAsync(ct)));
            return new(HttpStatusCode.OK) { Content = r.Method == HttpMethod.Post ? new StringContent("{\"images\":[{\"id\":\"a1\"}]}", Encoding.UTF8, "application/json") : new ByteArrayContent(new byte[] { 1, 2 }) };
        }
    }

    [Fact]
    public async Task Photo_envoyee_en_reference_puis_retiree_de_la_galerie()
    {
        var log = new List<(string Call, string Body)>();
        var client = new AiClient(new HttpClient(new Fake(log)), new AiSettings { ImageProvider = AiSettings.Local, LocalUrl = "http://ordinateur:8888" }, new AiKeys(null, null, null));
        Assert.Equal(2, (await client.DrawLikeAsync("tête", new byte[] { 9 }, 7, 768)).Length);
        var body = JsonNode.Parse(log[0].Body)!;
        Assert.Equal("reference", (string?)body["workflow"]); Assert.EndsWith("CQ==", (string?)body["init_image"]);
        Assert.Contains(log, l => l.Call == "DELETE /api/inference/images/gallery/a1");
    }

    [Fact]
    public void Cou_large_sur_le_corps_d_Axel()
    {
        // Mèches blondes d'Axel autour de la nuque : une fois retirées, c'est de la peau qui doit rester, pas du vide.
        var px = new byte[300 * 300 * 4];
        for (int i = 0; i < 300 * 300; i++) { px[i * 4] = 240; px[i * 4 + 1] = 180; px[i * 4 + 2] = 20; px[i * 4 + 3] = 255; }
        var pc = new PhotoCharacter(PhotoColors.Default, Heads(), PhotoHeads.FindMarks(Heads()));
        var r = pc.Paint(PhotoCharacter.BodyOutfit + "/axel_anim0000", new RgbaImage(300, 300, px, premultiplied: false));
        int o = (160 * 300 + 130) * 4; var skin = PhotoColors.Default.Skin;
        // Peau éclairée, ou dans l'ombre de la mâchoire.
        Assert.Equal(255, r.Pixels[o + 3]); double k = r.Pixels[o] / (double)skin.R; Assert.InRange(k, .7, 1.01);
        Assert.InRange(r.Pixels[o + 1] / (double)skin.G, k - .02, k + .02); Assert.InRange(r.Pixels[o + 2] / (double)skin.B, k - .02, k + .02);
    }

    [Fact]
    public void Plis_du_tee_shirt_d_Axel_ni_peau_ni_gant()
    {
        // Tissu clair traversé par un pli brun terne qui touche une main : le pli suit le tee-shirt, la main reste de la peau.
        var px = new byte[300 * 300 * 4];
        for (int i = 0; i < 300 * 300; i++)
        {
            int x = i % 300, y = i / 300;
            var c = x < 70 && y > 190 ? (224, 90, 20) : y is >= 240 and < 264 && x < 220 ? (115, 61, 23) : (235, 205, 165);
            px[i * 4] = (byte)c.Item1; px[i * 4 + 1] = (byte)c.Item2; px[i * 4 + 2] = (byte)c.Item3; px[i * 4 + 3] = 255;
        }
        var pc = new PhotoCharacter(PhotoColors.Default with { Shirt = new(20, 40, 200) }, Heads(), PhotoHeads.FindMarks(Heads()));
        var r = pc.Paint(PhotoCharacter.BodyOutfit + "/axel_anim0000", new RgbaImage(300, 300, px, premultiplied: false));
        foreach (int x in new[] { 90, 140, 200 }) { int o = (252 * 300 + x) * 4; Assert.True(r.Pixels[o + 2] > r.Pixels[o] + 20, $"pli en {x}"); }
        int hand = (252 * 300 + 30) * 4; Assert.True(r.Pixels[hand] > r.Pixels[hand + 2] + 20, "main");
    }

    [Fact]
    public void Image_sans_repere_inchangee_et_taille_gardee()
    {
        var pc = new PhotoCharacter(PhotoColors.Default, Heads(), PhotoHeads.FindMarks(Heads())); var img = Head(300);
        Assert.Same(img, pc.Paint("animatedsprites/autre", img));
        var r = pc.Paint(PhotoCharacter.BodyOutfit + "/axel_anim0000", img);
        Assert.Equal((300, 300), (r.Width, r.Height));
    }

    [Fact]
    public void Corps_de_Blaze_haut_recolore_et_taille_gardee()
    {
        var px = new byte[200 * 200 * 4]; for (int i = 0; i < 200 * 200; i++) { px[i * 4] = 224; px[i * 4 + 1] = 32; px[i * 4 + 2] = 16; px[i * 4 + 3] = 255; }
        var pc = new PhotoCharacter(PhotoColors.Default with { Shirt = new(20, 40, 200) }, Heads(), PhotoHeads.FindMarks(Heads()));
        var r = pc.Paint(PhotoCharacter.BlazeOutfit + "/blaze_0000", new RgbaImage(200, 200, px, premultiplied: false));
        Assert.Equal((200, 200), (r.Width, r.Height)); int o = (190 * 200 + 20) * 4; Assert.True(r.Pixels[o + 2] > r.Pixels[o] + 80);
        int face = (28 * 200 + 120) * 4; Assert.True(r.Pixels[face] > r.Pixels[face + 2]);
    }

    [Fact]
    public void Corps_d_Adam_chemise_recoloree_et_taille_gardee()
    {
        var px = new byte[200 * 200 * 4]; for (int i = 0; i < 200 * 200; i++) { px[i * 4] = 245; px[i * 4 + 1] = 222; px[i * 4 + 2] = 16; px[i * 4 + 3] = 255; }
        var pc = new PhotoCharacter(PhotoColors.Default with { Jacket = new(20, 40, 200) }, Heads(), PhotoHeads.FindMarks(Heads()));
        var r = pc.Paint(PhotoCharacter.AdamOutfit + "/adam_0000", new RgbaImage(200, 200, px, premultiplied: false));
        Assert.Equal((200, 200), (r.Width, r.Height)); int o = (190 * 200 + 20) * 4; Assert.True(r.Pixels[o + 2] > r.Pixels[o] + 80);
    }

    [Fact]
    public void Chaque_corps_a_ses_poses_d_apercu_reperees()
    {
        foreach (var b in PhotoBody.All)
        {
            var marks = b.Key switch { "blaze" => PhotoCharacter.BlazeMarks, "adam" => PhotoCharacter.AdamMarks, "cherry" => PhotoCharacter.CherryMarks, "floyd" => PhotoCharacter.FloydMarks, "shiva" => PhotoCharacter.ShivaMarks, _ => PhotoCharacter.Marks };
            Assert.Equal(5, b.Parts.Count); Assert.Same(b, PhotoBody.ByOutfit(b.Outfit));
            Assert.All(b.Previews, n => Assert.True(marks.ContainsKey(b.Texture(n)), b.Texture(n)));
        }
    }

    [Fact]
    public void Corps_de_Cherry_haut_recolore_guitare_et_taille_gardees()
    {
        var px = new byte[200 * 200 * 4];
        for (int i = 0; i < 200 * 200; i++) { bool g = i % 200 > 150; px[i * 4] = (byte)(g ? 220 : 255); px[i * 4 + 1] = (byte)(g ? 197 : 217); px[i * 4 + 2] = (byte)(g ? 25 : 60); px[i * 4 + 3] = 255; }
        var pc = new PhotoCharacter(PhotoColors.Default with { Jacket = new(20, 40, 200) }, Heads(), PhotoHeads.FindMarks(Heads()));
        var r = pc.Paint(PhotoCharacter.CherryOutfit + "/cherry_0000", new RgbaImage(200, 200, px, premultiplied: false));
        Assert.Equal((200, 200), (r.Width, r.Height)); int o = (190 * 200 + 20) * 4, q = (190 * 200 + 180) * 4;
        Assert.True(r.Pixels[o + 2] > r.Pixels[o] + 80); Assert.Equal((220, 197, 25), ((int)r.Pixels[q], (int)r.Pixels[q + 1], (int)r.Pixels[q + 2]));
    }

    [SampleFact]
    public void Tous_les_reperes_de_Cherry_sont_des_images_du_jeu()
    {
        var names = NewCharacterBuilder.Textures(Bigfile.ParseRaw(Samples.VanillaRaw()), "characters/sor4_playables/chrsor4cherry", PhotoCharacter.CherryOutfit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extra = PhotoCharacter.CherryMarks.Keys.Where(k => !names.Contains(k)).ToList(); Assert.True(extra.Count == 0, "inutilisées : " + string.Join(" ", extra));
        var missing = names.Where(n => !n.Contains("/fx", StringComparison.OrdinalIgnoreCase) && !n.Contains("/guitare", StringComparison.OrdinalIgnoreCase) && !PhotoCharacter.CherryMarks.ContainsKey(n)).ToList(); Assert.True(missing.Count == 0, missing.Count + " sans repère : " + string.Join(" ", missing.Take(60)));
    }

    [SampleFact]
    public void Tous_les_reperes_de_Floyd_sont_des_images_du_jeu_et_ses_bras_restent_en_metal()
    {
        var names = NewCharacterBuilder.Textures(Bigfile.ParseRaw(Samples.VanillaRaw()), "characters/sor4_playables/chrsor4floyd", PhotoCharacter.FloydOutfit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extra = PhotoCharacter.FloydMarks.Keys.Where(k => !names.Contains(k)).ToList(); Assert.True(extra.Count == 0, "inutilisées : " + string.Join(" ", extra));
        Assert.DoesNotContain(PhotoCharacter.FloydMarks.Keys, k => k.Contains("/arm", StringComparison.OrdinalIgnoreCase));
        var missing = names.Where(n => !n.Contains("/fx", StringComparison.OrdinalIgnoreCase) && !n.Contains("/arm", StringComparison.OrdinalIgnoreCase) && !PhotoCharacter.FloydMarks.ContainsKey(n)).ToList(); Assert.True(missing.Count == 0, missing.Count + " sans repère : " + string.Join(" ", missing.Take(60)));
    }

    [SampleFact]
    public void Tous_les_reperes_de_Shiva_sont_des_images_du_jeu()
    {
        var names = NewCharacterBuilder.Textures(Bigfile.ParseRaw(Samples.VanillaRaw()), "characters/sor4_playables/chrsor4shiva", PhotoCharacter.ShivaOutfit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extra = PhotoCharacter.ShivaMarks.Keys.Where(k => !names.Contains(k)).ToList(); Assert.True(extra.Count == 0, "inutilisées : " + string.Join(" ", extra));
        var missing = names.Where(n => !n.Contains("/fx", StringComparison.OrdinalIgnoreCase) && !PhotoCharacter.ShivaMarks.ContainsKey(n)).ToList(); Assert.True(missing.Count == 0, missing.Count + " sans repère : " + string.Join(" ", missing.Take(60)));
    }

    [SampleFact]
    public void Tous_les_reperes_d_Adam_sont_des_images_du_jeu()
    {
        var names = NewCharacterBuilder.Textures(Bigfile.ParseRaw(Samples.VanillaRaw()), "characters/sor4_playables/chrsor4adam", PhotoCharacter.AdamOutfit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extra = PhotoCharacter.AdamMarks.Keys.Where(k => !names.Contains(k)).ToList(); Assert.True(extra.Count == 0, "inutilisées : " + string.Join(" ", extra));
        var missing = names.Where(n => !n.Contains("/fx", StringComparison.OrdinalIgnoreCase) && !n.Contains("/sword", StringComparison.OrdinalIgnoreCase) && !PhotoCharacter.AdamMarks.ContainsKey(n)).ToList(); Assert.True(missing.Count == 0, missing.Count + " sans repère : " + string.Join(" ", missing.Take(40)));
    }

    [SampleFact]
    public void Tous_les_reperes_de_Blaze_sont_des_images_du_jeu()
    {
        var names = NewCharacterBuilder.Textures(Bigfile.ParseRaw(Samples.VanillaRaw()), "characters/sor4_playables/chrsor4blaze", PhotoCharacter.BlazeOutfit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(284, PhotoCharacter.BlazeMarks.Count); Assert.All(PhotoCharacter.BlazeMarks.Keys, k => Assert.Contains(k, names));
    }

    [SampleFact]
    public void Toutes_les_images_d_Axel_ont_un_repere()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        var names = NewCharacterBuilder.Textures(bf, "characters/sor4_playables/chrsor4axel", PhotoCharacter.BodyOutfit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(PhotoCharacter.Marks.Keys, k => Assert.Contains(k, names));
        Assert.True(names.Count - PhotoCharacter.Marks.Count < 70, $"{names.Count - PhotoCharacter.Marks.Count} images sans repère");
    }

    [Fact]
    public void Tete_cachee_le_bandeau_devient_des_cheveux_sans_laisser_de_trou()
    {
        var px = new byte[300 * 300 * 4];
        void Fill(int x0, int y0, int x1, int y1, byte r, byte g, byte b) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int o = (y * 300 + x) * 4; (px[o], px[o + 1], px[o + 2], px[o + 3]) = (r, g, b, 255); } }
        Fill(60, 60, 240, 150, 240, 180, 10);    // cheveux
        Fill(60, 100, 240, 111, 0, 50, 170);     // bandeau
        Fill(240, 100, 290, 111, 0, 50, 170);    // pan qui flotte
        Fill(60, 150, 240, 280, 110, 150, 160);  // veste
        var heads = PhotoHeads.Order.ToDictionary(v => v, _ => new RgbaImage(64, 64, new byte[64 * 64 * 4], premultiplied: false));
        var done = new PhotoCharacter(PhotoColors.Default, heads).Paint("animatedsprites/sor4/playables/sprsor4axel/axel_anim0354", new RgbaImage(300, 300, px, premultiplied: false));
        Assert.Equal(255, done.Pixels[(105 * 300 + 150) * 4 + 3]);
        Assert.True(done.Pixels[(105 * 300 + 150) * 4] >= done.Pixels[(105 * 300 + 150) * 4 + 2], "encore bleu");
        Assert.Equal(0, done.Pixels[(105 * 300 + 275) * 4 + 3]);
    }
}
