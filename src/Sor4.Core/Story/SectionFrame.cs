using System.Text.RegularExpressions;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>
/// Raccords d'une carte peinte par une IA qui suit une image de référence mais ne repeint pas une zone masquée (Cloudflare).
/// Les brouillons (ou les images d'une carte existante) sont posés bout à bout ; à chaque raccord, les lignes du sol glissent d'une hauteur
/// à l'autre et un pilier couvre la rencontre des deux murs. Des fenêtres qui se chevauchent sur chaque pilier sont ensuite repeintes d'après
/// ce montage, puis cousues le long du trait le moins visible.
/// Essais du 28/12/2026 écartés : centre effacé (pans gris), bord en miroir (taches symétriques), pan de mur commun (nouvelles coupures à ses bords).
/// </summary>
public static class SectionFrame
{
    /// <summary>Demi-chevauchement de deux fenêtres voisines, demi-pilier, et demi-bande où les lignes du sol glissent (px de la carte).</summary>
    public const int Overlap = 170, PillarHalf = 105, FloorSlide = 260;
    /// <summary>Demi-pilier sur une carte déjà peinte : il couvre aussi l'ancienne bande de raccord, qui laissait une vitrine coupée à côté (essai du 28/12/2026).</summary>
    public const int OldPillarHalf = 190;

    /// <summary>Taille d'un brouillon : un mégapixel (le minimum facturé), aux proportions du tronçon qu'il deviendra.</summary>
    public static (int W, int H) DraftSize(int sectionPx) => Sized(sectionPx, Levels.MapImage.StandardHeight, 1024 * 1024, 1920);

    /// <summary>Taille demandée pour une fenêtre à repeindre : le plus large permis, à ses proportions (environ deux mégapixels).</summary>
    public static (int W, int H) WindowSize(int w, int h) => Sized(w, h, 1920 * 1200, 1920);

    /// <summary>Taille multiple de 16, aux proportions données, sans dépasser cette surface ni ce côté.</summary>
    public static (int W, int H) Sized(int w, int h, double area, int maxSide)
    {
        double k = Math.Min(Math.Sqrt(area / ((double)w * h)), maxSide / (double)Math.Max(w, h));
        return (Math.Max(256, (int)(w * k / 16) * 16), Math.Max(256, (int)(h * k / 16) * 16));
    }

    const RegexOptions Rx = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    const string VehicleWords = @"\b(voiture|camionnette|camion|fourgon|moto|bus|taxi|véhicule)s?\b";

    /// <summary>
    /// Sépare les véhicules du lieu : cités dans la description commune, ils étaient peints partout, y compris coupés par le bord.
    /// Renvoie le lieu sans eux, et le véhicule à poser entier au centre de certains tronçons (null s'il n'y en a pas).
    /// </summary>
    public static (string Scene, string? Vehicle) SplitVehicles(string scene)
    {
        var parts = scene.Split(',');
        string? found = null; var kept = new List<string> { parts[0] };
        foreach (var p in parts.Skip(1))
        {
            var m = Regex.Match(p, VehicleWords, Rx);
            if (m.Success) found ??= m.Groups[1].Value.ToLowerInvariant(); else kept.Add(p);
        }
        return (string.Join(",", kept).Trim(), found);
    }

    const string Borders =
        " Tout le mur est une seule façade continue, plate, vue de face, sans angle, sans ruelle, sans cour ni recul. Le mur monte jusqu'en haut de l'image. " +
        "À l'extrême gauche et à l'extrême droite de l'image : seulement un pan de mur simple, de la matière du lieu, avec un montant vertical, et le sol vide devant. " +
        "Les objets sont entiers et groupés au centre de l'image. La limite entre le mur et le sol est une ligne horizontale droite d'un bord à l'autre.";

    /// <summary>
    /// Rue avec trottoir et chaussée ? Jugé sur le début de la description. Partout ailleurs, un seul sol : le croquis de rue
    /// mettait une bordure et une chaussée dans une discothèque (31/12/2026).
    /// </summary>
    public static bool IsStreet(string scene) => Regex.IsMatch(scene.Split(',')[0], @"\b(rue|ruelle|boulevard|avenue|trottoir|route|carrefour|faubourg|parking)s?\b", Rx);

    /// <summary>
    /// Lieu à ciel ouvert, hors rue ? « Richement meublé » remplissait les toits et le quai du métro de bibliothèques (31/12/2026) :
    /// dehors, le fond est un décor extérieur ; dedans, seulement ce que la description cite.
    /// </summary>
    public static bool IsOutdoor(string scene) => !IsStreet(scene) && !Regex.IsMatch(scene, @"\b(souterraine?|station|métro|gare|intérieur)s?\b", Rx) &&
        Regex.IsMatch(scene, @"\b(plein air|ciel ouvert|toits?|toitures?|docks?|quais?|ports?|fleuve|rivière|plage|jungle|forêt|jardins?|parcs?|ponts?|chantiers?|ruines|désert|cimetière)\b", Rx);

    const string Outside =
        "L'image 0 est un croquis de mise en page : garde exactement ses proportions. Zone du haut : le décor extérieur de ce lieu, à ciel ouvert, vu de face, aligné sur toute la largeur jusqu'à la ligne, avec le ciel au-dessus. " + OneFloor;

    const string LayoutOneFloor =
        "L'image 0 est un croquis de mise en page : garde exactement ses proportions. Zone du haut : un mur plat du lieu, vu de face, fermé sur toute la largeur, sans passage qui s'enfonce, garni des éléments cités dans la description et des équipements propres à ce type de lieu, qui le rendent reconnaissable au premier regard, peint en détail du haut de l'image jusqu'à la ligne. " + OneFloor;

    const string OneFloor =
        "Zone du bas : un seul sol plat, vide, de la matière propre à ce lieu, identique jusqu'au bas de l'image, sans trottoir, sans bordure, sans marche ni chaussée. Remplace chaque aplat par une peinture détaillée. ";

    static string Ground(string scene) => IsStreet(scene) ? "Le trottoir et le sol passent" : "Le sol, d'un seul niveau jusqu'au bas de l'image, sans trottoir ni bordure, passe";

    const string Layout =
        "L'image 0 est un croquis de mise en page : garde exactement ses proportions. Zone du haut : une façade ou un mur plat, vu de face, fermé sur toute la largeur, sans rue ni passage qui s'enfonce, peint en détail du haut de l'image jusqu'à la ligne. " +
        "Zone du milieu : le trottoir ou le sol, vide. Zone du bas : la chaussée ou le bord du sol, vide. Remplace chaque aplat par une peinture détaillée. ";

    /// <summary>
    /// Croquis donné avec chaque brouillon : mur, sol, bord du sol. Sans lui, l'IA de Cloudflare posait le pied des murs vers 80 à 87 % de la hauteur,
    /// alors que les personnages marchent à partir de 70 % (essais du 28/12/2026).
    /// </summary>
    public static RgbaImage Sketch(double floorLine, int w = 504, int h = 368, bool street = true)
    {
        var px = new byte[w * h * 4]; int a = (int)(h * floorLine), b = (int)(h * (floorLine + (1 - floorLine) * 0.6));
        for (int y = 0; y < h; y++)
        {
            var (r, g, bl) = Math.Abs(y - a) < 2 || (street && Math.Abs(y - b) < 2) ? (20, 20, 26) : y < a ? (112, 104, 118) : y < b || !street ? (150, 140, 132) : (62, 62, 76);
            for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; px[i] = (byte)r; px[i + 1] = (byte)g; px[i + 2] = (byte)bl; px[i + 3] = 255; }
        }
        return new RgbaImage(w, h, px, false);
    }

    /// <summary>
    /// Pied du mur d'un brouillon (ligne) : bord franc sur presque toute la largeur, détails au-dessus et sol calme au-dessous.
    /// Cherché seulement près de la hauteur du croquis, sinon un rebord de vitrine peut l'emporter.
    /// </summary>
    public static int WallFoot(RgbaImage im, double floorLine)
    {
        const int k = 4; int w = im.Width, h = im.Height, n = w / 8, n0 = n / 20, n1 = n - n0, y0 = (int)(h * (floorLine - 0.03)), y1 = (int)(h * Math.Min(0.92, floorLine + 0.13)), z = Math.Max(1, h / 10);
        double L(int x, int y) { int i = (y * w + x) * 4; return 0.3 * im.Pixels[i] + 0.59 * im.Pixels[i + 1] + 0.11 * im.Pixels[i + 2]; }
        var sum = new double[h + 1, n]; var act = new double[h + 1];
        for (int y = 0; y < h; y++)
        {
            double s = 0; for (int x = 1; x < w; x++) s += Math.Abs(L(x, y) - L(x - 1, y));
            act[y + 1] = act[y] + s / (w - 1);
            for (int b = 0; b < n; b++) { double v = 0; for (int i = 0; i < 8; i++) v += L(b * 8 + i, y); sum[y + 1, b] = sum[y, b] + v / 8; }
        }
        int best = (int)(h * floorLine); double bv = 0; var row = new double[n1 - n0];
        for (int y = y0; y < y1; y++)
        {
            for (int b = n0; b < n1; b++)
            {
                double m = 0;
                for (int q = Math.Max(k, y - 5); q <= Math.Min(h - k, y + 5); q++) m = Math.Max(m, Math.Abs(sum[q + k, b] - 2 * sum[q, b] + sum[q - k, b]) / k);
                row[b - n0] = m;
            }
            double cover = row.Count(v => v > 7) / (double)row.Length, med = row.OrderBy(v => v).ElementAt(row.Length / 2);
            int d = Math.Clamp(h - y - 6, 1, z); double up = (act[y] - act[Math.Max(0, y - z)]) / z, down = (act[Math.Min(h, y + 6 + d)] - act[Math.Min(h, y + 6)]) / d;
            double score = cover * Math.Min(med, 30) * Math.Clamp(Math.Log((up + 1) / (down + 1)) + 0.35, 0.05, 1.5);
            if (score > bv) { bv = score; best = y; }
        }
        return best;
    }

    /// <summary>Demande du brouillon d'un tronçon : le lieu, des bords simples, et ce qui distingue ce tronçon.</summary>
    public static string DraftPrompt(string scene, int part, string? style, long seed)
    {
        var (place, vehicle) = SplitVehicles(scene);
        bool street = IsStreet(scene), outdoor = IsOutdoor(scene); var list = street ? SectionMap.Focus : PlaceFocus;
        string focus = list[(int)((part + seed % list.Length) % list.Length)];
        return (street ? Layout : outdoor ? Outside : LayoutOneFloor) + StoryGenerator.ImagePrompt(place, 0, 1, style) + (outdoor ? OutsideBorders : Borders) + " " + focus +
               (vehicle != null && part % 3 == 1 ? $" Au centre, devant le mur : un seul véhicule ({vehicle}) garé, entier, vu de profil." : "");
    }

    const string OutsideBorders =
        " Aucune pièce, aucun plafond. À l'extrême gauche et à l'extrême droite de l'image : un élément simple et vertical du lieu, et le sol vide devant. " +
        "Les objets sont entiers et groupés au centre de l'image. La limite entre le décor et le sol est une ligne horizontale droite d'un bord à l'autre.";

    /// <summary>Ce qui distingue chaque tronçon hors des rues : jamais de « mobilier » ni d'« étagères », que l'IA dessinait partout.</summary>
    static readonly string[] PlaceFocus =
    {
        "Au centre : l'élément le plus typique cité dans la description, en grand, bien éclairé.",
        "Au centre : une vue large du lieu, avec plusieurs éléments cités dans la description.",
        "Au centre : des objets propres à ce lieu, groupés contre le fond.",
        "Au centre : une partie plus sombre et technique du lieu, avec canalisations, grilles ou câbles.",
        "Au centre : un autre élément cité dans la description, sous une lumière forte et colorée.",
        "Au centre : les matières et les détails propres à ce lieu, usés, avec des lampes.",
    };

    static readonly string[] Pillars = { "en pierre usée", "en béton fissuré", "en briques sombres", "en pierre de taille" };

    /// <summary>Demande de la version en grand d'une fenêtre du montage.</summary>
    public static string FinalPrompt(string scene, string? style) =>
        "Redessine l'image 0 à l'identique, plus nette et plus détaillée : même cadrage, mêmes objets aux mêmes places, même hauteur du sol, mêmes couleurs et même lumière. " +
        "Chaque large bande verticale unie est un pilier en pierre ou en béton, usé et détaillé, posé contre la façade du sol jusqu'en haut de l'image. " +
        Ground(scene) + " devant les piliers sans aucune coupure ; là où le sol est lisse, peins le même sol usé que sur les côtés, sans motif symétrique. " + StoryGenerator.ImagePrompt(SplitVehicles(scene).Scene, 0, 1, style);

    /// <summary>Début du sol commun sous la limite du mur (px) : le pied des objets posés contre la façade reste celui de leur image.</summary>
    public const int CommonFloorBelow = 50;

    /// <summary>
    /// Un seul sol sur toute la carte neuve : celui du tronçon dont les lignes sont les plus horizontales, répété avec un fondu.
    /// Sa période diffère de celle des tronçons : aucun bord de trottoir ne change de hauteur ni ne s'arrête à un raccord.
    /// </summary>
    public static RgbaImage CommonFloor(RgbaImage map, int sectionPx, int floorY)
    {
        int w = map.Width, h = map.Height, top = Math.Clamp(floorY + CommonFloorBelow, 0, h), n = w / sectionPx;
        if (n < 2 || top >= h) return map;
        int margin = sectionPx / 20, fade = sectionPx / 6, len = sectionPx - 2 * margin, period = len - fade, best = 0; double bv = double.MaxValue;
        for (int k = 0; k < n; k++)
        {
            double v = 0; int x0 = k * sectionPx + margin;
            for (int y = top; y < h; y += 2)
            {
                var a = Mean(map, x0, x0 + fade, y, y + 1); var b = Mean(map, x0 + len - fade, x0 + len, y, y + 1);
                for (int c = 0; c < 3; c++) v += Math.Abs(a[c] - b[c]);
            }
            if (v < bv) { bv = v; best = x0; }
        }
        var o = new RgbaImage(w, h, (byte[])map.Pixels.Clone(), map.Premultiplied);
        for (int y = top; y < h; y++)
        {
            double q = Math.Min(1, (y - top + 1) / 24.0);
            for (int x = 0; x < w; x++)
            {
                int i = x % period; double m = i < fade ? (i + 0.5) / fade : 1; m = m * m * (3 - 2 * m);
                for (int c = 0; c < 3; c++)
                {
                    double v = map.Pixels[(y * w + best + i) * 4 + c];
                    if (m < 1) v = v * m + map.Pixels[(y * w + best + period + i) * 4 + c] * (1 - m);
                    int d = (y * w + x) * 4 + c; o.Pixels[d] = (byte)Math.Round(o.Pixels[d] * (1 - q) + v * q);
                }
            }
        }
        return o;
    }

    /// <summary>Prépare un raccord : lignes du sol qui glissent d'un côté à l'autre, et pilier devant la rencontre des murs. Le mur voisin reste intact.</summary>
    public static RgbaImage Bridge(RgbaImage im, int join, int floorY, bool slide = true, int half = PillarHalf)
    {
        int w = im.Width, h = im.Height, x0 = Math.Max(0, join - FloorSlide - 200), x1 = Math.Min(w, join + FloorSlide + 200);
        var part = MapRetouch.Crop(im, new PxZone(x0, 0, x1 - x0, h));
        var slid = MapRetouch.SeamSketch(part, join - x0, FloorSlide, soft: FloorSlide - 20);
        var o = new RgbaImage(w, h, (byte[])im.Pixels.Clone(), im.Premultiplied);
        int foot = Math.Clamp(floorY + 6, 1, h);
        var tone = Mean(im, Math.Max(0, join - FloorSlide), Math.Min(w, join + FloorSlide), 0, Math.Max(2, floorY));
        for (int y = 0; y < h; y++)
        {
            // Le sol prolongé apparaît sous la limite du mur, et plus bas loin du pilier : les roues des voitures restent entières.
            if (slide && y > floorY - 10)
                for (int x = 0; x < slid.Width; x++)
                {
                    double a = Math.Clamp((y - floorY + 10 - Math.Clamp((Math.Abs(x0 + x - join) - half) * 1.2, 0, 90)) / 20.0, 0, 1);
                    if (a > 0) for (int c = 0; c < 3; c++) { int d = (y * w + x0 + x) * 4 + c; o.Pixels[d] = (byte)Math.Round(o.Pixels[d] * (1 - a) + slid.Pixels[(y * slid.Width + x) * 4 + c] * a); }
                }
            if (y >= foot) continue;
            for (int k = -half; k <= half; k++)
            {
                int x = join + k; if (x < 0 || x >= w) continue;
                int e = half - Math.Abs(k);
                double light = e < 5 ? 0.35 : e < 26 ? 0.8 : e < 30 ? 0.55 : 1.05 - 0.12 * k / half;   // contour, chanfrein, face
                for (int c = 0; c < 3; c++) o.Pixels[(y * w + x) * 4 + c] = (byte)Math.Clamp(tone[c] * light, 0, 255);
            }
        }
        return o;
    }

    /// <summary>Fenêtres à repeindre : un tronçon et ses chevauchements, sans sortir de la carte, toutes de la même largeur.</summary>
    public static IReadOnlyList<PxZone> Windows(int width, int height, int sectionPx)
    {
        int n = Math.Max(1, (int)Math.Ceiling(width / (double)sectionPx - 0.05)), w = Math.Min(width, sectionPx + 2 * Overlap);
        return Enumerable.Range(0, n).Select(k => new PxZone(Math.Clamp(k * sectionPx - Overlap, 0, width - w), 0, w, height)).ToList();
    }

    /// <summary>Coud les fenêtres repeintes : teinte recalée sur le montage, puis coupe la moins visible dans chaque chevauchement.</summary>
    public static RgbaImage Sew(RgbaImage guide, IReadOnlyList<PxZone> windows, IReadOnlyList<RgbaImage> painted, int sectionPx)
    {
        int w = guide.Width, h = guide.Height; var px = (byte[])guide.Pixels.Clone();
        var shift = windows.Select((z, k) =>
        {
            var a = Mean(guide, z.X, z.X + z.W, 0, h); var b = Mean(painted[k], 0, z.W, 0, h);
            return a.Zip(b, (p, q) => Math.Clamp(p - q, -25, 25)).ToArray();
        }).ToList();
        double At(int k, int x, int y, int c) => painted[k].Pixels[(y * windows[k].W + x - windows[k].X) * 4 + c] + shift[k][c];
        // Ligne à cheval sur deux lignes de pixels, quand les hauteurs sont recalées.
        double AtY(int k, int x, double y, int c)
        {
            y = Math.Clamp(y, 0, h - 1); int y0 = (int)y; double f = y - y0;
            return f < 1e-6 ? At(k, x, y0, c) : At(k, x, y0, c) * (1 - f) + At(k, x, Math.Min(h - 1, y0 + 1), c) * f;
        }
        // Coupe k : entre la fenêtre k et la suivante, dans [début, début + 2 x chevauchement[.
        var from = new int[windows.Count - 1]; var cuts = new int[windows.Count - 1][]; var light = new double[windows.Count - 1][]; var drop = new double[windows.Count - 1][];
        for (int k = 0; k < cuts.Length; k++)
        {
            int n = 2 * Overlap; from[k] = Math.Clamp((k + 1) * sectionPx - Overlap, windows[k + 1].X, windows[k].X + windows[k].W - n);
            var a = new double[n * h * 3]; var b = new double[n * h * 3];
            for (int y = 0; y < h; y++) for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) { a[(y * n + i) * 3 + c] = At(k, from[k] + i, y, c); b[(y * n + i) * 3 + c] = At(k + 1, from[k] + i, y, c); }
            // L'IA ne repeint pas le trottoir exactement à la même hauteur des deux côtés : ses lignes glissent de l'une à l'autre.
            drop[k] = RowShift(a, b, n, h);
            if (drop[k].Any(v => v != 0))
                for (int y = 0; y < h; y++) for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) { double d = drop[k][y], s = Ramp(i, n); a[(y * n + i) * 3 + c] = AtY(k, from[k] + i, y - d * s, c); b[(y * n + i) * 3 + c] = AtY(k + 1, from[k] + i, y + d * (1 - s), c); }
            // La lumière passe d'une fenêtre à l'autre sur tout le chevauchement ; seuls les détails sont coupés net.
            light[k] = RowGap(a, b, n, h);
            for (int y = 0; y < h; y++) for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) { double g = light[k][y * 3 + c], s = Ramp(i, n); a[(y * n + i) * 3 + c] += g * s; b[(y * n + i) * 3 + c] -= g * (1 - s); }
            cuts[k] = MapRetouch.Cut(a, b, n, h);
        }
        for (int y = 0; y < h; y++)
        {
            int k = 0;
            for (int x = 0; x < w; x++)
            {
                while (k < cuts.Length && x >= from[k] + 2 * Overlap) k++;
                bool over = k < cuts.Length && x >= from[k];
                double m = over ? Math.Clamp((x - from[k] - cuts[k][y]) / 14.0 + 0.5, 0, 1) : 0;
                for (int c = 0; c < 3; c++)
                {
                    double v;
                    if (!over) v = At(k, x, y, c);
                    else
                    {
                        double g = light[k][y * 3 + c], d = drop[k][y], s = Ramp(x - from[k], 2 * Overlap); v = AtY(k, x, y - d * s, c) + g * s;
                        if (m > 0) v = v * (1 - m) + (AtY(k + 1, x, y + d * (1 - s), c) - g * (1 - s)) * m;
                    }
                    px[(y * w + x) * 4 + c] = (byte)Math.Clamp(Math.Round(v), 0, 255);
                }
            }
        }
        return new RgbaImage(w, h, px, guide.Premultiplied);
    }

    static double[] Mean(RgbaImage im, int x0, int x1, int y0, int y1)
    {
        var m = new double[3]; long n = 0;
        for (int y = y0; y < y1; y += 2) for (int x = x0; x < x1; x += 2) { for (int c = 0; c < 3; c++) m[c] += im.Pixels[(y * im.Width + x) * 4 + c]; n++; }
        for (int c = 0; c < 3; c++) m[c] /= Math.Max(1, n);
        return m;
    }

    static double Ramp(int i, int n) { double t = (i + 0.5) / n; return t * t * (3 - 2 * t); }

    /// <summary>
    /// Décalage vertical de b par rapport à a, à chaque hauteur : comparaison des contours horizontaux par bandes de 120 lignes, 24 px au plus.
    /// Une bande sans ligne nette, ou qui n'y gagne presque rien, prend le décalage de ses voisines.
    /// </summary>
    static double[] RowShift(double[] a, double[] b, int n, int h)
    {
        const int max = 24, half = 60, step = 40; var o = new double[h];
        if (h < 2 * (half + max)) return o;
        double[] Edges(double[] s)
        {
            var m = new double[h]; for (int y = 0; y < h; y++) for (int i = 0; i < n * 3; i++) m[y] += s[y * n * 3 + i] / (n * 3);
            var e = new double[h]; for (int y = 2; y < h - 2; y++) e[y] = m[y + 2] + m[y + 1] - m[y - 1] - m[y - 2];
            return e;
        }
        var ea = Edges(a); var eb = Edges(b); var spots = new List<(int Y, double D)>();
        for (int y = half + max; y < h - half - max / 2; y += step)
        {
            double Cost(int d) { double s = 0; int q = 0; for (int j = y - half; j < y + half; j++) { int t = j + d; if (j < 0 || j >= h || t < 0 || t >= h) continue; s += Math.Abs(ea[j] - eb[t]); q++; } return s / Math.Max(1, q); }
            double strong = 0; for (int j = y - half; j < Math.Min(h, y + half); j++) strong = Math.Max(strong, Math.Abs(ea[j]));
            if (strong < 12) continue;
            int best = 0; double zero = Cost(0), bv = zero;
            for (int d = -max; d <= max; d++) { double v = Cost(d) + 0.01 * Math.Abs(d); if (v < bv) { bv = v; best = d; } }
            if (best == 0 || bv < zero * 0.75) spots.Add((y, best));
        }
        if (spots.All(p => p.D == 0)) return o;
        for (int y = 0; y < h; y++)
        {
            int j = spots.FindIndex(p => p.Y >= y);
            if (j == 0) o[y] = spots[0].D; else if (j < 0) o[y] = spots[^1].D;
            else { double t = (y - spots[j - 1].Y) / (double)(spots[j].Y - spots[j - 1].Y); o[y] = spots[j - 1].D * (1 - t) + spots[j].D * t; }
        }
        return o;
    }

    /// <summary>Écart moyen de teinte (b - a) à chaque hauteur du chevauchement, lissé sur 81 lignes.</summary>
    static double[] RowGap(double[] a, double[] b, int n, int h)
    {
        var raw = new double[h * 3]; var o = new double[h * 3];
        for (int y = 0; y < h; y++) for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) raw[y * 3 + c] += (b[(y * n + i) * 3 + c] - a[(y * n + i) * 3 + c]) / n;
        for (int y = 0; y < h; y++)
        {
            int y0 = Math.Max(0, y - 40), y1 = Math.Min(h - 1, y + 40);
            for (int c = 0; c < 3; c++) { double s = 0; for (int j = y0; j <= y1; j++) s += raw[j * 3 + c]; o[y * 3 + c] = s / (y1 - y0 + 1); }
        }
        return o;
    }

    // ---------- Réparation d'un raccord dans l'éditeur ----------

    /// <summary>Demi-largeur recollée autour du raccord, et fondu vers le décor gardé.</summary>
    public const int RepairHalf = 330, RepairFeather = 90, RepairW = 1920, RepairH = 1408;

    public static PxZone RepairWindow(int join, int width, int height)
    {
        int w = Math.Min(width, (int)Math.Round(height * RepairW / (double)RepairH));
        return new PxZone(Math.Clamp(join - w / 2, 0, width - w), 0, w, height);
    }

    /// <summary>Demande d'une réparation ; un autre pilier à chaque nouvel essai.</summary>
    public static string RepairPrompt(int attempt) =>
        "Redessine l'image 0 à l'identique : toile de fond d'un jeu vidéo d'action en 2D, même cadrage, mêmes objets aux mêmes places, mêmes couleurs, même hauteur du sol. " +
        $"La large bande verticale unie au milieu est un pilier {Pillars[attempt % Pillars.Length]}, détaillé, posé contre la façade du sol jusqu'en haut de l'image. " +
        "Le trottoir et le sol passent devant le pilier sans aucune coupure ; là où le sol est lisse, peins le même sol usé que sur les côtés, sans motif symétrique. Lieu désert. Illustration peinte à la main, contours nets, finition de jeu vidéo.";

    /// <summary>
    /// Décalage (dx, dy) de la réponse par rapport à la fenêtre d'origine, mesuré hors de la zone effacée : l'IA redessine tout et peut glisser de quelques pixels.
    /// </summary>
    public static (int Dx, int Dy) Offset(RgbaImage window, RgbaImage answer, int center, int half, int max = 24)
    {
        int w = window.Width, h = window.Height;
        double Cost(int dx, int dy)
        {
            double s = 0; long n = 0;
            for (int y = max; y < h - max; y += 6)
                for (int x = max; x < w - max; x += 6)
                {
                    int d = Math.Abs(x - center); if (d < half || d > half + 320) continue;
                    s += Math.Abs(window.Pixels[(y * w + x) * 4 + 1] - answer.Pixels[((y + dy) * w + x + dx) * 4 + 1]); n++;
                }
            return n == 0 ? 0 : s / n;
        }
        (int X, int Y) best = (0, 0); double bv = Cost(0, 0);
        foreach (int step in new[] { 6, 2, 1 })
        {
            var from = best; int reach = step == 6 ? max / 6 : 3;
            for (int j = -reach; j <= reach; j++)
                for (int i = -reach; i <= reach; i++)
                {
                    int dx = from.X + i * step, dy = from.Y + j * step;
                    if (Math.Abs(dx) > max || Math.Abs(dy) > max) continue;
                    double v = Cost(dx, dy); if (v < bv) { bv = v; best = (dx, dy); }
                }
        }
        return best;
    }

    /// <summary>Recolle la zone repeinte dans une copie de la carte : réponse recalée, teinte accordée à chaque bord, fondu vers le décor gardé.</summary>
    public static RgbaImage ApplyRepair(RgbaImage map, PxZone win, RgbaImage window, RgbaImage answer, int center, int half)
    {
        int w = win.W, h = win.H, f = RepairFeather; var (dx, dy) = Offset(window, answer, center, half);
        double[] Shift(int x0, int x1)
        {
            x0 = Math.Clamp(x0, 0, w); x1 = Math.Clamp(x1, 0, w);
            if (x1 - x0 < 8) return new double[3];
            var a = Mean(window, x0, x1, 0, h); var b = Mean(answer, x0, x1, 0, h);
            return a.Zip(b, (p, q) => Math.Clamp(p - q, -30, 30)).ToArray();
        }
        var sl = Shift(center - half - f, center - half); var sr = Shift(center + half, center + half + f);
        var px = (byte[])map.Pixels.Clone();
        for (int y = 0; y < h; y++)
            for (int x = Math.Max(0, center - half - f); x < Math.Min(w, center + half + f); x++)
            {
                int d = Math.Abs(x - center); double k = d <= half ? 1 : 1 - (d - half) / (double)f; k = k * k * (3 - 2 * k);
                double t = Math.Clamp((x - center + half) / (double)(2 * half), 0, 1);
                int s = (Math.Clamp(y + dy, 0, h - 1) * w + Math.Clamp(x + dx, 0, w - 1)) * 4, o = ((win.Y + y) * map.Width + win.X + x) * 4;
                for (int c = 0; c < 3; c++) px[o + c] = (byte)Math.Clamp(Math.Round(px[o + c] * (1 - k) + (answer.Pixels[s + c] + sl[c] * (1 - t) + sr[c] * t) * k), 0, 255);
            }
        return new RgbaImage(map.Width, map.Height, px, map.Premultiplied);
    }
}
