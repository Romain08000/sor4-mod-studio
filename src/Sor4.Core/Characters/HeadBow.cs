using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>
/// Tête vue d'au-dessus, pour les poses où le personnage baisse la tête : l'IA dessine presque toujours un visage qui regarde devant lui.
/// Le contour ne change pas, donc les raccords au corps non plus ; à l'intérieur, le crâne prend plus de place et le visage se tasse vers le bas.
/// </summary>
internal static class HeadBow
{
    private const double Force = 0.7;
    /// <summary>Largeur gardée telle quelle le long du contour (trait noir), pour une tête de 768 pixels.</summary>
    private const double Edge = 14;

    public static RgbaImage Lower(RgbaImage head, (double X1, double Y1, double X2, double Y2) mark)
    {
        int w = head.Width, h = head.Height; var src = head.Pixels; var res = (byte[])src.Clone();
        double top = mark.Y1 * h, length = (mark.Y2 - mark.Y1) * h, rim = Edge * h / 768; if (length < 8 || w < 8) return head;
        var left = new int[h]; var right = new int[h];
        for (int y = 0; y < h; y++) { left[y] = -1; for (int x = 0; x < w; x++) if (src[(y * w + x) * 4 + 3] > 128) { if (left[y] < 0) left[y] = x; right[y] = x; } }
        for (int y = Math.Max(0, (int)Math.Ceiling(top)); y < Math.Min(h, top + length); y++)
        {
            if (left[y] < 0) continue;
            double t = (y - top) / length, wide = right[y] - left[y];
            for (int x = 0; x < w; x++)
            {
                int to = (y * w + x) * 4; if (src[to + 3] == 0) continue;
                // Les lignes du visage se creusent au milieu, comme sur une boule vue d'en haut.
                double across = wide > 0 ? Math.Clamp((x - left[y]) / wide, 0, 1) * 2 - 1 : 0;
                double at = Math.Clamp(t + Force * .14 * (across * across - .4) * Math.Min(1, t * 2) * Math.Clamp((1 - t) * 4, 0, 1), 0, 1);
                double v = top + length * (at * (1 - Force) + Force * at * at); int y0 = Math.Clamp((int)v, 0, h - 2); double q = Math.Clamp(v - y0, 0, 1);
                if (left[y0] < 0 || left[y0 + 1] < 0) continue;
                double l = left[y0] * (1 - q) + left[y0 + 1] * q, r = right[y0] * (1 - q) + right[y0 + 1] * q, a = x - left[y], b = right[y] - x;
                double u = a < rim ? l + a : b < rim ? r - b : l + rim + (a - rim) / Math.Max(1, wide - 2 * rim) * (r - l - 2 * rim);
                int x0 = Math.Clamp((int)u, 0, w - 2); double z = Math.Clamp(u - x0, 0, 1), al = 0, c0 = 0, c1 = 0, c2 = 0;
                for (int k = 0; k < 4; k++)
                {
                    int from = ((y0 + k / 2) * w + x0 + k % 2) * 4; double g = (k < 2 ? 1 - q : q) * (k % 2 == 0 ? 1 - z : z) * src[from + 3];
                    al += g; c0 += src[from] * g; c1 += src[from + 1] * g; c2 += src[from + 2] * g;
                }
                if (al > 0) { res[to] = (byte)(c0 / al); res[to + 1] = (byte)(c1 / al); res[to + 2] = (byte)(c2 / al); }
            }
        }
        return new RgbaImage(w, h, res, premultiplied: false);
    }
}
