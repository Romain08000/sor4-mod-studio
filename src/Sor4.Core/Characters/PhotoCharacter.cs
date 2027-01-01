using System.Text.Json;
using System.Text.Json.Serialization;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Couleur RVB d'une partie du personnage.</summary>
public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>Couleurs relevées sur la photo : peau, cheveux et vêtements.</summary>
public sealed record PhotoColors(Rgb Skin, Rgb Hair, Rgb Jacket, Rgb Shirt, Rgb Trousers)
{
    public static readonly PhotoColors Default = new(new(236, 176, 136), new(125, 78, 46), new(196, 44, 44), new(246, 246, 249), new(66, 122, 190));

    /// <summary>
    /// Première estimation, à corriger à la pipette : la peau au milieu du cadre du visage, les cheveux en haut, les vêtements en dessous.
    /// Ce que la photo ne montre pas garde sa couleur par défaut.
    /// </summary>
    public static PhotoColors Guess(RgbaImage photo, double x, double y, double side, PhotoBody? body = null)
    {
        Rgb At(double u, double v, Rgb otherwise) => Pick(photo, x + u * side, y + v * side, side * .05) ?? otherwise;
        var jacket = At(.12, 1.5, Default.Jacket);
        var shirt = At(.5, 1.5, jacket);
        var c = new PhotoColors(At(.5, .58, Default.Skin), At(.5, .1, Default.Hair), jacket, shirt, At(.4, 3.6, Default.Trousers));
        return body?.Adapt(c) ?? c;
    }

    /// <summary>Couleur médiane d'un petit carré de la photo ; null hors de l'image.</summary>
    public static Rgb? Pick(RgbaImage photo, double cx, double cy, double radius)
    {
        if (cx < 0 || cy < 0 || cx >= photo.Width || cy >= photo.Height) return null;
        int r = Math.Clamp((int)radius, 1, 12); var c = new List<byte>[] { new(), new(), new() };
        for (int v = Math.Max(0, (int)cy - r); v <= Math.Min(photo.Height - 1, (int)cy + r); v++)
            for (int u = Math.Max(0, (int)cx - r); u <= Math.Min(photo.Width - 1, (int)cx + r); u++)
                for (int k = 0; k < 3; k++) c[k].Add(photo.Pixels[(v * photo.Width + u) * 4 + k]);
        foreach (var l in c) l.Sort();
        return new Rgb(c[0][c[0].Count / 2], c[1][c[1].Count / 2], c[2][c[2].Count / 2]);
    }
}

/// <summary>Vues de la tête à dessiner : une seule série, réutilisée sur toutes les images.</summary>
public enum HeadView { ThreeQuarter, Profile, Front, Down, Back }

/// <summary>
/// Personnage créé à partir d'une photo. Le corps, les coups et les animations restent ceux du personnage de départ ;
/// ses vêtements et sa peau prennent les couleurs de la photo, et sa tête est remplacée par celle de la personne,
/// posée sur les repères (sommet du crâne, menton) relevés une fois pour toutes sur chaque image du jeu.
/// </summary>
public sealed partial class PhotoCharacter
{
    /// <summary>Tenues dont les repères sont connus : Axel, Blaze, Adam, Cherry, Floyd et Shiva (SOR4).</summary>
    public const string BodyOutfit = "animatedsprites/sor4/playables/sprsor4axel", BlazeOutfit = "animatedsprites/sor4/playables/sprsor4blaze", AdamOutfit = "animatedsprites/sor4/playables/sprsor4adam", CherryOutfit = "animatedsprites/sor4/playables/sprsor4cherry", FloydOutfit = "animatedsprites/sor4/playables/sprsor4floyd", ShivaOutfit = "animatedsprites/sor4/playables/sprsor4shiva_playable";
    public const int HeadSize = 768;
    /// <summary>À augmenter quand le dessin des personnages change : le logiciel propose alors de refaire ceux déjà créés.</summary>
    public const int DrawingRevision = 3;
    private const int Margin = 80;

    internal sealed class Mark
    {
        [JsonPropertyName("vue")] public string View { get; set; } = "";
        [JsonPropertyName("gauche")] public bool Left { get; set; }
        [JsonPropertyName("crane")] public double[]? Crown { get; set; }
        [JsonPropertyName("menton")] public double[]? Chin { get; set; }
        /// <summary>Tête pendante : pas de cou visible.</summary>
        [JsonPropertyName("court")] public bool Short { get; set; }
        /// <summary>Corps plié : on relie la tête aux épaules.</summary>
        [JsonPropertyName("plie")] public bool Folded { get; set; }
        /// <summary>Faux : un bras passe devant le visage, rien n'y est effacé.</summary>
        [JsonPropertyName("avant")] public bool ClearFront { get; set; } = true;
        [JsonPropertyName("special")] public bool Special { get; set; }
        /// <summary>Éclairage des flammes appliqué à la tête.</summary>
        [JsonPropertyName("teinte")] public double[]? Tint { get; set; }
        [JsonPropertyName("chaud")] public bool Warm { get; set; }
        /// <summary>Tête cachée : sa position approchée.</summary>
        [JsonPropertyName("centre")] public double[]? Middle { get; set; }
        /// <summary>Éclairage bleu : veste et cheveux gardent la teinte du jeu.</summary>
        [JsonPropertyName("froid")] public bool Cold { get; set; }
        /// <summary>Contour de la chevelure, sur une image bleue où elle se confond avec la veste.</summary>
        [JsonPropertyName("meche")] public double[][]? HairZone { get; set; }
        /// <summary>Image sans couleurs propres : traits noirs, ou éclair d'une seule teinte.</summary>
        [JsonPropertyName("trait")] public bool Line { get; set; }
        /// <summary>Un bras ou l'épaule passe devant la tête.</summary>
        [JsonPropertyName("devant")] public bool Front { get; set; }
        /// <summary>Part d'un morceau tolérée dans la tête pour qu'il compte encore comme un bras passé devant.</summary>
        [JsonPropertyName("bras")] public double Arm { get; set; } = .5;
    }

    private static Lazy<Dictionary<string, Mark>> Load(string body) => new(() =>
    {
        using var s = typeof(PhotoCharacter).Assembly.GetManifestResourceStream($"Sor4.Core.Characters.photo-{body}.json")!;
        return new Dictionary<string, Mark>(JsonSerializer.Deserialize<Dictionary<string, Mark>>(s)!, StringComparer.OrdinalIgnoreCase);
    });
    private static readonly Lazy<Dictionary<string, Mark>> MarksLazy = Load("axel"), BlazeLazy = Load("blaze"), AdamLazy = Load("adam"), CherryLazy = Load("cherry"), FloydLazy = Load("floyd"), ShivaLazy = Load("shiva");
    internal static IReadOnlyDictionary<string, Mark> Marks => MarksLazy.Value;
    internal static IReadOnlyDictionary<string, Mark> BlazeMarks => BlazeLazy.Value;
    internal static IReadOnlyDictionary<string, Mark> AdamMarks => AdamLazy.Value;
    internal static IReadOnlyDictionary<string, Mark> CherryMarks => CherryLazy.Value;
    internal static IReadOnlyDictionary<string, Mark> FloydMarks => FloydLazy.Value;
    internal static IReadOnlyDictionary<string, Mark> ShivaMarks => ShivaLazy.Value;

    /// <summary>Repères des têtes dessinées, en fraction de leur côté : sommet du crâne et menton.</summary>
    internal static readonly IReadOnlyDictionary<HeadView, (double X1, double Y1, double X2, double Y2)> HeadMarks =
        new Dictionary<HeadView, (double, double, double, double)>
        {
            [HeadView.ThreeQuarter] = (100 / 195.0, 10 / 195.0, 118 / 195.0, 152 / 195.0), [HeadView.Profile] = (95 / 195.0, 10 / 195.0, 130 / 195.0, 158 / 195.0),
            [HeadView.Front] = (97 / 195.0, 10 / 195.0, 95 / 195.0, 142 / 195.0), [HeadView.Down] = (100 / 195.0, 15 / 195.0, 115 / 195.0, 155 / 195.0),
            [HeadView.Back] = (95 / 195.0, 12 / 195.0, 95 / 195.0, 140 / 195.0),
        };

    private readonly PhotoColors _c;
    private readonly IReadOnlyDictionary<HeadView, RgbaImage> _heads;
    private readonly IReadOnlyDictionary<HeadView, (double X1, double Y1, double X2, double Y2)> _marks;

    /// <param name="heads">Têtes détourées (fond transparent), une par vue.</param>
    /// <param name="marks">Repères de ces têtes ; par défaut ceux de la série de référence.</param>
    public PhotoCharacter(PhotoColors colors, IReadOnlyDictionary<HeadView, RgbaImage> heads, IReadOnlyDictionary<HeadView, (double, double, double, double)>? marks = null)
    {
        foreach (var v in Enum.GetValues<HeadView>()) if (!heads.ContainsKey(v)) throw new ArgumentException($"Il manque une vue de la tête ({v}).");
        _c = colors; _marks = marks ?? HeadMarks;
        _heads = new Dictionary<HeadView, RgbaImage>(heads) { [HeadView.Down] = HeadBow.Lower(heads[HeadView.Down], _marks[HeadView.Down]) };
    }

    /// <summary>Menton sur une image du corps d'Axel ; null si la tête est cachée ou l'image inconnue.</summary>
    public static (double X, double Y)? ChinOf(string texture) => Marks.TryGetValue(texture, out var m) && m.Chin is { } c ? (c[0], c[1]) : null;

    /// <summary>Image du jeu (nom sans extension) → image du personnage. Une image sans repère (flammes, éclairs) reste telle quelle.</summary>
    public RgbaImage Paint(string texture, RgbaImage image)
    {
        bool blaze = BlazeMarks.TryGetValue(texture, out var m), adam = !blaze && AdamMarks.TryGetValue(texture, out m), cherry = !blaze && !adam && CherryMarks.TryGetValue(texture, out m), floyd = !blaze && !adam && !cherry && FloydMarks.TryGetValue(texture, out m), shiva = !blaze && !adam && !cherry && !floyd && ShivaMarks.TryGetValue(texture, out m);
        if (!blaze && !adam && !cherry && !floyd && !shiva && !Marks.TryGetValue(texture, out m) || m!.View == "telle") return image;
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        int w = src.Width + 2 * Margin, h = src.Height + 2 * Margin;
        var px = new byte[w * h * 4];
        for (int y = 0; y < src.Height; y++) Buffer.BlockCopy(src.Pixels, y * src.Width * 4, px, ((y + Margin) * w + Margin) * 4, src.Width * 4);
        if (m.Left) Mirror(px, w, h);
        var done = blaze ? PaintBlaze(px, w, h, m) : adam ? PaintAdam(px, w, h, m) : cherry ? PaintCherry(px, w, h, m) : floyd ? PaintFloyd(px, w, h, m) : shiva ? PaintShiva(px, w, h, m) : new Pose(this, px, w, h, m).Run();
        if (m.Left) Mirror(done, w, h);
        var res = new byte[src.Width * src.Height * 4];
        for (int y = 0; y < src.Height; y++) Buffer.BlockCopy(done, ((y + Margin) * w + Margin) * 4, res, y * src.Width * 4, src.Width * 4);
        return new RgbaImage(src.Width, src.Height, res, premultiplied: false);
    }

    private static void Mirror(byte[] px, int w, int h)
    {
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w / 2; x++)
                for (int k = 0; k < 4; k++) { int a = (y * w + x) * 4 + k, b = (y * w + w - 1 - x) * 4 + k; (px[a], px[b]) = (px[b], px[a]); }
    }

    // ---------- Couleurs ----------

    /// <summary>Dégradé d'ombre à lumière : valeur, puis part de la couleur (au-delà de 1 : vers le blanc).</summary>
    private static readonly (double V, double K)[] SkinRamp = { (0, .11), (.35, .42), (.65, .75), (.9, 1), (1, 1.2) }, HairRamp = { (0, .16), (.6, .55), (1, 1) },
        JacketRamp = { (.2, .42), (.4, .66), (.62, 1), (1, 1.18) }, ShirtRamp = { (.3, .4), (.5, .62), (.7, .87), (.85, 1), (1, 2) }, TrousersRamp = { (.1, .27), (.25, .63), (.42, 1), (.7, 1.28) };

    private static void Set(byte[] px, int i, Rgb c, (double V, double K)[] ramp, double v)
    {
        double k = ramp[^1].K;
        if (v <= ramp[0].V) k = ramp[0].K;
        else for (int j = 1; j < ramp.Length; j++) if (v <= ramp[j].V) { var (a, b) = (ramp[j - 1], ramp[j]); k = a.K + (b.K - a.K) * (v - a.V) / (b.V - a.V); break; }
        byte T(byte x) => (byte)Math.Clamp(k <= 1 ? x * k : x + (255 - x) * (k - 1), 0, 255);
        px[i * 4] = T(c.R); px[i * 4 + 1] = T(c.G); px[i * 4 + 2] = T(c.B);
    }

    private static (double H, double S, double V) Hsv(double r, double g, double b)
    {
        r /= 255; g /= 255; b /= 255;
        double mx = Math.Max(r, Math.Max(g, b)), d = mx - Math.Min(r, Math.Min(g, b));
        if (d <= 0) return (0, 0, mx);
        double h = mx == r ? (g - b) / d : mx == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return ((h < 0 ? h + 6 : h) * 60, d / mx, mx);
    }

    // ---------- Une image ----------

    private static HeadView ViewOf(string view) => view switch { "tq" => HeadView.ThreeQuarter, "profil" => HeadView.Profile, "face" => HeadView.Front, "penchee" => HeadView.Down, "dos" => HeadView.Back, _ => throw new InvalidDataException($"Vue inconnue : {view}.") };

    /// <summary>Tête de la vue demandée, tournée et réduite à sa place.</summary>
    private byte[] DrawHead(int width, int height, HeadView view, double cx, double cy, double scale, double angle, RgbaImage? drawn = null)
    {
        // Les repères sont des fractions de la tête d'origine, même si le dessin est prolongé vers le bas.
        var img = drawn ?? _heads[view]; var k = _marks[view]; int w = img.Width, h = img.Height, h0 = _heads[view].Height; var px = new byte[width * height * 4];
        double mx = (k.X1 + k.X2) / 2 * w, my = (k.Y1 + k.Y2) / 2 * h0, co = Math.Cos(angle), si = Math.Sin(angle), reach = Math.Sqrt(w * w + h * h) * scale;
        const int s = 8;
        for (int y = Math.Max(0, (int)(cy - reach)); y <= Math.Min(height - 1, (int)(cy + reach)); y++)
            for (int x = Math.Max(0, (int)(cx - reach)); x <= Math.Min(width - 1, (int)(cx + reach)); x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (int q = 0; q < s * s; q++)
                {
                    double dx = (x + (q % s + .5) / s - cx) / scale, dy = (y + (q / s + .5) / s - cy) / scale;
                    int u = (int)Math.Floor(mx + co * dx + si * dy), v = (int)Math.Floor(my - si * dx + co * dy);
                    if (u < 0 || v < 0 || u >= w || v >= h) continue;
                    int o = (v * w + u) * 4; double al = img.Pixels[o + 3];
                    r += img.Pixels[o] * al; g += img.Pixels[o + 1] * al; b += img.Pixels[o + 2] * al; a += al;
                }
                if (a <= 0) continue;
                int d = (y * width + x) * 4;
                px[d] = (byte)(r / a); px[d + 1] = (byte)(g / a); px[d + 2] = (byte)(b / a); px[d + 3] = (byte)Math.Round(a / (s * s));
            }
        return px;
    }

    private sealed partial class Pose
    {
        private readonly PhotoCharacter _p; private readonly byte[] _o; private readonly Mark _k; private readonly PixelMask _m;
        private readonly int _w, _n;
        private readonly double[] H, S, V;
        private readonly bool[] _op;
        private static readonly (byte, byte, byte) Ink = (12, 8, 8);

        public Pose(PhotoCharacter p, byte[] original, int w, int h, Mark k)
        {
            _p = p; _o = original; _k = k; _m = new PixelMask(w, h); _w = w; _n = w * h;
            H = new double[_n]; S = new double[_n]; V = new double[_n];
            for (int i = 0; i < _n; i++) (H[i], S[i], V[i]) = PhotoCharacter.Hsv(_o[i * 4], _o[i * 4 + 1], _o[i * 4 + 2]);
            _op = _m.Where(i => _o[i * 4 + 3] > 40);
        }

        private (double[] H, double[] S, double[] V) Mean(bool[] on, int side)
        {
            double[] r = _m.BoxMean(i => _o[i * 4], on, side), g = _m.BoxMean(i => _o[i * 4 + 1], on, side), b = _m.BoxMean(i => _o[i * 4 + 2], on, side);
            for (int i = 0; i < _n; i++) (r[i], g[i], b[i]) = PhotoCharacter.Hsv(r[i], g[i], b[i]);
            return (r, g, b);
        }

        private byte[] Recolor()
        {
            var c = _p._c; var px = (byte[])_o.Clone();
            for (int i = 0; i < _n; i++)
            {
                if (_o[i * 4 + 3] == 0) continue;
                double h = H[i], s = S[i], v = V[i];
                bool hair = h is >= 38 and <= 56 && s > .72 && v > .35, vest = h is >= 165 and <= 225 && s < .62 && v > .26;
                if (h is >= 195 and <= 245 && !vest && v > .13) Set(px, i, c.Trousers, TrousersRamp, v);
                else if (vest) Set(px, i, c.Jacket, JacketRamp, v);
                else if ((h <= 37 || h >= 345) && s > .62 && v > .2 && !hair) Set(px, i, c.Skin, SkinRamp, v);
                else if (h is >= 18 and <= 62 && s <= .62 && v > .42 && !hair) Set(px, i, c.Shirt, ShirtRamp, v);
                else if (hair) Set(px, i, c.Hair, HairRamp, v);
            }
            // Le jeu dessine les tissus clairs avec une trame de points : on classe sur la couleur moyenne, pas point par point.
            var net = _m.Where(i => _o[i * 4 + 3] > 128 && V[i] > .22);
            var (hm, sm, vm) = Mean(net, 5);
            var pale = _m.OpenCross(_m.Where(i => net[i] && hm[i] is >= 12 and <= 80 && sm[i] <= .62 && vm[i] > .42 && !(H[i] is >= 165 and <= 250 && S[i] > .3)), 1);
            // Ombres et traits bruns enfermés dans ce tissu.
            var rest = _m.Where(i => net[i] && !pale[i] && (H[i] <= 80 || H[i] >= 345));
            var lb = _m.Label(rest, out var size); var big = _m.OpenCross(pale, 2);
            var around = new int[size.Length]; var inPale = new int[size.Length]; var seen = new int[_n];
            var members = new List<int>[size.Length];
            for (int i = 0; i < _n; i++) if (lb[i] > 0 && size[lb[i]] <= 500) (members[lb[i]] ??= new()).Add(i);
            for (int id = 1; id < size.Length; id++)
            {
                if (members[id] == null) continue;
                foreach (int i in members[id])
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = Math.Abs(dy) - 2; dx <= 2 - Math.Abs(dy); dx++)
                        {
                            int x = i % _w + dx, j = i + dy * _w + dx;
                            if (x < 0 || x >= _w || j < 0 || j >= _n || lb[j] == id || !net[j] || seen[j] == id) continue;
                            seen[j] = id; around[id]++; if (big[j]) inPale[id]++;
                        }
                if (around[id] > 0 && inPale[id] > .6 * around[id]) foreach (int i in members[id]) pale[i] = true;
            }
            {
                // Plis bruns du tee-shirt : fins et bordés de tissu clair, ils ne sont pas de la peau.
                var warm = _m.Where(i => net[i] && !pale[i] && (H[i] <= 40 || H[i] >= 345)); var bulk = _m.Dilate(_m.OpenCross(warm, 5), 1); var thin = _m.Where(i => warm[i] && !bulk[i]);
                var l = _m.Label(thin, out var z); var wide = _m.Dilate(big, 4); var flank = PixelMask.CountIn(l, z.Length, i => wide[i]);
                // Un pli qui touche une main ou un bras reste du tissu là où il est pris entre deux morceaux de tee-shirt.
                var between = _m.CloseCross(big, 5);
                pale = _m.Where(i => pale[i] || (l[i] > 0 && (flank[l[i]] > .5 * z[l[i]] || between[i])));
                // Carreaux de la chemise nouée et ombres des chaussures : un brun terne, alors que la peau du jeu est très saturée.
                var beside = _m.Dilate(big, 6); var dull = _m.OpenCross(_m.Where(i => pale[i] || (warm[i] && hm[i] is >= 14 and <= 62 && sm[i] < .86 && vm[i] < .68)), 1);
                l = _m.Label(_m.Where(i => dull[i] && !pale[i]), out z); var near = PixelMask.CountIn(l, z.Length, i => beside[i]);
                var p1 = pale; pale = _m.Where(i => p1[i] || (l[i] > 0 && near[l[i]] > .4 * z[l[i]]));
                // Plis plus épais, entièrement entourés de tissu.
                var shirt = _m.CloseCross(_m.OpenCross(pale, 2), 9); l = _m.Label(_m.Where(i => warm[i] && !pale[i]), out z); var inside = PixelMask.CountIn(l, z.Length, i => shirt[i]);
                var leather = PixelMask.CountIn(l, z.Length, i => (H[i] <= 13 || H[i] >= 350) && S[i] > .8 && V[i] < .68);
                var p0 = pale; pale = _m.Where(i => p0[i] || (l[i] > 0 && z[l[i]] < 1000 && inside[l[i]] > .8 * z[l[i]] && (leather[l[i]] < .3 * z[l[i]] || (z[l[i]] < 450 && inside[l[i]] > .97 * z[l[i]]))));
            }
            {
                // Chaussures et plis bruns restants : la peau et les gants du jeu sont saturés à plus de 0,9, ces bruns-là jamais.
                var warm = _m.Where(i => net[i] && !pale[i] && (H[i] <= 40 || H[i] >= 345)); var dull = _m.Where(i => warm[i] && S[i] < .86 && V[i] < .72);
                var all = _m.BoxCount(warm, 9); var some = _m.BoxCount(dull, 9); var zone = _m.OpenCross(_m.Where(i => warm[i] && some[i] > .6 * all[i]), 1);
                var l = _m.Label(zone, out var z); var p2 = pale; pale = _m.Where(i => p2[i] || (l[i] > 0 && z[l[i]] >= 40));
                // Éclats bruns restés au milieu d'une chaussure ou d'un pli. Près de la tête, c'est le cou : on n'y touche pas.
                l = _m.Label(_m.Where(i => warm[i] && !pale[i]), out z); var brown = PixelMask.CountIn(l, z.Length, i => S[i] < .88); var to = _m.Nearest(_m.Where(i => l[i] > 0)); var by = _m.Dilate(_m.Where(i => l[i] > 0), 3);
                var rim = new int[z.Length]; var soft = new int[z.Length];
                for (int i = 0; i < _n; i++) if (by[i] && l[i] == 0 && net[i]) { int id = l[to[i]]; rim[id]++; if (pale[i]) soft[id]++; }
                bool Neck(int i) => _k.Chin is { } n && Math.Pow(i % _w - (_k.Left ? _w - 1 - (n[0] + Margin) : n[0] + Margin), 2) + Math.Pow(i / _w - n[1] - Margin, 2) < 90 * 90;
                var p3 = pale; pale = _m.Where(i => p3[i] || (l[i] > 0 && z[l[i]] < 500 && brown[l[i]] > .4 * z[l[i]] && soft[l[i]] > .55 * rim[l[i]] && !Neck(i)));
            }
            for (int i = 0; i < _n; i++) if (pale[i]) Set(px, i, c.Shirt, ShirtRamp, S[i] > .62 ? vm[i] * .82 : vm[i]);
            return px;
        }

        /// <summary>Retire les miettes : petites taches isolées qui faisaient partie d'un seul bloc à l'origine.</summary>
        private void Clean(byte[] px)
        {
            var lo = _m.Label(_op, out var so); int main = 0; for (int i = 1; i < so.Length; i++) if (main == 0 || so[i] > so[main]) main = i;
            var lb = _m.Label(_m.Where(i => px[i * 4 + 3] > 40), out var size);
            var was = PixelMask.CountIn(lb, size.Length, i => lo[i] == main);
            for (int i = 0; i < _n; i++) if (lb[i] == 0 || size[lb[i]] < 40 || (size[lb[i]] < 500 && was[lb[i]] > .3 * size[lb[i]])) px[i * 4 + 3] = 0;
        }

        private static void Paint(byte[] px, int i, (byte R, byte G, byte B) c) { px[i * 4] = c.R; px[i * 4 + 1] = c.G; px[i * 4 + 2] = c.B; }

        internal static void Over(byte[] dst, byte[] src)
        {
            for (int o = 0; o < dst.Length; o += 4)
            {
                double a = src[o + 3] / 255.0, b = dst[o + 3] / 255.0 * (1 - a), t = a + b; if (a <= 0) continue;
                for (int k = 0; k < 3; k++) dst[o + k] = (byte)Math.Round((src[o + k] * a + dst[o + k] * b) / t);
                dst[o + 3] = (byte)Math.Round(t * 255);
            }
        }

        private byte[] Head(HeadView view, double cx, double cy, double scale, double angle) => _p.DrawHead(_w, _m.H, view, cx, cy, scale, angle);

        public byte[] Run()
        {
            var m = _m; var op = _op;
            bool[] W(Func<int, bool> f) => m.Where(f);
            // --- parties du dessin d'origine ---
            var vest = W(i => H[i] is >= 165 and <= 225 && S[i] < .62 && V[i] > .26 && op[i]);
            { var wide = m.Grow(m.Open(vest, 5), 15); var dens = m.BoxCount(vest, 13); var v0 = vest; vest = W(i => v0[i] || (H[i] is >= 165 and <= 222 && S[i] < .76 && V[i] > .2 && op[i] && wide[i] && dens[i] * 255.0 / 169 > 95)); }
            var glove = W(i => (H[i] <= 13 || H[i] >= 350) && S[i] > .8 && V[i] is > .2 and < .68 && op[i]);
            {
                // Tissu tramé : veste et jean se distinguent sur la couleur moyenne.
                var blue0 = W(i => H[i] is >= 165 and <= 250 && V[i] > .13 && op[i]); var (hm, sm, vm) = Mean(blue0, 9); var near = m.Grow(m.Open(vest, 3), 25); var v0 = vest;
                vest = W(i => v0[i] || (blue0[i] && sm[i] < .66 && vm[i] > .3 && hm[i] <= 226 && near[i]));
            }
            if (_k.Warm) { var g = m.Open(W(i => H[i] is >= 75 and <= 200 && S[i] < .8 && V[i] > .16 && op[i]), 3); var v0 = vest; vest = W(i => v0[i] || g[i]); }
            var hair = W(i => H[i] is >= 30 and <= 56 && S[i] > .72 && V[i] > .4 && op[i]);
            var band = W(i => H[i] is >= 205 and <= 240 && S[i] > .82 && V[i] > .36 && op[i]);
            var ra = Recolor();
            for (int i = 0; i < _n; i++) if (vest[i]) Set(ra, i, _p._c.Jacket, JacketRamp, V[i]);
            var band3 = m.Open(band, 3);
            if (_k.View == "rien" || _k.Crown == null || _k.Chin == null)
            {
                // Tête cachée : mèches déjà recoloriées. Le bandeau devient des cheveux là où il passe entre deux mèches ;
                // ses pans qui flottent sont effacés, avec leur contour.
                var whole = (byte[])ra.Clone(); var g = m.Grow(band3, 9); var among = m.CloseCross(m.OpenCross(hair, 1), 9);
                var cloth = W(i => g[i] && H[i] is >= 195 and <= 255 && S[i] > .5 && op[i]); var tail = W(i => cloth[i] && !among[i]);
                for (int i = 0; i < _n; i++) if (tail[i]) ra[i * 4 + 3] = 0; else if (cloth[i]) Set(ra, i, _p._c.Hair, HairRamp, V[i]);
                var beside = m.Dilate(tail, 5); var kept = m.Dilate(m.OpenCross(W(i => op[i] && !tail[i] && V[i] > .22), 1), 3);
                for (int i = 0; i < _n; i++) if (beside[i] && !kept[i] && V[i] <= .3) ra[i * 4 + 3] = 0;
                Mend(ra, whole, vest, glove, tail, null); Clean(ra); return ra;
            }

            // --- repère de la tête : p le long du crâne vers le menton, q vers l'arrière ---
            double X(double x) => _k.Left ? _w - 1 - (x + Margin) : x + Margin;
            double x1 = X(_k.Crown[0]), y1 = _k.Crown[1] + Margin, x2 = X(_k.Chin[0]), y2 = _k.Chin[1] + Margin;
            double ax = x2 - x1, ay = y2 - y1, L = Math.Sqrt(ax * ax + ay * ay), ux = ax / L, uy = ay / L, cx = (x1 + x2) / 2, cy = (y1 + y2) / 2;
            var p = new double[_n]; var q = new double[_n]; var e = new double[_n];
            for (int i = 0; i < _n; i++)
            {
                double dx = i % _w - cx, dy = i / _w - cy; p[i] = dx * ux + dy * uy; q[i] = -dx * uy + dy * ux;
                e[i] = Math.Sqrt(Math.Pow(p[i] / (L * .52), 2) + Math.Pow(q[i] / (L * .47), 2));
            }
            var view = ViewOf(_k.View);
            bool back = view == HeadView.Back;

            // --- ce qu'il faut enlever : cheveux, visage, bandeau et ses rubans ---
            var vest5 = m.Open(vest, 5); var glove7 = m.Open(glove, 7); var glove15 = m.Open(glove, 15); var glove73 = m.Grow(glove7, 3);
            var keep = m.Grow(W(i => vest5[i] || (glove7[i] && e[i] > 1.5) || glove15[i]), 5);
            {
                var lb = m.Label(m.Open(hair, 3), out var sz); var hit = PixelMask.CountIn(lb, sz.Length, i => e[i] <= .95);
                var g = m.Grow(W(i => lb[i] > 0 && hit[lb[i]] > 0), 5); var h0 = hair; hair = W(i => h0[i] && g[i]);
                // Mèches dans l'ombre : plus jaunes que la peau, et collées aux mèches claires.
                var dark = W(i => H[i] is >= 27 and <= 62 && S[i] > .7 && V[i] > .25 && op[i] && e[i] <= 1.8); var h1 = hair;
                lb = m.Label(W(i => dark[i] || (h1[i] && e[i] <= 1.9)), out sz); hit = PixelMask.CountIn(lb, sz.Length, i => h1[i] && e[i] <= 1.9);
                hair = W(i => h1[i] || (dark[i] && hit[lb[i]] > 0));
            }
            var hair9 = m.Open(hair, 3); hair9 = m.Grow(W(i => hair9[i] && e[i] <= 1.9), 9); var band7 = m.Grow(band3, 7); var band5 = m.Grow(W(i => band[i] && e[i] <= 1.9), 5);
            var locks = W(i => hair9[i] || band5[i] || band7[i] || (e[i] <= 1.5 && V[i] < .2 && p[i] < L * .1));
            var gone = W(i => !keep[i] && (locks[i] || e[i] <= 1));
            var ribbon = m.Grow(W(i => band3[i] && e[i] <= 2.8), 13); { var r0 = ribbon; ribbon = m.Grow(W(i => r0[i] && H[i] is >= 195 and <= 250 && S[i] > .55 && op[i] && e[i] <= 2.8), 9); }
            { var r0 = ribbon; ribbon = W(i => r0[i] && op[i] && !glove73[i]); }
            if (_k.Special)
            {
                // Ruban qui flotte au-dessus de la tête.
                var f3 = m.Grow(W(i => H[i] is >= 195 and <= 255 && S[i] > .45 && V[i] > .15 && op[i]), 3); var lb = m.Label(W(i => f3[i] && op[i]), out var sz);
                var sum = new double[sz.Length]; var nearHead = new bool[sz.Length];
                for (int i = 0; i < _n; i++) if (lb[i] > 0) { sum[lb[i]] += i / _w; if (e[i] <= 4.5) nearHead[lb[i]] = true; }
                var g = m.Grow(W(i => lb[i] > 0 && sz[lb[i]] > 20 && nearHead[lb[i]] && sum[lb[i]] / sz[lb[i]] < y1 + L * .1), 9); var r0 = ribbon;
                ribbon = W(i => r0[i] || (g[i] && op[i] && !vest[i] && !glove73[i] && !(H[i] <= 35 && S[i] > .6 && V[i] > .25)));
            }
            void Remove(bool[] z) { for (int i = 0; i < _n; i++) if (z[i]) gone[i] = locks[i] = true; }
            Remove(ribbon);
            {
                // Miettes : couleur isolée, ou contour noir qui ne borde plus rien.
                var zone = m.Grow(gone, 25); var lb = m.Label(W(i => op[i] && !gone[i] && V[i] >= .2), out var sz);
                var small = W(i => lb[i] > 0 && sz[lb[i]] < 220 && e[i] <= 2.8 && zone[i]); var live = m.Grow(W(i => lb[i] > 0 && !small[i]), 11);
                Remove(W(i => small[i] || (op[i] && !gone[i] && V[i] < .2 && e[i] <= 2.8 && zone[i] && !live[i])));
            }
            {
                // Devant le visage : tout morceau qui ne tient pas au corps.
                var lb = m.Label(m.Open(W(i => op[i] && !gone[i]), 9), out var sz); var big = m.Grow(W(i => lb[i] > 0 && sz[lb[i]] >= 900), 11);
                Remove(W(i => op[i] && !gone[i] && !big[i] && e[i] <= 1.7 && p[i] < L * .5 && !vest5[i]));
            }
            bool[] arm;
            {
                var lb = m.Label(m.Open(W(i => op[i] && !gone[i] && !vest[i] && V[i] > .25), 11), out var sz); var far = PixelMask.CountIn(lb, sz.Length, i => e[i] > 1.7);
                arm = m.Grow(W(i => lb[i] > 0 && far[lb[i]] >= 700), 13);
            }
            return Join(ra, vest, vest5, glove, glove73, arm, gone, locks, ribbon, keep, p, q, e, view, cx, cy, ax, ay, L);
        }

        /// <summary>Couleur médiane, autour du pixel, de la couleur valable la plus proche.</summary>
        private (byte, byte, byte) Median(byte[] px, int[] near, int i, int r, double k)
        {
            Span<int> a = stackalloc int[256], b = stackalloc int[256], c = stackalloc int[256]; a.Clear(); b.Clear(); c.Clear(); int n = 0;
            for (int y = Math.Max(0, i / _w - r); y <= Math.Min(_m.H - 1, i / _w + r); y++)
                for (int x = Math.Max(0, i % _w - r); x <= Math.Min(_w - 1, i % _w + r); x++) { int o = near[y * _w + x] * 4; a[px[o]]++; b[px[o + 1]]++; c[px[o + 2]]++; n++; }
            byte Mid(Span<int> h) { int s = 0; for (int v = 0; v < 256; v++) if ((s += h[v]) > n / 2) return (byte)(v * k); return 0; }
            return (Mid(a), Mid(b), Mid(c));
        }
    }
}
