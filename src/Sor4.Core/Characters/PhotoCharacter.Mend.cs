namespace Sor4.Core.Characters;

/// <summary>Dernière passe sur le corps d'Axel : ce que l'effacement de l'ancienne tête a pris en trop revient, ce qu'il a oublié s'en va.</summary>
public sealed partial class PhotoCharacter
{
    private sealed partial class Pose
    {
        /// <param name="whole">Image recoloriée, avant tout effacement.</param>
        /// <param name="e">Distance à la tête ; null si elle est cachée.</param>
        private void Mend(byte[] f, byte[] whole, bool[] vest, bool[] glove, bool[] ribbon, double[]? e)
        {
            var m = _m; bool[] W(Func<int, bool> t) => m.Where(t);
            void Back(bool[] z) { for (int i = 0; i < _n; i++) if (z[i]) { for (int k = 0; k < 4; k++) f[i * 4 + k] = whole[i * 4 + k]; } }
            var lo = m.Label(_op, out var so); int body = 0; for (int i = 1; i < so.Length; i++) if (body == 0 || so[i] > so[body]) body = i;

            if (e != null)
            {
                // Poing ou avant-bras levé près de la tête, coupé du corps : la peau effacée entre les deux revient, avec son trait.
                var (lb, size, main) = Parts(f); var gloves = PixelMask.CountIn(lb, size.Length, i => glove[i]); var held = PixelMask.CountIn(lb, size.Length, i => lo[i] == body);
                var hand = W(i => lb[i] > 0 && lb[i] != main && size[lb[i]] >= 250 && gloves[lb[i]] > .15 * size[lb[i]] && held[lb[i]] > .5 * size[lb[i]]);
                if (PixelMask.Any(hand))
                {
                    var lost = m.OpenCross(W(i => _op[i] && f[i * 4 + 3] < 128 && (H[i] <= 26 || H[i] >= 345) && S[i] > .55 && V[i] > .2 && e[i] > 1.1), 2);
                    var l = m.Label(m.Dilate(lost, 1), out var z); var by = m.Dilate(hand, 5); var hit = PixelMask.CountIn(l, z.Length, i => by[i]);
                    var limb = W(i => l[i] > 0 && hit[l[i]] > 0); var line = m.Dilate(W(i => limb[i] || hand[i]), 4);
                    Back(W(i => _op[i] && f[i * 4 + 3] < 255 && !ribbon[i] && (limb[i] || (line[i] && (V[i] < .25 || glove[i]))) && !(H[i] is >= 195 and <= 255 && S[i] > .5)));
                    // Petits manques dans le bras lui-même.
                    var arm = W(i => (limb[i] || hand[i]) && f[i * 4 + 3] > 128); var shut = m.CloseCross(arm, 7);
                    Back(W(i => shut[i] && _op[i] && f[i * 4 + 3] < 128 && !(H[i] is >= 195 and <= 255 && S[i] > .5) && !(H[i] is > 30 and <= 62 && S[i] > .7)));
                    Bridge(f, glove);
                }
                // Bout de ruban ou de contour resté en l'air.
                (lb, size, main) = Parts(f); held = PixelMask.CountIn(lb, size.Length, i => lo[i] == body); gloves = PixelMask.CountIn(lb, size.Length, i => glove[i]);
                for (int i = 0; i < _n; i++)
                    if (lb[i] > 0 && lb[i] != main && size[lb[i]] < 900 && held[lb[i]] > .5 * size[lb[i]] && gloves[lb[i]] < .15 * size[lb[i]] && e[i] <= 5) f[i * 4 + 3] = 0;
            }
            {
                // Trou au milieu d'un vêtement (ruban posé dessus) : le vêtement continue.
                var now = W(i => f[i * 4 + 3] > 128); var closed = m.FillHoles(now); var lb = m.Label(W(i => _op[i] && !now[i] && closed[i]), out var size); if (size.Length < 2) return;
                var hole = W(i => lb[i] > 0); var near = m.Dilate(hole, 6); var owner = m.Nearest(hole); var ring = new int[size.Length]; var cloth = new int[size.Length];
                for (int i = 0; i < _n; i++) if (near[i] && now[i] && V[i] > .2) { int id = lb[owner[i]]; ring[id]++; if (vest[i]) cloth[id]++; }
                var blue = PixelMask.CountIn(lb, size.Length, i => H[i] is >= 195 and <= 255 && S[i] > .5);   // l'ancien bandeau
                var fill = W(i => lb[i] > 0 && size[lb[i]] < 1500 && ring[lb[i]] > 8 && cloth[lb[i]] > (blue[lb[i]] > .4 * size[lb[i]] ? .3 : .6) * ring[lb[i]]); if (!PixelMask.Any(fill)) return;
                fill = m.Dilate(fill, 2); var from = W(i => now[i] && vest[i] && V[i] > .3 && !fill[i]); if (!PixelMask.Any(from)) return;
                var to = m.Nearest(from); var src = (byte[])f.Clone();
                for (int i = 0; i < _n; i++) if (fill[i] && _op[i] && (!now[i] || V[i] < .2)) { Paint(f, i, Median(src, to, i, 6, 1)); f[i * 4 + 3] = 255; }
            }
        }

        /// <summary>Avant-bras que les cheveux d'Axel cachaient : un court morceau de peau relie le poing au corps, derrière le dessin.</summary>
        private void Bridge(byte[] f, bool[] glove)
        {
            var m = _m; var (lb, size, main) = Parts(f); if (main == 0) return;
            var gloves = PixelMask.CountIn(lb, size.Length, i => glove[i]); var to = m.Nearest(m.Where(i => lb[i] == main));
            for (int id = 1; id < size.Length; id++)
            {
                if (id == main || size[id] < 250 || gloves[id] < .15 * size[id]) continue;
                int from = -1; double best = 60 * 60;
                for (int i = 0; i < _n; i++)
                {
                    if (lb[i] != id || to[i] < 0) continue;
                    double dx = i % _w - to[i] % _w, dy = i / _w - to[i] / _w, d = dx * dx + dy * dy; if (d < best) { best = d; from = i; }
                }
                if (from < 0) continue;
                double x1 = from % _w, y1 = from / _w, x2 = to[from] % _w, y2 = to[from] / _w, len = Math.Max(1, Math.Sqrt(best)), ux = (x2 - x1) / len, uy = (y2 - y1) / len, half = Math.Clamp(Math.Sqrt(size[id]) * .28, 7, 15);
                for (int i = 0; i < _n; i++)
                {
                    double dx = i % _w - x1, dy = i / _w - y1, along = dx * ux + dy * uy, side = Math.Abs(dy * ux - dx * uy);
                    if (f[i * 4 + 3] > 128 || along < -half || along > len + half || side > half) continue;
                    if (side > half - 2.5) Paint(f, i, Ink); else Set(f, i, _p._c.Skin, SkinRamp, .7);
                    f[i * 4 + 3] = 255;
                }
            }
        }

        private (int[] Labels, int[] Sizes, int Main) Parts(byte[] f)
        {
            var lb = _m.Label(_m.Where(i => f[i * 4 + 3] > 128), out var size); int main = 0;
            for (int i = 1; i < size.Length; i++) if (main == 0 || size[i] > size[main]) main = i;
            return (lb, size, main);
        }
    }
}
