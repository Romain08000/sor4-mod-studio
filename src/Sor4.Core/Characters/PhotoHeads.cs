using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Ce que porte vraiment la personne : on ne cite à l'IA que ce qui existe, sinon elle l'ajoute.</summary>
public sealed record PhotoPerson(string Who, string Hair, string FacialHair, bool Glasses)
{
    /// <summary>Description complète, pour les vues où l'on voit le visage.</summary>
    public string Face => string.Join(", ", new[] { Who.Trim(), Hair.Trim(), FacialHair.Trim().Length == 0 ? "visage lisse" : FacialHair.Trim(), Glasses ? "lunettes de vue" : "" }.Where(s => s.Length > 0));
    /// <summary>Vue de dos : ni barbe ni lunettes, qui feraient dessiner un visage.</summary>
    public string Back => string.Join(", ", new[] { Who.Trim(), Hair.Trim() }.Where(s => s.Length > 0));
}

/// <summary>
/// Têtes dessinées à partir d'une photo. La vue de trois quarts vient de la photo ; les autres viennent de ce premier dessin,
/// pour garder le même visage partout.
/// </summary>
public static class PhotoHeads
{
    /// <summary>Ordre de création : la première vue sert de modèle aux suivantes.</summary>
    public static readonly IReadOnlyList<HeadView> Order = new[] { HeadView.ThreeQuarter, HeadView.Profile, HeadView.Front, HeadView.Down, HeadView.Back };
    public const int ReferenceSize = 512;

    public static string ViewName(HeadView v) => v switch
    { HeadView.ThreeQuarter => "Trois quarts", HeadView.Profile => "Profil", HeadView.Front => "Face", HeadView.Down => "Tête baissée", _ => "Dos" };

    public static string Prompt(PhotoPerson p, HeadView v)
    {
        string view = v switch
        {
            HeadView.ThreeQuarter => "vue de trois quarts, tournée vers la droite de l'image, regard droit devant",
            HeadView.Profile => "vue de profil strict",
            HeadView.Front => "vue strictement de face, regard vers le spectateur",
            HeadView.Down => "tête baissée, menton contre la poitrine, vue de trois quarts tournée vers la droite, on voit surtout le dessus du crâne, le front et les sourcils",
            _ => "vue strictement de dos, on ne voit que l'arrière du crâne, les oreilles et la nuque, aucun visage",
        };
        string turn = v == HeadView.Profile
            ? "Tourne complètement la tête de cette personne pour la montrer de côté, en profil parfait à 90 degrés, comme sur une pièce de monnaie : le nez dépasse du contour vers la droite de l'image, un seul œil et une seule oreille visibles. " : "";
        return $"{turn}Dessine la tête seule de la personne de l'image 1 : {(v == HeadView.Back ? p.Back : p.Face)}. Même visage et même coiffure. {view}. " +
               "La tête est coupée net au cou, sans épaules, sans vêtement, centrée, une seule tête. " +
               "Dessin de jeu vidéo de combat, contours noirs épais, aplats de couleur, ombres nettes, fond vert uni.";
    }

    /// <summary>
    /// Dessine une vue : <paramref name="draw"/> reçoit la consigne, l'image de référence (PNG) et la graine.
    /// Un dessin inutilisable (pas de tête seule sur fond vert) est redemandé, deux fois au plus.
    /// </summary>
    public static async Task<RgbaImage> DrawAsync(PhotoPerson p, HeadView v, RgbaImage reference, long seed, Func<string, byte[], long, Task<byte[]>> draw)
    {
        var png = TextureCodec.EncodePng(reference);
        for (int attempt = 0; ; attempt++)
        {
            var img = TextureCodec.DecodePng(await draw(Prompt(p, v), png, seed + attempt * 101));
            try { return CutOut(img); } catch (InvalidDataException) when (attempt < 2) { }
        }
    }

    /// <summary>Tête détourée remise sur fond vert, pour servir de modèle aux vues suivantes.</summary>
    public static RgbaImage AsReference(RgbaImage head)
    {
        var px = new byte[head.Pixels.Length];
        for (int o = 0; o < px.Length; o += 4)
        {
            double a = head.Pixels[o + 3] / 255.0;
            px[o] = (byte)(head.Pixels[o] * a); px[o + 1] = (byte)(head.Pixels[o + 1] * a + 177 * (1 - a)); px[o + 2] = (byte)(head.Pixels[o + 2] * a + 64 * (1 - a)); px[o + 3] = 255;
        }
        return Crop(new RgbaImage(head.Width, head.Height, px, premultiplied: false), 0, 0, head.Width);
    }

    /// <summary>Carré de la photo autour du visage, à la taille attendue par l'IA. Hors de la photo : gris neutre.</summary>
    public static RgbaImage Crop(RgbaImage photo, double x, double y, double side)
    {
        if (side < 16) throw new ArgumentException("Le cadre autour du visage est trop petit.");
        const int n = ReferenceSize; var px = new byte[n * n * 4]; double k = side / n; int s = Math.Clamp((int)Math.Ceiling(k), 1, 8);
        for (int v = 0; v < n; v++)
            for (int u = 0; u < n; u++)
            {
                double r = 0, g = 0, b = 0;
                for (int q = 0; q < s * s; q++)
                {
                    int ix = (int)Math.Floor(x + (u + (q % s + .5) / s) * k), iy = (int)Math.Floor(y + (v + (q / s + .5) / s) * k);
                    if (ix < 0 || iy < 0 || ix >= photo.Width || iy >= photo.Height) { r += 128; g += 128; b += 128; continue; }
                    int i = (iy * photo.Width + ix) * 4; r += photo.Pixels[i]; g += photo.Pixels[i + 1]; b += photo.Pixels[i + 2];
                }
                int o = (v * n + u) * 4, t = s * s;
                px[o] = (byte)(r / t); px[o + 1] = (byte)(g / t); px[o + 2] = (byte)(b / t); px[o + 3] = 255;
            }
        return new RgbaImage(n, n, px, premultiplied: false);
    }

    /// <summary>Retire le fond vert et le reflet vert des bords ; ne garde que la tête (le plus gros morceau).</summary>
    public static RgbaImage CutOut(RgbaImage drawn)
    {
        int w = drawn.Width, h = drawn.Height; var px = (byte[])drawn.Pixels.Clone();
        for (int o = 0; o < px.Length; o += 4)
        {
            int m = Math.Max(px[o], px[o + 2]); double al = Math.Clamp((70 - (px[o + 1] - m)) / 45.0, 0, 1);
            px[o + 1] = (byte)Math.Min(px[o + 1], Math.Min(255, m + 6)); px[o + 3] = (byte)(al * 255);
        }
        var mask = new PixelMask(w, h); var lb = mask.Label(mask.Where(i => px[i * 4 + 3] > 40), out var size); int main = 0;
        for (int i = 1; i < size.Length; i++) if (main == 0 || size[i] > size[main]) main = i;
        double part = main == 0 ? 0 : size[main] / (double)(w * h);
        if (part is < .08 or > .8) throw new InvalidDataException("L'IA n'a pas dessiné une tête seule sur fond vert.");
        for (int i = 0; i < lb.Length; i++) if (lb[i] != main) px[i * 4 + 3] = 0;
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    /// <summary>Repères (sommet du crâne, menton) de chaque tête, en fraction du côté.</summary>
    public static Dictionary<HeadView, (double X1, double Y1, double X2, double Y2)> FindMarks(IReadOnlyDictionary<HeadView, RgbaImage> heads)
    {
        var first = Outline(heads[HeadView.ThreeQuarter]);
        // Une tête fait à peu près 0,55 à 0,95 fois la hauteur du dessin (le reste est le cou) ; au-delà, ce sont des cheveux longs.
        double length = first.ChinY is { } c && (c - first.Top) / first.Height is > .55 and < .95 ? c - first.Top : first.Height * .78;
        var res = new Dictionary<HeadView, (double, double, double, double)>();
        foreach (var (v, img) in heads)
        {
            var o = v == HeadView.ThreeQuarter ? first : Outline(img); double x1 = o.CrownX, x2, y2;
            if (v is not (HeadView.Front or HeadView.Back) && o.ChinY is { } cy && (cy - o.Top) / length is > .75 and < 1.25) { x2 = o.ChinX; y2 = cy; }
            else
            {
                x1 = o.Middle(length * .7); x2 = x1 + (v is HeadView.Front or HeadView.Back ? 0 : length * .12);
                y2 = o.Top + length * (v == HeadView.Back ? .93 : 1);
            }
            res[v] = (x1 / img.Width, o.Top / img.Height, x2 / img.Width, Math.Min(img.Height - 1, y2) / img.Height);
        }
        return res;
    }

    /// <summary>
    /// Peau et cheveux relevés sur les têtes dessinées : sur la photo, l'ombre ou le soleil les fausse, et le corps n'aurait pas la couleur du visage.
    /// Peau : la joue, vue de trois quarts. Cheveux : le haut du crâne, vu de dos (la peau du crâne s'il est rasé).
    /// </summary>
    public static PhotoColors MatchColors(PhotoColors colors, IReadOnlyDictionary<HeadView, RgbaImage> heads)
    {
        var marks = FindMarks(heads);
        Rgb? Zone(HeadView v, double u0, double u1, double v0, double v1, double q0, double q1)
        {
            var img = heads[v]; var m = marks[v]; double top = m.Y1 * img.Height, len = m.Y2 * img.Height - top, cx = m.X1 * img.Width; var l = new List<(int V, Rgb C)>();
            for (int y = Math.Max(0, (int)(top + v0 * len)); y < Math.Min(img.Height, top + v1 * len); y++)
                for (int x = Math.Max(0, (int)(cx + u0 * len)); x < Math.Min(img.Width, cx + u1 * len); x++)
                {
                    int o = (y * img.Width + x) * 4; if (img.Pixels[o + 3] < 250) continue;
                    var c = new Rgb(img.Pixels[o], img.Pixels[o + 1], img.Pixels[o + 2]); l.Add((Math.Max(c.R, Math.Max(c.G, c.B)), c));
                }
            if (l.Count < 50) return null;
            l.Sort((a, b) => a.V.CompareTo(b.V)); var k = l.Skip((int)(l.Count * q0)).Take(Math.Max(1, (int)(l.Count * (q1 - q0)))).Select(e => e.C).ToList();
            byte Mid(Func<Rgb, byte> f) => k.Select(f).OrderBy(e => e).ElementAt(k.Count / 2);
            return new Rgb(Mid(e => e.R), Mid(e => e.G), Mid(e => e.B));
        }
        return colors with
        {
            Skin = Zone(HeadView.ThreeQuarter, .0, .28, .55, .80, .5, .9) ?? colors.Skin,
            Hair = Zone(HeadView.Back, -.25, .25, .10, .55, .4, .85) ?? colors.Hair,
        };
    }

    /// <summary>
    /// Têtes aux couleurs voulues : si la peau ou les cheveux ont été changés à la main, le visage suit le corps.
    /// Traits noirs, yeux et ombres restent ; sans changement, les têtes sont rendues telles quelles.
    /// </summary>
    public static IReadOnlyDictionary<HeadView, RgbaImage> Tint(IReadOnlyDictionary<HeadView, RgbaImage> heads, PhotoColors wanted)
    {
        var drawn = MatchColors(wanted, heads);
        if (drawn.Skin == wanted.Skin && drawn.Hair == wanted.Hair) return heads;
        static double Top(Rgb c) => Math.Max(1.0, Math.Max(c.R, Math.Max(c.G, c.B)));
        // Écart de teinte (proportions des trois couleurs) et, pour moitié, de clarté.
        static double Gap(double r, double g, double b, Rgb to)
        {
            double v = Math.Max(1, Math.Max(r, Math.Max(g, b))), t = Top(to);
            return Math.Abs(r / v - to.R / t) + Math.Abs(g / v - to.G / t) + Math.Abs(b / v - to.B / t) + .5 * Math.Abs(Math.Log(v / t));
        }
        // Crâne rasé : les « cheveux » sont de la peau, une seule couleur pour toute la tête.
        bool shaved = Gap(drawn.Hair.R, drawn.Hair.G, drawn.Hair.B, drawn.Skin) < .22;
        var marks = FindMarks(heads);
        double ink = Math.Min(45, Math.Min(Top(drawn.Skin), Top(drawn.Hair)) * .6);
        return heads.ToDictionary(kv => kv.Key, kv =>
        {
            var img = kv.Value; int w = img.Width, h = img.Height, n = w * h; var px = (byte[])img.Pixels.Clone();
            // +1 cheveux, -1 peau, 0 trait noir ou blanc de l'œil ; puis moyenne du voisinage, pour que les ombres ne changent pas de camp.
            var sum = new int[(w + 1) * (h + 1)]; const int r = 7;
            for (int y = 0; y < h; y++)
                for (int x = 0, line = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4; double a = px[o], b = px[o + 1], c = px[o + 2]; int vote = 0;
                    if (px[o + 3] > 60 && Math.Max(a, Math.Max(b, c)) > ink) vote = !shaved && Gap(a, b, c, drawn.Hair) < Gap(a, b, c, drawn.Skin) ? 1 : -1;
                    line += vote; sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + line;
                }
            var isHair = new bool[n]; var gaps = new (float Hair, float Skin)[n];
            if (!shaved) Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, o = i * 4; if (img.Pixels[o + 3] == 0) continue;
                    double a = img.Pixels[o], b = img.Pixels[o + 1], c = img.Pixels[o + 2]; if (Math.Max(a, Math.Max(b, c)) <= ink * .5) continue;
                    int x0 = Math.Max(0, x - r), x1 = Math.Min(w, x + r + 1), y0 = Math.Max(0, y - r), y1 = Math.Min(h, y + r + 1);
                    int near = sum[y1 * (w + 1) + x1] - sum[y0 * (w + 1) + x1] - sum[y1 * (w + 1) + x0] + sum[y0 * (w + 1) + x0];
                    double gh = Gap(a, b, c, drawn.Hair), gs = Gap(a, b, c, drawn.Skin); gaps[i] = ((float)gh, (float)gs);
                    isHair[i] = gh - gs < .5 * near / ((x1 - x0) * (y1 - y0));
                }
            });
            if (!shaved) KeepRealHair(isHair, gaps, w, h, marks[kv.Key]);
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4; if (px[o + 3] == 0) continue;
                    double a = img.Pixels[o], b = img.Pixels[o + 1], c = img.Pixels[o + 2], v = Math.Max(a, Math.Max(b, c)); if (v <= ink * .5) continue;
                    bool hair = isHair[y * w + x];
                    var (from, to) = hair ? (drawn.Hair, wanted.Hair) : (drawn.Skin, wanted.Skin);
                    // Blanc de l'œil et dents : clairs et sans couleur, au milieu de la peau.
                    if (!hair && v > 150 && v - Math.Min(a, Math.Min(b, c)) < 28 && Top(from) - Math.Min(from.R, Math.Min(from.G, from.B)) > 50) continue;
                    double k = Math.Min(1.3, v / Top(from));
                    px[o] = (byte)Math.Clamp(a + (to.R - from.R) * k, 0, 255); px[o + 1] = (byte)Math.Clamp(b + (to.G - from.G) * k, 0, 255); px[o + 2] = (byte)Math.Clamp(c + (to.B - from.B) * k, 0, 255);
                }
            });
            return new RgbaImage(w, h, px, premultiplied: false);
        });
    }

    /// <summary>
    /// Verres, lèvres et ombres ressemblent parfois autant aux cheveux qu'à la peau (cheveux ras, peau foncée).
    /// Une tache n'est gardée que si elle tient au haut du crâne, ou si elle a nettement la couleur des cheveux (barbe, sourcils).
    /// </summary>
    private static void KeepRealHair(bool[] hair, (float Hair, float Skin)[] gaps, int w, int h, (double X1, double Y1, double X2, double Y2) mark)
    {
        double crown = (mark.Y1 + .3 * (mark.Y2 - mark.Y1)) * h; var seen = new bool[hair.Length]; var spot = new List<int>();
        for (int s = 0; s < hair.Length; s++)
        {
            if (!hair[s] || seen[s]) continue;
            spot.Clear(); spot.Add(s); seen[s] = true; double gh = 0, gs = 0; bool top = false;
            for (int q = 0; q < spot.Count; q++)
            {
                int i = spot[q], x = i % w; gh += gaps[i].Hair; gs += gaps[i].Skin; top |= i / w < crown;
                void Add(int j) { if (hair[j] && !seen[j]) { seen[j] = true; spot.Add(j); } }
                if (x > 0) Add(i - 1); if (x + 1 < w) Add(i + 1); if (i >= w) Add(i - w); if (i + w < hair.Length) Add(i + w);
            }
            if (!top && gh > gs * .5) foreach (int i in spot) hair[i] = false;
        }
    }

    private sealed record Shape(double Top, double Height, double CrownX, double? ChinY, double ChinX, Func<double, double> Middle);

    /// <summary>Silhouette d'une tête tournée vers la droite. Menton : la ligne, sous le milieu, où le bord avant recule le plus vite.</summary>
    private static Shape Outline(RgbaImage img)
    {
        int w = img.Width, h = img.Height; var left = new int[h]; var right = new int[h]; int y0 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
        {
            left[y] = right[y] = -1; int n = 0;
            for (int x = 0; x < w; x++) if (img.Pixels[(y * w + x) * 4 + 3] > 128) { if (left[y] < 0) left[y] = x; right[y] = x; n++; }
            if (n > 6) { if (y0 < 0) y0 = y; y1 = y; }
        }
        if (y0 < 0) throw new InvalidDataException("Une des têtes est vide.");
        double Middle(double depth)
        {
            int a = w, b = -1; for (int y = y0; y <= Math.Min(y1, y0 + depth); y++) if (left[y] >= 0) { a = Math.Min(a, left[y]); b = Math.Max(b, right[y]); }
            return (a + b) / 2.0;
        }
        double height = y1 - y0; int step = Math.Max(4, h * 14 / 768), best = -1, back = 0;
        for (int y = y0 + (int)(height * .55); y < y1 - step; y++) if (right[y + step] >= 0 && right[y] - right[y + step] > back) { back = right[y] - right[y + step]; best = y; }
        return new Shape(y0, height, Middle(h * 12 / 768.0), best < 0 ? null : best + 4, best < 0 ? 0 : right[best] - .13 * height, Middle);
    }
}
