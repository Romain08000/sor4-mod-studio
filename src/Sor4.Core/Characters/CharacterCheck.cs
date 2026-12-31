using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Défaut possible sur une image d'un personnage créé.</summary>
public enum FlawKind { Hole, Detached, Stain }

/// <summary>Défaut possible : sa taille en pixels et le rectangle à montrer.</summary>
public sealed record Flaw(FlawKind Kind, int Size, int Left, int Top, int Right, int Bottom);

/// <summary>
/// Compare une image peinte à celle du jeu et relève ce qui se voit en jouant : trou dans le dessin,
/// tête ou morceau détaché du corps, tache couleur peau au milieu d'un vêtement.
/// </summary>
public static class CharacterCheck
{
    /// <summary>Images regardées une à une : le petit reste signalé y est connu et ne se remarque pas en jouant. Les signaler à chaque fois ferait ignorer les vraies alertes.</summary>
    private static readonly HashSet<string> Reviewed = new(StringComparer.OrdinalIgnoreCase)
    {
        "axel_anim0164", "axel_anim0181", "axel_anim0236", "axel_anim0477", "axel_anim0548", "ultra_axel_0043", "ultra_axel_0057", "cherry_0439",
    };

    /// <summary>Vrai si l'image (nom du jeu) a déjà été examinée et acceptée.</summary>
    public static bool IsReviewed(string texture) => Reviewed.Contains(texture[(texture.LastIndexOf('/') + 1)..]);

    public const int MinHole = 60, MinDetached = 400, MinStain = 60, MaxStain = 1800, NeckReach = 90;

    /// <param name="stains">Chercher aussi les taches : fiable seulement sur le corps d'Axel, dont la peau est très saturée dans le jeu.</param>
    /// <param name="chin">Menton : le cou dessiné autour remplace exprès le tissu du jeu, ce n'est pas une tache.</param>
    public static IReadOnlyList<Flaw> Check(RgbaImage game, RgbaImage painted, PhotoColors colors, bool stains, (double X, double Y)? chin = null)
    {
        if (game.Width != painted.Width || game.Height != painted.Height) throw new ArgumentException("Les deux images n'ont pas la même taille.");
        var m = new PixelMask(game.Width, game.Height); var found = new List<Flaw>(); byte[] a = game.Pixels, b = painted.Pixels;
        bool[] was = m.Where(i => a[i * 4 + 3] > 128), now = m.Where(i => b[i * 4 + 3] > 128);

        // Trou : le jeu y dessine quelque chose, le personnage n'a plus rien, et le dessin l'entoure.
        var closed = m.FillHoles(now);
        var hole = m.OpenCross(m.Where(i => was[i] && !now[i] && closed[i]), 1);
        if (PixelMask.Any(hole))
        {
            // Entre un bras levé et la tête, on voit normalement au travers : seul compte un trou bordé d'un même vêtement.
            var lh = m.Label(hole, out var sh); var by = m.Dilate(hole, 6); var own = m.Nearest(hole); var fabrics = new[] { colors.Shirt, colors.Jacket, colors.Trousers }.Select(c => Tone(c.R, c.G, c.B)).ToArray();
            var edge = new int[sh.Length]; var same = new int[sh.Length];
            for (int i = 0; i < m.N; i++) if (by[i] && Lit(i)) { int id = lh[own[i]]; edge[id]++; var t = Tone(b[i * 4], b[i * 4 + 1], b[i * 4 + 2]); if (fabrics.Any(x => Distance(t, x) < .06)) same[id]++; }
            Add(FlawKind.Hole, m.Where(i => lh[i] > 0 && edge[lh[i]] > 8 && same[lh[i]] > .7 * edge[lh[i]]), MinHole);
        }

        // Morceau détaché : dans le jeu, il tenait au reste.
        var lw = m.Label(was, out var sw); int body = Biggest(sw);
        var ln = m.Label(now, out var sn); int main = Biggest(sn);
        var held = PixelMask.CountIn(ln, sn.Length, i => lw[i] == body);
        // Un simple trait d'effet ne compte pas, ni un morceau qui touche presque le corps.
        var flat = PixelMask.CountIn(ln, sn.Length, Lit); var close = m.Dilate(m.Where(i => main > 0 && ln[i] == main), 5); var near5 = PixelMask.CountIn(ln, sn.Length, i => close[i]);
        Add(FlawKind.Detached, m.Where(i => ln[i] > 0 && ln[i] != main && held[ln[i]] > .5 * sn[ln[i]] && flat[ln[i]] > .3 * sn[ln[i]] && near5[ln[i]] == 0), MinDetached);

        // Tache : petit morceau couleur peau, entouré d'un vêtement d'une couleur bien différente.
        if (stains) foreach (var cloth in new[] { colors.Shirt, colors.Jacket, colors.Trousers }.Distinct())
        {
            if (Distance(Tone(colors.Skin.R, colors.Skin.G, colors.Skin.B), Tone(cloth.R, cloth.G, cloth.B)) < .12) continue;
            (double, double) skin = Tone(colors.Skin.R, colors.Skin.G, colors.Skin.B), fabric = Tone(cloth.R, cloth.G, cloth.B);
            var isSkin = m.Where(i => Lit(i) && Distance(Tone(b[i * 4], b[i * 4 + 1], b[i * 4 + 2]), skin) < .05);
            var isCloth = m.Where(i => Lit(i) && Distance(Tone(b[i * 4], b[i * 4 + 1], b[i * 4 + 2]), fabric) < .05);
            var lb = m.Label(isSkin, out var size); var ring = new int[size.Length]; var inCloth = new int[size.Length];
            var near = m.Dilate(isSkin, 4); var touch = m.Dilate(isSkin, 1); var owner = m.Nearest(isSkin);
            for (int i = 0; i < m.N; i++)
            {
                if (!near[i] || touch[i] || !Lit(i)) continue;
                int id = lb[owner[i]]; ring[id]++; if (isCloth[i]) inCloth[id]++;
            }
            // Dans le jeu, la peau et les gants sont très saturés ; un tissu ou une chaussure l'est moins.
            var dull = new int[size.Length]; var neck = PixelMask.CountIn(lb, size.Length, i => chin is { } n && Math.Pow(i % m.W - n.X, 2) + Math.Pow(i / m.W - n.Y, 2) < NeckReach * NeckReach);
            for (int i = 0; i < m.N; i++) if (lb[i] > 0) { int hi = Math.Max(a[i * 4], Math.Max(a[i * 4 + 1], a[i * 4 + 2])), lo = Math.Min(a[i * 4], Math.Min(a[i * 4 + 1], a[i * 4 + 2])); if (hi - lo < .86 * hi) dull[lb[i]]++; }
            Add(FlawKind.Stain, m.Where(i => lb[i] > 0 && dull[lb[i]] > .5 * size[lb[i]] && size[lb[i]] <= MaxStain && neck[lb[i]] == 0 && ring[lb[i]] >= 8 && inCloth[lb[i]] > .8 * ring[lb[i]]), MinStain);
        }
        return found;

        bool Lit(int i) => now[i] && Math.Max(b[i * 4], Math.Max(b[i * 4 + 1], b[i * 4 + 2])) > 60;

        void Add(FlawKind kind, bool[] zone, int least)
        {
            var lb = m.Label(zone, out var size); var box = new (int L, int T, int R, int B)[size.Length];
            for (int id = 0; id < box.Length; id++) box[id] = (int.MaxValue, int.MaxValue, 0, 0);
            for (int i = 0; i < m.N; i++)
                if (lb[i] is > 0 and var id) { int x = i % m.W, y = i / m.W; var o = box[id]; box[id] = (Math.Min(o.L, x), Math.Min(o.T, y), Math.Max(o.R, x + 1), Math.Max(o.B, y + 1)); }
            for (int id = 1; id < size.Length; id++) if (size[id] >= least) found.Add(new Flaw(kind, size[id], box[id].L, box[id].T, box[id].R, box[id].B));
        }
    }

    private static int Biggest(int[] size) { int best = 0; for (int i = 1; i < size.Length; i++) if (best == 0 || size[i] > size[best]) best = i; return best; }

    /// <summary>Teinte sans la lumière : une ombre garde la même.</summary>
    private static (double, double) Tone(double r, double g, double b) { double t = Math.Max(1, r + g + b); return (r / t, g / t); }

    private static double Distance((double A, double B) x, (double A, double B) y) => Math.Sqrt((x.A - y.A) * (x.A - y.A) + (x.B - y.B) * (x.B - y.B));
}
