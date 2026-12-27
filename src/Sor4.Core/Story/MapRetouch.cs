using System.Text.RegularExpressions;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>Ce que l'utilisateur demande sur une zone de la carte.</summary>
public enum RetouchKind { Remove, Seam, Add, Change }

/// <summary>Rectangle en pixels de l'image (origine en haut à gauche).</summary>
public readonly record struct PxZone(int X, int Y, int W, int H)
{
    public int Right => X + W;
    public int Bottom => Y + H;
}

/// <summary>Retouche proposée : la carte retouchée (l'originale est intacte) et la partie à comparer.</summary>
public sealed record RetouchProposal(RgbaImage Map, PxZone Window);

/// <summary>
/// Retouche d'une zone de la carte d'après une demande écrite (0.3.4) : effacer un défaut, refaire un raccord, ajouter un
/// décor peint ou changer un détail. Seule la zone (et un fondu étroit autour) change ; le reste de l'image est gardé au pixel près.
/// </summary>
public static class MapRetouch
{
    public const int Feather = 40, MinZone = 48, MaxZoneWidth = 1400, Context = 260, MaxSide = 1280, SeamHalfPx = 230;
    /// <summary>Largeur d'un tronçon des cartes peintes avant que le niveau ne la garde (image de 2 048 x 880).</summary>
    public const int DefaultSectionPx = 3258;

    const RegexOptions Rx = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>Devine le type de retouche d'après la demande ; l'utilisateur peut le changer.</summary>
    public static RetouchKind Guess(string request)
    {
        string s = request ?? "";
        if (Regex.IsMatch(s, @"\b(raccord|jonction|jointure|coupure|couture|transition)", Rx)) return RetouchKind.Seam;
        if (Regex.IsMatch(s, @"\b(remplace|transforme|change)", Rx)) return RetouchKind.Change;
        if (Regex.IsMatch(s, @"\b(ajout|rajout|place[rz]?\b|pose[rz]?\b|mets\b|mettre\b|met(s|tez)\b|dessine)", Rx)) return RetouchKind.Add;
        if (Regex.IsMatch(s, @"\b(enl[eè]ve|retire|supprime|efface|personnage|personne\b|silhouette|homme|femme|animal|texte|lettre|mot\b|mots\b|[ée]crit)", Rx)) return RetouchKind.Remove;
        return RetouchKind.Change;
    }

    /// <summary>Numéro du raccord cité dans la demande (« raccord 3 »), ou null.</summary>
    public static int? SeamNumber(string request)
    {
        // « entre l'image 2 et l'image 3 », « images 2 et 3 » : c'est le raccord 2.
        var two = Regex.Match(request ?? "", @"\bimages?\s*(\d{1,2})\s*(?:et|/|-|à)\s*(?:l['’]\s*)?(?:image\s*)?(\d{1,2})\b", Rx);
        if (two.Success) return Math.Min(int.Parse(two.Groups[1].Value), int.Parse(two.Groups[2].Value));
        var m = Regex.Match(request ?? "", @"\b(?:raccord(?:ement)?|jonction|jointure)\s*(?:n[°o]\s*)?(\d{1,2})\b", Rx);
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    /// <summary>Abscisses des raccords d'une carte peinte par tronçons.</summary>
    public static IReadOnlyList<int> Joins(int width, int sectionPx)
    {
        if (sectionPx < 0) return Array.Empty<int>();   // carte assemblée autrement : places inconnues
        int step = sectionPx > 0 ? sectionPx : DefaultSectionPx;
        var r = new List<int>();
        for (int x = step; x < width - MinZone; x += step) r.Add(x);
        return r;
    }

    public static PxZone SeamZone(int join, int width, int height) => Clamp(new PxZone(join - SeamHalfPx, 0, 2 * SeamHalfPx, height), width, height);

    /// <summary>Ramène une zone dans l'image, à une taille que l'IA sait repeindre.</summary>
    public static PxZone Clamp(PxZone z, int width, int height)
    {
        int w = Math.Clamp(z.W, Math.Min(MinZone, width), Math.Min(MaxZoneWidth, width)), h = Math.Clamp(z.H, Math.Min(MinZone, height), height);
        return new PxZone(Math.Clamp(z.X, 0, width - w), Math.Clamp(z.Y, 0, height - h), w, h);
    }

    /// <summary>Partie de la carte montrée à l'IA : la zone et assez de décor autour pour qu'elle s'y accorde.</summary>
    /// <param name="attempt">Essai suivant : la fenêtre glisse un peu, car l'IA locale rend la même image pour la même esquisse, quelle que soit la graine.</param>
    public static PxZone Window(PxZone z, int width, int height, int attempt = 0)
    {
        int w = Math.Min(width, Math.Max(768, z.W + 2 * Context)), h = Math.Min(height, Math.Max(768, z.H + 2 * Context));
        int slide = (attempt % 5) switch { 1 => 90, 2 => -90, 3 => 170, 4 => -170, _ => 0 };
        return new PxZone(Math.Clamp(z.X + z.W / 2 - w / 2 + slide, 0, width - w), Math.Clamp(z.Y + z.H / 2 - h / 2, 0, height - h), w, h);
    }

    /// <summary>Taille demandée à l'IA pour cette fenêtre (multiples de 16).</summary>
    public static (int W, int H) AiSize(PxZone win)
    {
        double k = Math.Min(1, MaxSide / (double)Math.Max(win.W, win.H));
        return (Math.Max(256, (int)Math.Round(win.W * k / 16) * 16), Math.Max(256, (int)Math.Round(win.H * k / 16) * 16));
    }

    /// <summary>Force de la repeinte : tout redessiner pour effacer ou raccorder, garder un peu du décor pour ajouter ou changer.</summary>
    public static double Strength(RetouchKind kind) => kind switch { RetouchKind.Add => 0.95, RetouchKind.Change => 0.9, _ => 1.0 };

    /// <summary>
    /// Demande envoyée à l'IA. Pour effacer, le défaut n'est pas nommé : les modèles FLUX dessinent ce qu'on cite, même précédé de « sans ».
    /// </summary>
    public static string Prompt(RetouchKind kind, string request, bool byReference)
    {
        string req = (request ?? "").Trim().TrimEnd('.');
        string what = kind switch
        {
            RetouchKind.Remove => "À cet endroit, le décor continue simplement : le même mur et le même sol que juste à côté, vides et dégagés, mêmes matières et même lumière.",
            RetouchKind.Add => $"À cet endroit, bien visible et entier : {req}. Élément de décor peint dans le même style, à taille réelle, posé avec une ombre discrète.",
            _ => $"À cet endroit : {req}. Même style, même perspective et même lumière que le décor autour.",
        };
        return (byReference ? "Redessine l'image 0 à l'identique : même cadrage, mêmes objets aux mêmes places, mêmes couleurs. Seul le centre change. " : "") +
               // Ni la description du lieu (« jeux de lumière aveuglants » ajoutait des halos), ni « sans halo » : FLUX dessine ce qu'on cite
               // (essais du 27/12/2026). Le décor visible autour de la zone suffit à donner le lieu.
               // Pas de phrase de style non plus : « couleurs chaudes, éclairage coloré » posait une lueur orange sur la zone.
               what + " Éclairage uniforme et mat, identique au décor voisin. Lieu désert. Illustration peinte à la main, contours nets, finition de jeu vidéo.";
    }

    public static RgbaImage Crop(RgbaImage src, PxZone z)
    {
        var px = new byte[z.W * z.H * 4];
        for (int y = 0; y < z.H; y++) Buffer.BlockCopy(src.Pixels, ((z.Y + y) * src.Width + z.X) * 4, px, y * z.W * 4, z.W * 4);
        return new RgbaImage(z.W, z.H, px, src.Premultiplied);
    }

    /// <summary>Opacité de la repeinte : 1 dans la zone, 0 au-delà du fondu.</summary>
    public static double Alpha(PxZone z, int x, int y)
    {
        double dx = Math.Max(0, Math.Max(z.X - x, x - (z.Right - 1))), dy = Math.Max(0, Math.Max(z.Y - y, y - (z.Bottom - 1)));
        double d = Math.Sqrt(dx * dx + dy * dy);
        return d >= Feather ? 0 : 1 - d / Feather;
    }

    /// <summary>Masque de la fenêtre (blanc = à repeindre) : la zone et tout son fondu.</summary>
    public static RgbaImage Mask(PxZone win, PxZone zone)
    {
        var px = new byte[win.W * win.H * 4];
        for (int y = 0; y < win.H; y++)
            for (int x = 0; x < win.W; x++)
            {
                int i = (y * win.W + x) * 4; byte v = Alpha(zone, win.X + x, win.Y + y) > 0 ? (byte)255 : (byte)0;
                px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255;
            }
        return new RgbaImage(win.W, win.H, px, false);
    }

    /// <summary>
    /// Esquisse envoyée à l'IA. Pour effacer ou raccorder, la zone est remplie avec le décor voisin (gauche et droite, en fondu) :
    /// sinon l'IA recopie le personnage ou la coupure qu'elle voit dessous.
    /// </summary>
    public static RgbaImage Sketch(RgbaImage window, PxZone win, PxZone zone, RetouchKind kind)
    {
        if (kind is RetouchKind.Add or RetouchKind.Change) return window;
        int w = window.Width, h = window.Height;
        int l = Math.Max(0, zone.X - win.X - Feather), r = Math.Min(w - 1, zone.Right - win.X + Feather - 1), n = r - l + 1;
        int t0 = Math.Max(0, zone.Y - win.Y - Feather), t1 = Math.Min(h - 1, zone.Bottom - win.Y + Feather - 1);
        int left = l, right = w - 1 - r;   // décor disponible de chaque côté
        if (left < 16 && right < 16) return window;
        var src = window.Pixels; var px = (byte[])src.Clone();
        for (int y = t0; y <= t1; y++)
            for (int x = l; x <= r; x++)
            {
                int k = x - l;
                // Recopie en miroir répété : reste valable quand la zone est plus large que le décor voisin.
                int xl = left >= 16 ? l - 1 - Mirror(k, left) : r + 1 + Mirror(r - x, right);
                int xr = right >= 16 ? r + 1 + Mirror(r - x, right) : xl;
                double b = Math.Clamp((k / (double)Math.Max(1, n - 1) - 0.3) / 0.4, 0, 1);
                int d = (y * w + x) * 4, a0 = (y * w + xl) * 4, a1 = (y * w + xr) * 4;
                for (int c = 0; c < 3; c++) px[d + c] = (byte)Math.Round(src[a0 + c] * (1 - b) + src[a1 + c] * b);
            }
        return new RgbaImage(w, h, px, window.Premultiplied);
    }

    /// <summary>Partie de la carte repeinte pour un raccord : toute la hauteur, à l'échelle des tronçons de <see cref="SectionMap"/>.</summary>
    public static PxZone SeamWindow(int join, int width, int height)
    {
        int w = Math.Min(width, (int)Math.Round(SectionMap.SeamWindow * height / (double)SeamHeight));
        return new PxZone(Math.Clamp(join - w / 2, 0, width - w), 0, w, height);
    }
    public const int SeamHeight = 880;
    /// <summary>Demi-largeur de la bande refaite à chaque essai (à l'échelle des tronçons) : l'IA locale rend la même image pour la même esquisse.</summary>
    public static readonly int[] SeamHalves = { 176, 208, 144, 232 };
    const int MaxLineShift = 90;

    /// <summary>
    /// Bande de raccord construite sans IA : chaque côté est prolongé en miroir (donc sans rupture aux bords), les lignes horizontales
    /// (rails, bas du mur, enseignes) glissent de leur hauteur à gauche vers leur hauteur à droite, et les deux côtés se rejoignent
    /// le long de la coupe la moins visible. Recopier un morceau décalé laissait une coupure à chaque bord (essai du 27/12/2026).
    /// </summary>
    public static RgbaImage SeamSketch(RgbaImage img, int center, int half)
    {
        int w = img.Width, h = img.Height, x0 = Math.Max(24, center - half), x1 = Math.Min(w - 25, center + half), n = x1 - x0 + 1;
        var src = img.Pixels; var px = (byte[])src.Clone();
        var (ls, rs) = MatchRows(RowProfile(img, Math.Max(0, x0 - 90), x0 - 1), RowProfile(img, x1 + 1, Math.Min(w - 1, x1 + 90)));
        var a = new double[n * h * 3]; var b = new double[n * h * 3];
        for (int k = 0; k < n; k++)
        {
            double t = (k + 1) / (double)(n + 1); t = t * t * (3 - 2 * t);
            int xl = x0 - 1 - Mirror(k, x0), xr = x1 + 1 + Mirror(n - 1 - k, w - 1 - x1), p = 0;
            for (int y = 0; y < h; y++)
            {
                while (p < ls.Length - 2 && (1 - t) * ls[p + 1] + t * rs[p + 1] < y) p++;
                double y0 = (1 - t) * ls[p] + t * rs[p], y1 = (1 - t) * ls[p + 1] + t * rs[p + 1], f = y1 > y0 ? Math.Clamp((y - y0) / (y1 - y0), 0, 1) : 0;
                double yl = ls[p] + f * (ls[p + 1] - ls[p]), yr = rs[p] + f * (rs[p + 1] - rs[p]);
                for (int c = 0; c < 3; c++) { a[(y * n + k) * 3 + c] = Row(src, w, h, xl, yl, c); b[(y * n + k) * 3 + c] = Row(src, w, h, xr, yr, c); }
            }
        }
        var cut = Cut(a, b, n, h);
        for (int y = 0; y < h; y++)
            for (int k = 0; k < n; k++)
            {
                double m = Math.Clamp((k - cut[y]) / 12.0 + 0.5, 0, 1); int i = (y * n + k) * 3, o = (y * w + x0 + k) * 4;
                for (int c = 0; c < 3; c++) px[o + c] = (byte)Math.Clamp(Math.Round(a[i + c] * (1 - m) + b[i + c] * m), 0, 255);
            }
        return new RgbaImage(w, h, px, img.Premultiplied);
    }

    static double Row(byte[] s, int w, int h, int x, double y, int c)
    {
        int y0 = Math.Clamp((int)y, 0, h - 1), y1 = Math.Min(h - 1, y0 + 1); double f = Math.Clamp(y - y0, 0, 1);
        return s[(y0 * w + x) * 4 + c] * (1 - f) + s[(y1 * w + x) * 4 + c] * f;
    }

    /// <summary>Clarté médiane de chaque ligne entre deux colonnes : les lignes du décor ressortent, pas les petits objets.</summary>
    static double[] RowProfile(RgbaImage img, int xa, int xb)
    {
        var r = new double[img.Height]; var v = new int[xb - xa + 1];
        for (int y = 0; y < img.Height; y++)
        {
            for (int x = xa; x <= xb; x++) { int i = (y * img.Width + x) * 4; v[x - xa] = img.Pixels[i] + img.Pixels[i + 1] + img.Pixels[i + 2]; }
            Array.Sort(v); r[y] = v[v.Length / 2] / 3.0;
        }
        return r;
    }

    /// <summary>Associe les lignes de gauche à celles de droite, dans l'ordre ; renvoie des couples de hauteurs croissantes.</summary>
    static (double[] L, double[] R) MatchRows(double[] l, double[] r)
    {
        int h = l.Length; double m = l.Average() - r.Average();
        double G(double[] v, int y) => v[Math.Min(h - 1, y + 2)] - v[Math.Max(0, y - 2)];
        var cost = new double[h, h]; var from = new byte[h, h];
        for (int i = 0; i < h; i++)
            for (int j = 0; j < h; j++)
            {
                if (Math.Abs(i - j) > MaxLineShift) { cost[i, j] = double.MaxValue / 4; continue; }
                double c = 0.4 * Math.Abs(l[i] - r[j] - m) + Math.Abs(G(l, i) - G(r, j)) + 0.03 * Math.Abs(i - j);
                if (i == 0 && j == 0) { cost[0, 0] = c; continue; }
                double d = i > 0 && j > 0 ? cost[i - 1, j - 1] : double.MaxValue / 4, u = i > 0 ? cost[i - 1, j] + 6 : double.MaxValue / 4, s = j > 0 ? cost[i, j - 1] + 6 : double.MaxValue / 4;
                (cost[i, j], from[i, j]) = d <= u && d <= s ? (d + c, (byte)0) : u <= s ? (u + c, (byte)1) : (s + c, (byte)2);
            }
        var ls = new List<double>(); var rs = new List<double>();
        for (int i = h - 1, j = h - 1; ;)
        {
            ls.Add(i); rs.Add(j);
            if (i == 0 && j == 0) break;
            byte f = from[i, j]; if (f != 2) i--; if (f != 1) j--;
        }
        ls.Reverse(); rs.Reverse();
        return (ls.ToArray(), rs.ToArray());
    }

    /// <summary>Coupe de haut en bas où les deux côtés se ressemblent le plus (moitié centrale de la bande).</summary>
    static int[] Cut(double[] a, double[] b, int n, int h)
    {
        int lo = n / 4, hi = n - 1 - n / 4; var e = new double[h, n];
        for (int y = 0; y < h; y++)
            for (int k = lo; k <= hi; k++)
            {
                int i = (y * n + k) * 3; double c = Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) + 1;
                if (y > 0) c += Math.Min(e[y - 1, k], Math.Min(k > lo ? e[y - 1, k - 1] : double.MaxValue, k < hi ? e[y - 1, k + 1] : double.MaxValue));
                e[y, k] = c;
            }
        var cut = new int[h]; cut[h - 1] = Enumerable.Range(lo, hi - lo + 1).MinBy(k => e[h - 1, k]);
        for (int y = h - 2; y >= 0; y--) { int p = cut[y + 1]; cut[y] = Enumerable.Range(Math.Max(lo, p - 1), Math.Min(hi, p + 1) - Math.Max(lo, p - 1) + 1).MinBy(k => e[y, k]); }
        return cut;
    }

    public static string SeamPrompt(bool byReference) =>
        (byReference ? "Redessine l'image 0 à l'identique : même cadrage, mêmes objets aux mêmes places, mêmes couleurs. " : "") +
        "Le décor de gauche et celui de droite se prolongent et se rejoignent au milieu : mêmes murs, mêmes matières, même lumière, aussi détaillés que de chaque côté. " +
        "Vue strictement de face. Éclairage uniforme. Lieu désert. Illustration peinte à la main, contours nets, finition de jeu vidéo.";

    /// <summary>Mur de <paramref name="wall"/> au-dessus de la ligne du sol, sol de <paramref name="floor"/> en dessous (fondu de 16 px).</summary>
    public static RgbaImage WallOver(RgbaImage wall, RgbaImage floor, int floorY)
    {
        var px = (byte[])wall.Pixels.Clone();
        for (int y = Math.Max(0, floorY - 8); y < wall.Height; y++)
        {
            double k = Math.Clamp((y - floorY + 8) / 16.0, 0, 1);
            for (int i = y * wall.Width * 4, end = i + wall.Width * 4; i < end; i++) px[i] = (byte)Math.Round(wall.Pixels[i] * (1 - k) + floor.Pixels[i] * k);
        }
        return new RgbaImage(wall.Width, wall.Height, px, wall.Premultiplied);
    }

    /// <summary>Masque d'un raccord limité au mur (et au fondu avec le sol).</summary>
    public static RgbaImage WallMask(RgbaImage mask, int floorY)
    {
        var px = (byte[])mask.Pixels.Clone();
        for (int i = Math.Min(mask.Height, floorY + 8) * mask.Width * 4; i < px.Length; i++) if (i % 4 != 3) px[i] = 0;
        return new RgbaImage(mask.Width, mask.Height, px, mask.Premultiplied);
    }

    /// <summary>Recolle un raccord repeint (à l'échelle des tronçons) dans une copie de la carte, avec le fondu habituel des raccords.</summary>
    public static RgbaImage ApplySeam(RgbaImage map, PxZone win, RgbaImage patch, int center, int half)
    {
        double k = win.W / (double)patch.Width;
        var p = ImageScale.Lanczos(patch, win.W, win.H);
        var a = SectionMap.SeamAlpha(win.W, (int)Math.Round(center * k), (int)(half * k), (int)(SectionMap.SeamFeather * k));
        var px = (byte[])map.Pixels.Clone();
        for (int y = 0; y < win.H; y++)
            for (int x = 0; x < win.W; x++)
            {
                if (a[x] <= 0) continue;
                int s = (y * win.W + x) * 4, d = ((win.Y + y) * map.Width + win.X + x) * 4;
                for (int c = 0; c < 3; c++) px[d + c] = (byte)Math.Round(px[d + c] * (1 - a[x]) + p.Pixels[s + c] * a[x]);
            }
        return new RgbaImage(map.Width, map.Height, px, map.Premultiplied);
    }

    /// <summary>Remet dans la carte (modifiée sur place) un morceau gardé avant une retouche.</summary>
    public static void Restore(RgbaImage map, PxZone win, RgbaImage part)
    {
        for (int y = 0; y < win.H; y++) Buffer.BlockCopy(part.Pixels, y * win.W * 4, map.Pixels, ((win.Y + y) * map.Width + win.X) * 4, win.W * 4);
    }

    static int Mirror(int k, int len) { int p = k % (2 * len); return p < len ? p : 2 * len - 1 - p; }

    /// <summary>
    /// Carte avec la zone repeinte (nouvelle image : l'originale n'est pas touchée). La teinte de la réponse est recalée sur
    /// celle du décor autour de la zone, que l'IA rend parfois un peu plus claire ou plus foncée.
    /// </summary>
    public static RgbaImage Apply(RgbaImage map, PxZone win, PxZone zone, RgbaImage answer)
    {
        var p = answer.Width == win.W && answer.Height == win.H ? answer : ImageScale.Lanczos(answer, win.W, win.H);
        var shift = new double[3]; long n = 0;
        for (int y = 0; y < win.H; y += 2)
            for (int x = 0; x < win.W; x += 2)
            {
                if (Alpha(zone, win.X + x, win.Y + y) > 0) continue;
                int s = (y * win.W + x) * 4, d = ((win.Y + y) * map.Width + win.X + x) * 4;
                for (int c = 0; c < 3; c++) shift[c] += map.Pixels[d + c] - p.Pixels[s + c];
                n++;
            }
        for (int c = 0; c < 3; c++) shift[c] = n < 500 ? 0 : Math.Clamp(shift[c] / n, -30, 30);
        var px = (byte[])map.Pixels.Clone();
        for (int y = 0; y < win.H; y++)
            for (int x = 0; x < win.W; x++)
            {
                double a = Alpha(zone, win.X + x, win.Y + y);
                if (a <= 0) continue;
                int s = (y * win.W + x) * 4, d = ((win.Y + y) * map.Width + win.X + x) * 4;
                for (int c = 0; c < 3; c++) px[d + c] = (byte)Math.Clamp(Math.Round(px[d + c] * (1 - a) + (p.Pixels[s + c] + shift[c]) * a), 0, 255);
            }
        return new RgbaImage(map.Width, map.Height, px, map.Premultiplied);
    }
}
