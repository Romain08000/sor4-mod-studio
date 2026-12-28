namespace Sor4.Core.Characters;

/// <summary>Remplacement de la tête, commun aux corps dont l'ancienne tête disparaît entièrement (Adam, Cherry).</summary>
public sealed partial class PhotoCharacter
{
    /// <summary>Tête penchée devant le corps : là où l'ancienne dépassait, on prolonge le vêtement ou la peau d'à côté au lieu de laisser un trou. Renvoie ce qui a été comblé.</summary>
    private static bool[] FillBehind(byte[] px, PixelMask m, bool[] old, bool[] source, double length)
    {
        int n = m.N, w = m.W, h = m.H; var kept = m.Where(i => px[i * 4 + 3] > 40); var to = m.Nearest(m.Where(i => kept[i] && source[i])); int reach = (int)(length * .9);
        bool Around(int i)
        {
            int hit = 0;
            for (int a = 0; a < 16; a++)
            {
                double dx = Math.Cos(a * Math.PI / 8), dy = Math.Sin(a * Math.PI / 8);
                for (int s = 1; s <= reach; s++) { int x = (int)Math.Round(i % w + dx * s), y = (int)Math.Round(i / w + dy * s); if (x < 0 || y < 0 || x >= w || y >= h) break; if (kept[y * w + x]) { hit++; break; } }
            }
            return hit >= 11;
        }
        var fill = m.Where(i => old[i] && !kept[i] && to[i] >= 0 && Around(i));
        for (int i = 0; i < n; i++) if (fill[i]) { int j = to[i]; for (int c = 0; c < 3; c++) px[i * 4 + c] = px[j * 4 + c]; px[i * 4 + 3] = 255; }
        return fill;
    }

    /// <summary>Nouvelle tête, centrée, tournée et mise à l'échelle d'après l'axe crâne-menton.</summary>
    private byte[] PlaceHead(int w, int h, Mark k, double cx, double cy, double ax, double ay, double size)
    {
        var view = ViewOf(k.View); var hm = _marks[view]; var img = _heads[view]; double hx = (hm.X2 - hm.X1) * img.Width, hy = (hm.Y2 - hm.Y1) * img.Height;
        return DrawHead(w, h, view, cx + .5, cy + .5, Math.Sqrt(ax * ax + ay * ay) * size / Math.Sqrt(hx * hx + hy * hy), Math.Atan2(ay, ax) - Math.Atan2(hy, hx));
    }
}
