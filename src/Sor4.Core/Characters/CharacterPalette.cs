using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>
/// Tenue « palette » d'un personnage rétro (SOR1 à SOR3). Le jeu n'a pas d'autres dessins pour ces tenues : il lit la
/// couleur de chaque pixel de la tenue d'origine et la remplace par celle rangée à cette place dans une image de 512 × 512
/// (64 niveaux de rouge en largeur, 64 de vert en hauteur, 64 carreaux pour le bleu). Recolorer une partie, c'est donc
/// changer les cases des couleurs d'origine de cette partie, quelle que soit la couleur qui s'y trouve.
/// </summary>
public sealed class CharacterPalette
{
    private const int Side = 512, Levels = 64, Reach = 16;
    /// <summary>Part minimale d'une couleur dans une partie (ou d'une partie dans une couleur) pour qu'elle la suive.</summary>
    private const double MinShare = 0.15;

    private readonly PartModel _model;
    private readonly RgbaImage _lut;
    private readonly List<(int R, int G, int B, int[] Count)> _colors = new();
    private readonly int[] _nearest = new int[Levels * Levels * Levels];
    private readonly bool[,] _belongs;

    public static bool IsPalette(RgbaImage image) => image.Width == Side && image.Height == Side;

    /// <param name="poses">Quelques images de la tenue d'origine : elles disent quelle couleur sert à quelle partie.</param>
    public CharacterPalette(PartModel model, RgbaImage palette, IEnumerable<RgbaImage> poses)
    {
        if (!IsPalette(palette)) throw new InvalidDataException("Cette palette de tenue n'a pas la taille attendue.");
        _model = model; _lut = palette.Premultiplied ? TextureCodec.Unpremultiply(palette) : palette;
        var votes = new Dictionary<int, int[]>(); var totals = new double[model.Parts.Count];
        foreach (var pose in poses)
        {
            var src = pose.Premultiplied ? TextureCodec.Unpremultiply(pose) : pose; var p = src.Pixels;
            var owner = model.Classify(src);
            for (int k = 0; k < owner.Length; k++)
            {
                if (owner[k] < 0 || p[k * 4 + 3] < 200) continue;
                int cell = Cell(p[k * 4], p[k * 4 + 1], p[k * 4 + 2]);
                if (!votes.TryGetValue(cell, out var c)) votes[cell] = c = new int[model.Parts.Count];
                c[owner[k]]++; totals[owner[k]]++;
            }
        }
        foreach (var (cell, count) in votes) _colors.Add(((cell & 63) * 4 + 2, (cell >> 6 & 63) * 4 + 2, (cell >> 12) * 4 + 2, count));
        _belongs = new bool[_colors.Count, model.Parts.Count];
        for (int c = 0; c < _colors.Count; c++)
        {
            var (r, g, b, count) = _colors[c]; double all = count.Sum();
            // L'ombre commune à tout le dessin (et les contours) ne suit une partie que si elle lui appartient presque entièrement.
            bool shade = Math.Max(r, Math.Max(g, b)) < 48;
            for (int q = 0; q < count.Length; q++)
                _belongs[c, q] = shade ? count[q] >= 0.6 * all : count[q] >= MinShare * all || count[q] >= MinShare * Math.Max(1, totals[q]);
        }
        Parallel.For(0, Levels, b =>
        {
            for (int cell = b << 12; cell < (b + 1) << 12; cell++)
            {
                int r0 = (cell & 63) * 4 + 2, g0 = (cell >> 6 & 63) * 4 + 2, b0 = b * 4 + 2, best = -1, bd = Reach * Reach + 1;
                for (int c = 0; c < _colors.Count; c++)
                {
                    var (r, g, bl, _) = _colors[c]; int dr = r - r0; if (dr > Reach || dr < -Reach) continue;
                    int dd = dr * dr + (g - g0) * (g - g0) + (bl - b0) * (bl - b0);
                    if (dd < bd) { bd = dd; best = c; }
                }
                _nearest[cell] = best;
            }
        });
    }

    private static int Cell(byte r, byte g, byte b) => r >> 2 | (g >> 2) << 6 | (b >> 2) << 12;
    private static int Pixel(int cell) { int b = cell >> 12; return ((b >> 3) * Levels + (cell >> 6 & 63)) * Side + (b & 7) * Levels + (cell & 63); }

    /// <summary>Ce que le jeu affiche : l'image d'origine passée par la palette de la tenue.</summary>
    public static RgbaImage Apply(RgbaImage image, RgbaImage palette)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image; var px = (byte[])src.Pixels.Clone();
        for (int i = 0; i < px.Length; i += 4)
        {
            int k = Pixel(Cell(px[i], px[i + 1], px[i + 2])) * 4;
            px[i] = palette.Pixels[k]; px[i + 1] = palette.Pixels[k + 1]; px[i + 2] = palette.Pixels[k + 2];
        }
        return new RgbaImage(src.Width, src.Height, px, premultiplied: false);
    }

    public RgbaImage Show(RgbaImage image) => Apply(image, _lut);

    /// <summary>La palette avec les nouvelles couleurs. Une couleur partagée suit la partie recoloriée qui l'emploie le plus.</summary>
    public RgbaImage Recolor(IReadOnlyList<RecolorRule> rules)
    {
        var px = (byte[])_lut.Pixels.Clone();
        for (int cell = 0; cell < _nearest.Length; cell++)
        {
            int c = _nearest[cell]; if (c < 0) continue;
            RecolorRule? rule = null; int most = 0;
            foreach (var r in rules)
                if (r.Model != null && r.Part >= 0 && _belongs[c, r.Part] && _colors[c].Count[r.Part] > most) { most = _colors[c].Count[r.Part]; rule = r; }
            if (rule == null) continue;
            int i = Pixel(cell) * 4; var now = ColorMath.FromRgb(px[i], px[i + 1], px[i + 2]);
            double shape = Math.Max(_colors[c].R, Math.Max(_colors[c].G, _colors[c].B)) / 255.0;
            if (CharacterLook.Shift(rule, now.H, now.S, now.V, shape) is not { } n) continue;
            (px[i], px[i + 1], px[i + 2]) = ColorMath.ToRgb(n);
        }
        return new RgbaImage(Side, Side, px, premultiplied: false);
    }
}
