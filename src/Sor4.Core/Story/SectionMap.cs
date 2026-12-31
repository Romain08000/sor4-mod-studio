using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>
/// Image d'un niveau par tronçons (0.3.0) : chaque tronçon est une image entière peinte d'après le lieu, sans recopier le
/// précédent (l'ancienne méthode prolongeait la rue image après image : sur un long niveau, le décor dérivait, se répétait
/// et se délavait). Les tronçons sont posés bout à bout, puis chaque jonction est repeinte sur une bande étroite par un
/// modèle qui sait repeindre une zone, avec un élément de décor vertical qui fait la transition.
/// </summary>
public static class SectionMap
{
    /// <summary>Largeur de la fenêtre repeinte autour d'une jonction (px, à la taille de l'IA).</summary>
    public const int SeamWindow = 1024;
    /// <summary>Demi-largeur de la bande repeinte de chaque côté de la jonction, et largeur du fondu à ses bords.</summary>
    public const int SeamHalf = 176, SeamFeather = 112; // fondu élargi (0.3.2) : sur 64 px, un changement de devanture au bord de la bande se voyait comme une arête
    /// <summary>Force de la repeinte des jonctions : la bande est entièrement redessinée.</summary>
    public const double SeamStrength = 1.0;

    /// <summary>Assez pour la carte la plus longue (40 000 px) avec des tronçons de 1 909 px : à 12, la fin d'une longue carte répétait son début.</summary>
    public const int MaxSections = 24;

    /// <summary>
    /// Nombre de tronçons et largeur finale (px, à 1 400 de haut). <paramref name="wanted"/> = 0 : assez de tronçons pour la
    /// largeur voulue ; sinon ce nombre exact (la carte s'allonge s'il en faut plus, le début se répète s'il en faut moins).
    /// </summary>
    public static (int Sections, int Width) Plan(int width, int wanted, int w, int h, int min, int max, int height = MapImage.StandardHeight)
    {
        int section = SectionWidth(w, h, height);
        if (wanted <= 0) return (Math.Clamp((int)Math.Ceiling(width / (double)section), 1, MaxSections), width);
        int n = Math.Clamp(wanted, 1, 12);
        return (n, Math.Clamp(Math.Max(width, n * section), min, max));
    }

    /// <summary>Largeur d'un tronçon une fois la carte mise à 1 400 px de haut (3 258 px pour une image de 2 048 x 880).</summary>
    public static int SectionWidth(int w, int h, int height = MapImage.StandardHeight) => (int)Math.Floor(w * height / (double)h);

    /// <summary>
    /// Ce qui distingue un tronçon des autres : chaque tronçon met en avant un autre élément du lieu, comme quand on avance
    /// dans un niveau du jeu. L'ordre dépend de <paramref name="seed"/> pour que deux niveaux ne se ressemblent pas.
    /// </summary>
    public static readonly string[] Focus =
    {
        "Au centre de ce tronçon : une grande entrée typique du lieu (porte, portail, rideau de fer ou sas), bien éclairée.",
        "Dans ce tronçon : des fenêtres, vitrines ou baies éclairées, avec le mobilier et les objets typiques du lieu derrière.",
        "Dans ce tronçon : un renfoncement du mur avec des caisses, des tonneaux ou des objets typiques du lieu posés contre le mur.",
        "Dans ce tronçon : une partie plus sombre et technique, avec canalisations, grilles, machines ou étagères typiques du lieu.",
        "Dans ce tronçon : un grand élément typique du lieu posé contre le mur (comptoir, machine, véhicule, scène ou grosse installation), sous une lumière forte et colorée ; aucune ouverture vers le fond.",
        "Dans ce tronçon : un mur couvert de détails du lieu (tuyaux, câbles, lampes, plaques, décorations).",
    };

    /// <summary>Demande d'image d'un tronçon : le lieu, ce qui le distingue, le style du jeu, et la cohérence avec les autres.</summary>
    public static string SectionPrompt(string scene, int part, int parts, string? style, long seed)
    {
        string focus = Focus[(int)((part + (seed % Focus.Length) + Focus.Length) % Focus.Length)];
        return StoryGenerator.ImagePrompt(scene, 0, 1, style) +
               (parts > 1 ? $" Tronçon {part + 1} sur {parts} d'un même niveau : même lieu, même heure, même lumière, mêmes couleurs et même sol que les autres tronçons, " +
                            "le sol et le bas du mur exactement à la même hauteur. " + focus : "");
    }

    /// <summary>
    /// Demande d'image pour repeindre une jonction : le lieu, et le décor qui continue d'un tronçon à l'autre.
    /// Ne pas demander de pilier au milieu : le modèle peignait alors un gros pilier ou un pan de mur nu et flou sur toute
    /// la bande (2 jonctions sur 6 dans l'avenue, 26/12/2026) ; demander que le décor continue a donné des façades prolongées.
    /// </summary>
    public static string SeamPrompt(string scene, string? style) =>
        StoryGenerator.ImagePrompt(scene, 0, 1, style) +
        " Entre la partie gauche et la partie droite, le décor continue sans interruption : mêmes étages, fenêtres, devantures, lampes et matières, " +
        "aussi détaillés que de chaque côté, sans pan de mur nu ; le bas du mur et le sol continuent à la même hauteur.";

    /// <summary>
    /// Raccord par image de référence (Cloudflare, qui ne repeint pas une zone masquée) : l'IA reçoit la fenêtre de la
    /// jonction (esquisse prolongée de chaque côté) et la redessine entière ; seule la bande du milieu est gardée.
    /// </summary>
    public static string SeamEditPrompt(string scene, string? style) =>
        "Redessine l'image 0 à l'identique : même cadrage, même perspective, mêmes objets aux mêmes places, mêmes couleurs et même lumière, " +
        "le sol et le bas du mur exactement à la même hauteur. Au milieu, le décor de gauche et celui de droite se rejoignent sans aucune coupure " +
        "ni changement de teinte, aussi détaillé que de chaque côté, sans pan de mur nu. " + StoryGenerator.ImagePrompt(scene, 0, 1, style);

    /// <summary>Réduit une image pour que son plus grand côté fasse au plus <paramref name="max"/> px (forme gardée).</summary>
    public static RgbaImage Fit(RgbaImage im, int max)
    {
        double k = Math.Min(1.0, max / (double)Math.Max(im.Width, im.Height));
        return k >= 1 ? im : ImageScale.Lanczos(im, Math.Max(16, (int)(im.Width * k)), Math.Max(16, (int)(im.Height * k)));
    }

    /// <summary>Pose les tronçons bout à bout (même taille), sans fondu : les jonctions sont repeintes ensuite.</summary>
    public static RgbaImage Stitch(IReadOnlyList<RgbaImage> sections)
    {
        if (sections.Count == 0) throw new ArgumentException("Aucun tronçon.");
        int w = sections[0].Width, h = sections[0].Height, total = w * sections.Count;
        var px = new byte[total * h * 4];
        for (int k = 0; k < sections.Count; k++)
        {
            var s = sections[k].Width == w && sections[k].Height == h ? sections[k] : ImageScale.Lanczos(sections[k], w, h);
            for (int y = 0; y < h; y++) Buffer.BlockCopy(s.Pixels, y * w * 4, px, (y * total + k * w) * 4, w * 4);
        }
        return new RgbaImage(total, h, px, false);
    }

    /// <summary>
    /// Met la limite mur / sol de chaque tronçon à la même hauteur : FLUX ne la place pas exactement où on le demande
    /// (histoire du 26/12/2026 : de 1 019 à 1 084 px sur 1 400 selon le tronçon, d'où une marche de trottoir à chaque jonction).
    /// La limite est la ligne horizontale la plus marquée près de la hauteur prévue ; tous les tronçons sont étirés
    /// verticalement vers la médiane. Une détection à plus de 12 % de la médiane (autre ligne trouvée) laisse le tronçon tel quel ;
    /// 6 % laissait de vraies marches (entrepôt : 631 et 700 px pour une médiane de 563).
    /// Renvoie la hauteur trouvée pour chaque tronçon.
    /// </summary>
    public static int[] AlignFloor(IList<RgbaImage> sections, double floorLine, double search = 0.12, double maxShift = 0.12)
    {
        var found = sections.Select(s => FloorEdge(s, floorLine, search)).ToArray();
        if (sections.Count < 2) return found;
        int h = sections[0].Height, target = found.OrderBy(v => v).ElementAt(found.Length / 2);
        for (int k = 0; k < sections.Count; k++)
        {
            int y = found[k];
            if (y == target || Math.Abs(y - target) > maxShift * h || sections[k].Height != h) continue;
            sections[k] = StretchRows(sections[k], y, target);
        }
        return found;
    }

    /// <summary>Ligne horizontale la plus marquée (écart moyen de luminosité entre deux lignes) autour de la hauteur prévue.</summary>
    public static int FloorEdge(RgbaImage im, double floorLine, double search)
    {
        int w = im.Width, h = im.Height, f = (int)Math.Round(h * floorLine), r = (int)(h * search);
        int y0 = Math.Max(2, f - r), y1 = Math.Min(h - 3, f + r), x0 = w / 20, x1 = w - w / 20;
        var g = new double[h];
        double L(int x, int y) { int i = (y * w + x) * 4; return 0.3 * im.Pixels[i] + 0.59 * im.Pixels[i + 1] + 0.11 * im.Pixels[i + 2]; }
        for (int y = y0 - 2; y <= y1 + 2; y++)
        {
            double s = 0; int n = 0;
            for (int x = x0; x < x1; x += 2) { s += Math.Abs(L(x, y + 1) - L(x, y)); n++; }
            g[y] = s / Math.Max(1, n);
        }
        int best = f; double bv = -1;
        for (int y = y0; y <= y1; y++)
        {
            double v = (g[y - 2] + g[y - 1] + g[y] + g[y + 1] + g[y + 2]) / 5;
            if (v > bv) { bv = v; best = y; }
        }
        // Affinage sur l'écart brut, puis première ligne sous le bord.
        int top = best;
        for (int y = Math.Max(y0, best - 3); y <= Math.Min(y1, best + 3); y++) if (g[y] > g[top]) top = y;
        return top + 1;
    }

    /// <summary>Étire les lignes : <paramref name="from"/> arrive à <paramref name="to"/>, le haut et le bas restent en place.</summary>
    public static RgbaImage StretchRows(RgbaImage im, int from, int to)
    {
        int w = im.Width, h = im.Height; var px = new byte[im.Pixels.Length];
        for (int y = 0; y < h; y++)
        {
            double src = y <= to ? y * (double)from / Math.Max(1, to) : from + (y - to) * (double)(h - 1 - from) / Math.Max(1, h - 1 - to);
            int a = Math.Clamp((int)Math.Floor(src), 0, h - 1), b = Math.Min(h - 1, a + 1); double t = src - a;
            for (int i = 0; i < w * 4; i++)
                px[y * w * 4 + i] = (byte)Math.Round(im.Pixels[a * w * 4 + i] * (1 - t) + im.Pixels[b * w * 4 + i] * t);
        }
        return new RgbaImage(w, h, px, im.Premultiplied);
    }

    /// <summary>
    /// Accorde les tronçons entre eux avant l'assemblage : moyenne et contraste par canal recalés sur la moyenne de tous les
    /// tronçons, séparément pour le mur et pour le sol (essai : un tronçon au sol bleuté, le suivant rosé).
    /// </summary>
    /// <remarks><paramref name="soften"/> : demi-hauteur (px) du passage progressif entre les deux accords ; 0 laisse une ligne de teinte si la limite est mal placée.</remarks>
    public static void Harmonize(IList<RgbaImage> sections, double floorLine, double amount = 0.8, int soften = 0)
    {
        if (sections.Count < 2) return;
        int h = sections[0].Height, floor = (int)Math.Round(h * floorLine);
        if (soften > 0) { HarmonizeSoft(sections, floor, amount, soften); return; }
        foreach (var (y0, y1) in new[] { (0, floor), (floor, h) })
        {
            var stats = sections.Select(s => Stats(s, y0, y1)).ToList();
            var mean = Enumerable.Range(0, 3).Select(c => stats.Average(s => s.M[c])).ToArray();
            var sd = Enumerable.Range(0, 3).Select(c => stats.Average(s => s.S[c])).ToArray();
            for (int k = 0; k < sections.Count; k++)
            {
                var s = sections[k]; var (m, d) = stats[k];
                for (int y = y0; y < y1; y++)
                    for (int i = y * s.Width * 4; i < (y + 1) * s.Width * 4; i += 4)
                        for (int c = 0; c < 3; c++)
                        {
                            double v = s.Pixels[i + c], to = (v - m[c]) * Math.Clamp(sd[c] / (d[c] + 1e-3), 0.7, 1.4) + mean[c];
                            s.Pixels[i + c] = (byte)Math.Clamp((int)Math.Round(v + (to - v) * amount), 0, 255);
                        }
            }
        }
    }

    static void HarmonizeSoft(IList<RgbaImage> sections, int floor, double amount, int soften)
    {
        int h = sections[0].Height; floor = Math.Clamp(floor, 2, h - 2);
        var parts = new[] { (0, floor), (floor, h) }.Select(z => sections.Select(s => Stats(s, z.Item1, z.Item2)).ToList()).ToArray();
        var mean = parts.Select(p => Enumerable.Range(0, 3).Select(c => p.Average(s => s.M[c])).ToArray()).ToArray();
        var sd = parts.Select(p => Enumerable.Range(0, 3).Select(c => p.Average(s => s.S[c])).ToArray()).ToArray();
        for (int k = 0; k < sections.Count; k++)
        {
            var s = sections[k];
            for (int y = 0; y < h; y++)
            {
                double t = Math.Clamp((y - floor + soften) / (2.0 * soften), 0, 1); t = t * t * (3 - 2 * t);
                for (int i = y * s.Width * 4; i < (y + 1) * s.Width * 4; i += 4)
                    for (int c = 0; c < 3; c++)
                    {
                        double v = s.Pixels[i + c];
                        double To(int z) => (v - parts[z][k].M[c]) * Math.Clamp(sd[z][c] / (parts[z][k].S[c] + 1e-3), 0.7, 1.4) + mean[z][c];
                        s.Pixels[i + c] = (byte)Math.Clamp((int)Math.Round(v + (To(0) * (1 - t) + To(1) * t - v) * amount), 0, 255);
                    }
            }
        }
    }

    static (double[] M, double[] S) Stats(RgbaImage im, int y0, int y1)
    {
        var sum = new double[3]; var sq = new double[3]; long n = 0;
        for (int y = y0; y < y1; y += 2)
            for (int x = 0; x < im.Width; x += 2)
            {
                int i = (y * im.Width + x) * 4;
                for (int c = 0; c < 3; c++) { double v = im.Pixels[i + c]; sum[c] += v; sq[c] += v * v; }
                n++;
            }
        var m = sum.Select(s => s / Math.Max(1, n)).ToArray();
        return (m, sq.Select((s, c) => Math.Sqrt(Math.Max(0, s / Math.Max(1, n) - m[c] * m[c]))).ToArray());
    }

    /// <summary>Abscisses des jonctions dans l'image assemblée.</summary>
    public static IReadOnlyList<int> Joins(int sections, int w) => Enumerable.Range(1, Math.Max(0, sections - 1)).Select(k => k * w).ToList();

    /// <summary>Bord gauche de la fenêtre repeinte autour d'une jonction (gardée dans l'image).</summary>
    public static int WindowX(int join, int total, int window = SeamWindow) => Math.Clamp(join - window / 2, 0, Math.Max(0, total - window));

    /// <summary>
    /// Opacité de la bande repeinte, colonne par colonne dans la fenêtre : 1 au centre (sur <see cref="SeamHalf"/> de chaque
    /// côté de la jonction), 0 au-delà, avec un fondu de <see cref="SeamFeather"/> px.
    /// </summary>
    public static double[] SeamAlpha(int window, int center, int half = SeamHalf, int feather = SeamFeather)
    {
        var a = new double[window];
        for (int x = 0; x < window; x++)
        {
            int d = Math.Abs(x - center);
            a[x] = d <= half ? 1 : d >= half + feather ? 0 : 1 - (d - half) / (double)feather;
        }
        return a;
    }

    /// <summary>Masque envoyé à l'IA (blanc = à repeindre) : la bande et son fondu, un peu élargis.</summary>
    public static RgbaImage SeamMask(int window, int h, int center)
    {
        var a = SeamAlpha(window, center, SeamHalf + 16, SeamFeather);
        var px = new byte[window * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < window; x++)
            {
                int i = (y * window + x) * 4; byte v = (byte)Math.Round(255 * a[x]);
                px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255;
            }
        return new RgbaImage(window, h, px, false);
    }

    /// <summary>Découpe la fenêtre d'une jonction dans l'image assemblée.</summary>
    public static RgbaImage Window(RgbaImage map, int x0, int window = SeamWindow)
    {
        int w = Math.Min(window, map.Width - x0), h = map.Height;
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) Buffer.BlockCopy(map.Pixels, (y * map.Width + x0) * 4, px, y * w * 4, w * 4);
        return new RgbaImage(w, h, px, map.Premultiplied);
    }

    /// <summary>
    /// <paramref name="shift"/> : distance de la recopie, en largeurs de bande ; un second tirage en prend une autre, car l'IA
    /// locale rend la même image pour la même esquisse quelle que soit la graine (essai : visibilité identique au centième).
    /// Esquisse envoyée pour une jonction : la fenêtre, avec la bande à repeindre fortement floutée. Sans ce flou, l'IA
    /// recopie la coupure telle quelle (essai : bande quasi inchangée) ; floutée, elle invente un élément de transition
    /// (angle de mur, gouttière) et prolonge le sol sans rupture.
    /// </summary>
    public static RgbaImage SeamInit(RgbaImage window, int center, int radius = 5, int passes = 2, double shift = 1.0)
    {
        int w = window.Width, h = window.Height, x0 = Math.Max(0, center - SeamHalf - 16 - SeamFeather), x1 = Math.Min(w, center + SeamHalf + 16 + SeamFeather);
        var src = window.Pixels; var buf = (byte[])src.Clone();
        // Dans la bande : le décor de chaque côté recopié par translation vers le milieu (un miroir dessinait des « V » dans les
        // lignes du sol), en fondu enchaîné. Avec un simple dégradé
        // entre les deux bords, l'IA peignait souvent un grand pan de mur uni (essai : entrepôt, 2 jonctions sur 3) ; avec les
        // étagères, vitrines ou carreaux prolongés, elle les continue. Le flou qui suit efface la coupure du miroir.
        int l = Math.Max(0, center - SeamHalf - 16), r = Math.Min(w - 1, center + SeamHalf + 16);
        for (int y = 0; y < h; y++)
            for (int x = l; x <= r; x++)
            {
                double t = (x - l) / (double)Math.Max(1, r - l); int i = (y * w + x) * 4;
                int span = (int)Math.Round((r - l + 1) * shift), xl = Math.Max(0, x - span), xr = Math.Min(w - 1, x + span);
                double k = Math.Clamp((t - 0.3) / 0.4, 0, 1);
                int a0 = (y * w + xl) * 4, a1 = (y * w + xr) * 4;
                for (int c = 0; c < 3; c++) buf[i + c] = (byte)Math.Round(src[a0 + c] * (1 - k) + src[a1 + c] * k);
            }
        for (int p = 0; p < passes; p++) buf = Box(buf, w, h, radius);
        var px = (byte[])src.Clone();
        var a = SeamAlpha(w, center, SeamHalf + 16, SeamFeather);
        for (int y = 0; y < h; y++)
            for (int x = x0; x < x1; x++)
            {
                int i = (y * w + x) * 4;
                for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Round(src[i + c] * (1 - a[x]) + buf[i + c] * a[x]);
            }
        return new RgbaImage(w, h, px, window.Premultiplied);
    }

    static byte[] Box(byte[] s, int w, int h, int r)
    {
        var t = new byte[s.Length]; var d = new byte[s.Length];
        for (int y = 0; y < h; y++)
            for (int c = 0; c < 3; c++)
            {
                int acc = 0, n = 0;
                for (int x = -r; x < w; x++)
                {
                    if (x + r < w) { acc += s[(y * w + x + r) * 4 + c]; n++; }
                    if (x - r - 1 >= 0) { acc -= s[(y * w + x - r - 1) * 4 + c]; n--; }
                    if (x >= 0) t[(y * w + x) * 4 + c] = (byte)(acc / n);
                }
            }
        for (int x = 0; x < w; x++)
            for (int c = 0; c < 3; c++)
            {
                int acc = 0, n = 0;
                for (int y = -r; y < h; y++)
                {
                    if (y + r < h) { acc += t[((y + r) * w + x) * 4 + c]; n++; }
                    if (y - r - 1 >= 0) { acc -= t[((y - r - 1) * w + x) * 4 + c]; n--; }
                    if (y >= 0) { d[(y * w + x) * 4 + c] = (byte)(acc / n); d[(y * w + x) * 4 + 3] = 255; }
                }
            }
        return d;
    }

    /// <summary>Recolle dans l'image la bande repeinte d'une jonction (seulement la bande, avec son fondu).</summary>
    public static void PasteSeam(RgbaImage map, int x0, RgbaImage patch, int center)
    {
        var p = patch.Width == Math.Min(SeamWindow, map.Width - x0) && patch.Height == map.Height ? patch : ImageScale.Lanczos(patch, Math.Min(SeamWindow, map.Width - x0), map.Height);
        var a = SeamAlpha(p.Width, center);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < p.Width; x++)
            {
                if (a[x] <= 0) continue;
                int s = (y * p.Width + x) * 4, d = (y * map.Width + x0 + x) * 4;
                for (int c = 0; c < 3; c++) map.Pixels[d + c] = (byte)Math.Round(map.Pixels[d + c] * (1 - a[x]) + p.Pixels[s + c] * a[x]);
            }
    }

    /// <summary>
    /// Accorde la bande repeinte à ses deux voisins, par tranches de lignes : sa lumière moyenne et son contraste passent
    /// progressivement de ceux du décor à gauche à ceux du décor à droite. Sans cela l'IA rendait souvent un carrelage
    /// ou un mur plus clair que de chaque côté, et la bande se voyait comme une colonne (vu en jeu sur le métro, 0.3.2).
    /// <paramref name="window"/> = la fenêtre d'origine (avant repeinte), <paramref name="patch"/> = la réponse de l'IA.
    /// </summary>
    public static void MatchBand(RgbaImage window, RgbaImage patch, int center, int rowsPerSlice = 40)
    {
        int w = Math.Min(window.Width, patch.Width), h = Math.Min(window.Height, patch.Height);
        int l = Math.Max(0, center - SeamHalf - SeamFeather), r = Math.Min(w - 1, center + SeamHalf + SeamFeather);
        int refW = 120, rl0 = Math.Max(0, l - refW), rr1 = Math.Min(w, r + 1 + refW);
        if (l - rl0 < 16 || rr1 - (r + 1) < 16) return;
        int slices = Math.Max(1, h / rowsPerSlice);
        var gain = new double[slices, 2, 3]; var off = new double[slices, 2, 3];
        for (int s = 0; s < slices; s++)
        {
            int y0 = s * h / slices, y1 = (s + 1) * h / slices;
            var (ml, sl) = Stats(window, rl0, l, y0, y1);       // décor d'origine à gauche
            var (mr, sr) = Stats(window, r + 1, rr1, y0, y1);   // et à droite
            var (pl, ql) = Stats(patch, l, l + 60, y0, y1);     // bord gauche de la bande repeinte
            var (pr, qr) = Stats(patch, r - 59, r + 1, y0, y1); // bord droit
            for (int c = 0; c < 3; c++)
            {
                gain[s, 0, c] = Math.Clamp(sl[c] / Math.Max(4, ql[c]), 0.8, 1.25); off[s, 0, c] = ml[c] - pl[c] * gain[s, 0, c];
                gain[s, 1, c] = Math.Clamp(sr[c] / Math.Max(4, qr[c]), 0.8, 1.25); off[s, 1, c] = mr[c] - pr[c] * gain[s, 1, c];
            }
        }
        for (int y = 0; y < h; y++)
        {
            // Interpolation douce entre tranches, pour ne pas créer de bandes horizontales.
            double fs = (y + 0.5) * slices / h - 0.5; int s0 = Math.Clamp((int)Math.Floor(fs), 0, slices - 1), s1 = Math.Min(slices - 1, s0 + 1);
            double u = Math.Clamp(fs - s0, 0, 1);
            for (int x = l; x <= r; x++)
            {
                double t = (x - l) / (double)Math.Max(1, r - l); int i = (y * patch.Width + x) * 4;
                for (int c = 0; c < 3; c++)
                {
                    double g = Lerp(Lerp(gain[s0, 0, c], gain[s1, 0, c], u), Lerp(gain[s0, 1, c], gain[s1, 1, c], u), t);
                    double o = Lerp(Lerp(off[s0, 0, c], off[s1, 0, c], u), Lerp(off[s0, 1, c], off[s1, 1, c], u), t);
                    patch.Pixels[i + c] = (byte)Math.Clamp(Math.Round(patch.Pixels[i + c] * g + o), 0, 255);
                }
            }
        }
    }

    static double Lerp(double a, double b, double t) => a + (b - a) * t;

    static (double[] Mean, double[] Std) Stats(RgbaImage im, int x0, int x1, int y0, int y1)
    {
        var sum = new double[3]; var sq = new double[3]; long n = 0;
        for (int y = y0; y < y1; y += 2)
            for (int x = Math.Max(0, x0); x < Math.Min(im.Width, x1); x += 2)
            {
                int i = (y * im.Width + x) * 4;
                for (int c = 0; c < 3; c++) { double v = im.Pixels[i + c]; sum[c] += v; sq[c] += v * v; }
                n++;
            }
        var m = sum.Select(v => v / Math.Max(1, n)).ToArray();
        return (m, sq.Select((v, c) => Math.Sqrt(Math.Max(0, v / Math.Max(1, n) - m[c] * m[c]))).ToArray());
    }

    /// <summary>
    /// Visibilité d'une jonction repeinte (1 ≈ invisible) : la plus forte cassure verticale aux bords et au milieu de la
    /// bande, rapportée aux cassures ordinaires du décor voisin ; doublée si la bande est bien plus unie que ses voisins
    /// (« pan de mur nu »). Au-delà de <see cref="SeamRetryAbove"/>, la jonction est repeinte avec un autre tirage.
    /// </summary>
    public static double SeamVisibility(RgbaImage map, int join)
    {
        int h = map.Height, lo = SeamHalf + SeamFeather;
        // Écart de couleur entre les 32 colonnes à gauche et les 32 à droite de x : sur 32 px, un changement de teinte doux
        // mais visible (bande plus claire, teintée) compte autant qu'une coupure franche (essais sur le métro).
        double Step(int x)
        {
            const int K = 32;
            if (x < K || x + K >= map.Width) return 0;
            double acc = 0; int n = 0;
            for (int y = 0; y < h; y += 2)
            {
                for (int c = 0; c < 3; c++)
                {
                    double a = 0, b = 0;
                    for (int k = 1; k <= K; k++) { a += map.Pixels[(y * map.Width + x - k) * 4 + c]; b += map.Pixels[(y * map.Width + x + k - 1) * 4 + c]; }
                    acc += Math.Abs(a - b) / K;
                }
                n++;
            }
            return acc / Math.Max(1, n * 3);
        }
        double edges = 0;
        for (int dx = -lo - 20; dx <= lo + 20; dx += 20) edges = Math.Max(edges, Step(join + dx));
        var baseline = new[] { -700, -600, -500, 500, 600, 700 }.Select(dx => Step(join + dx)).Where(v => v > 0).DefaultIfEmpty(1).Average();
        double score = edges / Math.Max(1, baseline);
        // Pan uni : bien moins de détails (traits, arêtes) dans la bande que de part et d'autre, sur le mur (haut de l'image).
        int wallY = (int)(h * 0.55);
        double band = Detail(map, join - SeamHalf, join + SeamHalf, wallY), side = (Detail(map, join - lo - 300, join - lo, wallY) + Detail(map, join + lo, join + lo + 300, wallY)) / 2;
        if (side > 2 && band < side * 0.6) score = Math.Max(score, 2 * side / Math.Max(0.5, band));
        return score;
    }

    /// <summary>Quantité de détails : écart moyen entre pixels voisins (horizontal et vertical), sur les lignes 0 à <paramref name="y1"/>.</summary>
    static double Detail(RgbaImage im, int x0, int x1, int y1)
    {
        x0 = Math.Max(0, x0); x1 = Math.Min(im.Width - 2, x1); double acc = 0; long n = 0;
        for (int y = 0; y < Math.Min(im.Height - 2, y1); y += 2)
            for (int x = x0; x < x1; x += 2)
            {
                int i = (y * im.Width + x) * 4, j = i + 8, k = i + im.Width * 8;
                acc += Math.Abs(im.Pixels[i + 1] - im.Pixels[j + 1]) + Math.Abs(im.Pixels[i + 1] - im.Pixels[k + 1]);
                n++;
            }
        return acc / Math.Max(1, n);
    }

    /// <summary>Visibilité au-delà de laquelle une jonction repeinte est refaite avec un autre tirage (une fois au plus).</summary>
    public const double SeamRetryAbove = 2.3;

    /// <summary>Si une jonction n'a pas pu être repeinte : simple fondu enchaîné sur la bande, pour éviter la coupure nette.</summary>
    public static void CrossFade(RgbaImage map, int join, int half = 48)
    {
        int x0 = Math.Max(0, join - half), x1 = Math.Min(map.Width - 1, join + half);
        for (int y = 0; y < map.Height; y++)
        {
            int l = (y * map.Width + x0) * 4, r = (y * map.Width + x1) * 4;
            for (int x = x0; x <= x1; x++)
            {
                double t = (x - x0) / (double)Math.Max(1, x1 - x0); int d = (y * map.Width + x) * 4;
                double k = 0.5 - Math.Abs(t - 0.5);   // effet maximal au milieu de la bande
                for (int c = 0; c < 3; c++) map.Pixels[d + c] = (byte)Math.Round(map.Pixels[d + c] * (1 - k) + (map.Pixels[l + c] * (1 - t) + map.Pixels[r + c] * t) * k);
            }
        }
    }
}
