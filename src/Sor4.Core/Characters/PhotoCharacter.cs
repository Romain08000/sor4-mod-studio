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
        _c = colors; _heads = heads; _marks = marks ?? HeadMarks;
    }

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
    private byte[] DrawHead(int width, int height, HeadView view, double cx, double cy, double scale, double angle)
    {
        var img = _heads[view]; var k = _marks[view]; int w = img.Width, h = img.Height; var px = new byte[width * height * 4];
        double mx = (k.X1 + k.X2) / 2 * w, my = (k.Y1 + k.Y2) / 2 * h, co = Math.Cos(angle), si = Math.Sin(angle), reach = Math.Sqrt(w * w + h * h) * scale;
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

    private sealed class Pose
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
                // Tête cachée : mèches déjà recoloriées, bandeau effacé.
                var g = m.Grow(band3, 9);
                for (int i = 0; i < _n; i++) if (g[i] && H[i] is >= 195 and <= 255 && S[i] > .5 && op[i]) ra[i * 4 + 3] = 0;
                Clean(ra); return ra;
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
            var ring = W(i => op[i] && e[i] <= 1.55 && p[i] < L * .45 && !vest5[i]);
            if (_k.ClearFront) Remove(W(i => ring[i] && q[i] < -L * .05 && !arm[i]));
            bool upright = view is HeadView.ThreeQuarter or HeadView.Profile or HeadView.Front && uy > .8;
            if (upright) Remove(W(i => ring[i] && q[i] >= -L * .05 && p[i] <= L * .12 && !arm[i]));
            var glove3 = m.Grow(glove, 3);
            var nape = back ? new bool[_n] : W(i => !gone[i] && q[i] >= -L * .05 && ((ring[i] && p[i] > -L * .1)
                || (upright && op[i] && e[i] <= 1.75 && p[i] > L * .05 && p[i] < L * .62 && !vest5[i] && !arm[i] && !glove3[i])));
            var skin = new List<int>();
            for (int i = 0; i < _n; i++) if (op[i] && !gone[i] && !nape[i] && H[i] is >= 12 and <= 27 && S[i] > .6 && V[i] > .6 && e[i] <= 2.6) skin.Add(i);
            (byte, byte, byte)? tone = null;
            if (skin.Count > 60)
            {
                byte Med(int c) { var v = skin.Select(i => ra[i * 4 + c]).OrderBy(b => b).ToArray(); return (byte)(v[v.Length / 2] * .9); }
                tone = (Med(0), Med(1), Med(2));
                for (int i = 0; i < _n; i++) if (nape[i] && (V[i] > .2 || upright)) Paint(ra, i, tone.Value);
            }
            var under = (byte[])ra.Clone();
            for (int i = 0; i < _n; i++) { if (locks[i] && !keep[i]) under[i * 4 + 3] = 0; if (gone[i]) ra[i * 4 + 3] = 0; }

            // --- tête de la personne ---
            var hm0 = _p._marks[view]; var himg = _p._heads[view];
            double hx = (hm0.X2 - hm0.X1) * himg.Width, hy = (hm0.Y2 - hm0.Y1) * himg.Height, hl = Math.Sqrt(hx * hx + hy * hy), scale = L * 1.04 / hl, tx = cx, ty = cy;
            if (!_k.Special)
            {
                // Taille constante d'une image à l'autre ; le menton bouge moins que le crâne, pour garder le cou.
                double k0 = 63 * 1.04 / hl, k1 = k0 * Math.Clamp(scale / k0, .95, 1.05), d = L * .5 * (1 - k1 / scale) * .5; tx += ux * d; ty += uy * d; scale = k1;
                for (int i = 0; i < _n; i++) p[i] -= d;
            }
            var ta = Head(view, tx + .5, ty + .5, scale, Math.Atan2(ay, ax) - Math.Atan2(hy, hx));
            if (!_k.Special) { double d = (tx - cx) * ux + (ty - cy) * uy; for (int i = 0; i < _n; i++) p[i] += d; }
            double cut = L * (_k.Short || back ? .5 : .62);
            for (int i = 0; i < _n; i++)
            {
                if (p[i] > cut) ta[i * 4 + 3] = 0;
                if (_k.Tint is { Length: 3 } t) for (int c = 0; c < 3; c++) ta[i * 4 + c] = (byte)Math.Clamp(ta[i * 4 + c] * t[c], 0, 255);
            }
            var head = W(i => ta[i * 4 + 3] > 128);

            // --- trous entre la tête, le cou et le col : couleur voisine, bordée d'un trait noir ---
            var full = W(i => under[i * 4 + 3] > 128 || ra[i * 4 + 3] > 128 || head[i]); var filled = m.FillHoles(full);
            var closed = m.CloseCross(full, _k.Folded ? 24 : PixelMask.Count(ribbon) > 1500 ? 16 : 11);
            var hole = W(i => !full[i] && (closed[i] || filled[i]) && ((op[i] && p[i] > -L * .15 && (q[i] > -L * .1 || p[i] > L * .42 || filled[i]) && e[i] <= 2.8)
                || ribbon[i] || (_k.Folded && op[i] && e[i] <= 2.2)));
            if (!_k.Folded) { var h0 = hole; hole = W(i => h0[i] && (p[i] > L * .12 || ribbon[i] || back)); }
            { var h0 = hole; var o7 = m.Open(h0, 7); hole = W(i => o7[i] || (filled[i] && h0[i])); }
            var ok0 = W(i => op[i] && !gone[i] && V[i] > .3 && !hair[i] && !band[i]);
            if (PixelMask.Any(hole) && PixelMask.Any(ok0))
            {
                var near = m.Nearest(ok0); var edge = m.Dilate(W(i => !full[i] && !hole[i]), 3); var grown = m.Dilate(hole, 2);
                var put = new List<(int I, (byte, byte, byte) C)>();
                for (int i = 0; i < _n; i++)
                    if (grown[i] && under[i * 4 + 3] < 200 && op[i]) put.Add((i, hole[i] && edge[i] ? Ink : Median(ra, near, i, 10, .86)));
                foreach (var (i, c) in put) { Paint(under, i, c); under[i * 4 + 3] = 255; }
            }
            // Épaule derrière le cou, que les cheveux d'Axel cachaient : le cou rejoint le col.
            // Seulement s'il y a du vêtement plus loin derrière : sinon ce serait une bosse.
            var solid = W(i => ra[i * 4 + 3] > 128 && vest[i] && !nape[i]); var bare = W(i => under[i * 4 + 3] <= 128 || nape[i]);
            var slope = upright ? W(i =>
            {
                if (!op[i] || !bare[i] || q[i] <= 0 || q[i] >= L * 1.15 || p[i] <= L * .13) return false;
                for (double t = 1; q[i] + t < L * 1.3; t++)
                {
                    int x = (int)Math.Round(i % _w - uy * t), y = (int)Math.Round(i / _w + ux * t);
                    if (x < 0 || y < 0 || x >= _w || y >= m.H) return false;
                    if (solid[y * _w + x]) return true;
                }
                return false;
            }) : new bool[_n];
            if (upright && tone is { } neck)
                for (int i = 0; i < _n; i++)
                {
                    // Du bas du crâne jusqu'au col, en s'évasant vers les épaules.
                    double ev = Math.Max(0, p[i] - L * .05) / L;
                    if (p[i] > 0 && p[i] < L * .85 && (q[i] < L * (.30 + .45 * Math.Pow(ev, 1.5)) || slope[i]) && q[i] > -L * .12 && ra[i * 4 + 3] <= 128) { Paint(under, i, neck); under[i * 4 + 3] = 255; hole[i] = true; }
                    if (nape[i] && !slope[i] && q[i] > L * (.36 + .62 * Math.Pow(ev, 1.2))) { ra[i * 4 + 3] = under[i * 4 + 3] = 0; gone[i] = true; }
                }
            var f = new byte[_n * 4]; Over(f, under); Over(f, ta); Over(f, ra);

            // --- finition ---
            bool[] Vis(int t = 128) => W(i => f[i * 4 + 3] > t);
            {
                // Trait bleu laissé au bord du ruban.
                var near = m.Grow(ribbon, 15);
                var blue = W(i => { if (f[i * 4 + 3] <= 40 || !near[i] || head[i]) return false; var (h, s, v) = PhotoCharacter.Hsv(f[i * 4], f[i * 4 + 1], f[i * 4 + 2]); return h is >= 185 and <= 330 && s > .12 && v > .12 && H[i] is >= 185 and <= 330; });
                if (PixelMask.Any(blue))
                {
                    var g = m.Grow(blue, 3); blue = W(i => g[i] && f[i * 4 + 3] > 40 && near[i] && !head[i]);
                    var ok = W(i => f[i * 4 + 3] > 40 && !blue[i] && vest[i] && Math.Max(f[i * 4], Math.Max(f[i * 4 + 1], f[i * 4 + 2])) > 64);
                    if (PixelMask.Any(ok)) m.Smooth(f, blue, ok, 7);
                }
            }
            Clean(f);
            var vis = Vis(); var gl = m.Grow(W(i => glove[i] && !head[i]), 3); var around = m.Grow(W(i => gone[i] || hole[i]), 9);
            var touch = W(i => around[i] && e[i] <= 2.3 && !gl[i] && p[i] > -L * .6);
            var dense = m.BoxCount(vis, 13); var thick = m.OpenCross(vis, 2); var firm = W(i => (dense[i] >= 85 && thick[i]) || head[i]);
            var cloth = m.Grow(vest5, 3); { var c0 = cloth; cloth = W(i => (c0[i] || arm[i]) && op[i] && !ribbon[i]); }
            for (int i = 0; i < _n; i++) if (touch[i] && !firm[i] && !head[i] && !cloth[i]) f[i * 4 + 3] = 0;
            var plus = W(i => touch[i] && firm[i] && !vis[i]);
            if (PixelMask.Any(plus)) { m.Smooth(f, plus, W(i => vis[i] && !plus[i]), 3); for (int i = 0; i < _n; i++) if (plus[i]) f[i * 4 + 3] = 255; }
            vis = Vis(); var rim = m.Dilate(W(i => !vis[i]), 2); rim = W(i => rim[i] && vis[i] && !head[i] && touch[i]);
            for (int i = 0; i < _n; i++) if (rim[i]) Paint(f, i, Ink);
            {
                // Morceaux qui ne tiennent qu'à la tête, ou au corps par un fil.
                var lb = m.Label(m.OpenCross(W(i => f[i * 4 + 3] > 128 && !head[i]), 3), out var sz);
                if (sz.Length > 1)
                {
                    var good = m.Dilate(W(i => lb[i] > 0 && sz[lb[i]] >= 700), 6); var reach = m.Grow(W(i => gone[i] || hole[i]), 15);
                    var loose = W(i => f[i * 4 + 3] > 128 && !head[i] && !good[i] && e[i] <= 2.6 && p[i] < L * .75 && reach[i]);
                    for (int i = 0; i < _n; i++) if (loose[i]) f[i * 4 + 3] = 0;
                    vis = Vis(); var d = m.Dilate(loose, 2); rim = W(i => d[i] && vis[i] && !head[i]);
                    for (int i = 0; i < _n; i++) if (rim[i]) Paint(f, i, Ink);
                }
            }
            {
                // Trous percés dans la veste : pleins à l'origine, entourés de tissu ou à l'emplacement du ruban.
                vis = Vis(); var fill = m.FillHoles(vis); var lb = m.Label(W(i => fill[i] && !vis[i] && op[i]), out var sz); var inRibbon = PixelMask.CountIn(lb, sz.Length, i => ribbon[i]);
                for (int id = 1; id < sz.Length; id++)
                {
                    if (sz[id] >= 420 && inRibbon[id] <= sz[id] * .4) continue;
                    var z = m.Grow(W(i => lb[i] == id), 7); { var z0 = z; z = W(i => z0[i] && op[i] && !head[i]); }
                    var ok = W(i => vis[i] && !z[i] && !head[i] && Math.Max(f[i * 4], Math.Max(f[i * 4 + 1], f[i * 4 + 2])) > 60);
                    if (!PixelMask.Any(ok)) continue;
                    m.Smooth(f, z, ok, 4); for (int i = 0; i < _n; i++) if (z[i]) { f[i * 4 + 3] = 255; vis[i] = true; }
                }
            }
            {
                // Pointillés noirs au bord du cou.
                bool Dark(int i) => f[i * 4] < 50 && f[i * 4 + 1] < 50 && f[i * 4 + 2] < 50;
                var black = W(i => Dark(i) && vis[i] && touch[i] && !head[i] && !rim[i]); var lb = m.Label(black, out var sz);
                var dots = W(i => lb[i] > 0 && sz[lb[i]] < 25); var ok = W(i => vis[i] && !black[i] && !head[i] && !rim[i]);
                if (PixelMask.Any(dots) && PixelMask.Any(ok)) m.Smooth(f, dots, ok, 3);
            }
            Clean(f);
            return f;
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
