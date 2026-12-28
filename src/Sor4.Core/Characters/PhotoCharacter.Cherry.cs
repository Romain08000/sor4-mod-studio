namespace Sor4.Core.Characters;

/// <summary>Corps de Cherry (SOR4) : haut jaune, jean bleu-vert, bottes marine, bandages gardés blancs. Sa chevelure rouge disparaît avec la tête.</summary>
public sealed partial class PhotoCharacter
{
    private static readonly (double V, double K)[] CherrySkin = { (.2, .22), (.58, .74), (.78, 1), (.95, 1.12) }, CherryTop = { (.3, .3), (.735, .76), (.99, 1) },
        CherryJeans = { (.1, .3), (.28, .74), (.33, 1), (.5, 1.3) }, CherryBoots = { (.04, .15), (.07, .5), (.14, 1), (.2, 1.25) };

    private byte[] PaintCherry(byte[] o, int w, int h, Mark k)
    {
        int n = w * h; var m = new PixelMask(w, h); var H = new double[n]; var S = new double[n]; var V = new double[n];
        for (int i = 0; i < n; i++) (H[i], S[i], V[i]) = Hsv(o[i * 4], o[i * 4 + 1], o[i * 4 + 2]);
        var op = m.Where(i => o[i * 4 + 3] > 40); bool head = k.Crown != null && k.Chin != null;
        double X(double x) => k.Left ? w - 1 - (x + Margin) : x + Margin;
        double x1 = 0, y1 = 0, x2 = 0, y2 = 1;
        if (head) { x1 = X(k.Crown![0]); y1 = k.Crown[1] + Margin; x2 = X(k.Chin![0]); y2 = k.Chin[1] + Margin; }
        double cx = (x1 + x2) / 2, cy = (y1 + y2) / 2, ax = x2 - x1, ay = y2 - y1, L = Math.Sqrt(ax * ax + ay * ay), ux = ax / L, uy = ay / L;
        double P(int i) => (i % w - cx) * ux + (i / w - cy) * uy; double Q(int i) => -(i % w - cx) * uy + (i / w - cy) * ux;
        double E(int i) => Math.Sqrt(Math.Pow(P(i) / (L * .56), 2) + Math.Pow(Q(i) / (L * .52), 2));

        if (k.Line)
        {
            // Image au trait : ni couleur ni chevelure repérable, on échange seulement les traits de la tête.
            var ink = (byte[])o.Clone(); if (!head) return ink;
            var face = PlaceHead(w, h, k, cx, cy, ax, ay, 1.08); var cover = m.Dilate(m.Where(i => face[i * 4 + 3] > 40), 2);
            for (int i = 0; i < n; i++) if (P(i) < L * .56 && (cover[i] || (E(i) < 1.5 && P(i) < L * .4))) ink[i * 4 + 3] = 0;
            for (int i = 0; i < n; i++) if (P(i) > L * .56 || Math.Max(face[i * 4], Math.Max(face[i * 4 + 1], face[i * 4 + 2])) > 62) face[i * 4 + 3] = 0;
            Pose.Over(ink, face); return ink;
        }

        // --- parties du dessin ---
        var red = m.Where(i => op[i] && (H[i] >= 335 || H[i] <= 9) && S[i] > .8 && V[i] > .03);
        // Le bord orange foncé des vêtements et de la peau tire sur le rouge : il n'est pas à la chevelure, ni le trait qui longe le corps.
        var bodyCore = m.OpenCross(m.Where(i => op[i] && !red[i] && V[i] > .2 && (H[i] is >= 12 and <= 62 || H[i] is >= 165 and <= 335 || S[i] < .3)), 2);
        var skirt = m.Dilate(bodyCore, 4); var bright = m.OpenCross(m.Where(i => red[i] && V[i] > .35), 1); var lock3 = m.Dilate(bright, 2);
        red = m.Where(i => red[i] && (!skirt[i] || lock3[i]));
        // Dans la tête elle-même, le visage n'est pas à protéger.
        bool Edge(int i) => skirt[i] && !(head && E(i) < .9);
        var hair = red;
        if (head)
        {
            // Mèches de la tête, avec leur trait et le noir du dégradé qu'elles entourent.
            var l = m.Label(m.Dilate(red, 3), out var z); var near = PixelMask.CountIn(l, z.Length, i => red[i] && E(i) < 3); hair = m.Where(i => red[i] && l[i] > 0 && near[l[i]] > 40);
            var wide = m.CloseCross(hair, 7); hair = m.Where(i => hair[i] || (wide[i] && op[i] && V[i] < .16 && !Edge(i)));
            var rim = m.Dilate(hair, 5); hair = m.Where(i => hair[i] || (rim[i] && op[i] && V[i] < .13 && !Edge(i)));
        }
        // La guitare garde son jaune citron, plus vert que la peau et que le haut.
        var guitar = m.OpenCross(m.Where(i => op[i] && H[i] is >= 50 and <= 58 && S[i] > .84 && V[i] > .5), 1); { var wide = m.Dilate(guitar, 2); guitar = m.Where(i => wide[i] && H[i] is >= 42 and <= 62 && S[i] > .8); }
        var warm = m.Where(i => op[i] && !hair[i] && !guitar[i] && H[i] is >= 8 and <= 62 && S[i] > .45 && V[i] > .2);
        var topCore = m.OpenCross(m.Where(i => warm[i] && S[i] < .88 && V[i] > .8), 1); var skinCore = m.OpenCross(m.Where(i => warm[i] && S[i] >= .9 && V[i] > .5), 1);
        var side = m.Nearest(m.Where(i => topCore[i] || skinCore[i]));
        var top = m.Where(i => warm[i] && side[i] >= 0 && topCore[side[i]]); var skin = m.Where(i => warm[i] && !top[i]);
        {
            // Miettes au bord des plis du haut : du tissu, pas de la peau.
            var l = m.Label(m.OpenCross(skin, 1), out var z); var big = m.Dilate(m.Where(i => l[i] > 0 && z[l[i]] >= 70), 2); var close = m.Dilate(top, 3); var s0 = skin;
            top = m.Where(i => top[i] || (s0[i] && !big[i] && close[i])); skin = m.Where(i => s0[i] && !top[i]);
        }
        var jeans = m.Where(i => op[i] && !hair[i] && H[i] is >= 165 and <= 255 && S[i] > .2 && V[i] is > .17 and < .6);
        var navy = m.OpenCross(m.Where(i => op[i] && !hair[i] && H[i] is >= 205 and <= 265 && S[i] > .4 && V[i] is > .06 and <= .19), 1);
        { var l = m.Label(navy, out var z); navy = m.Where(i => l[i] > 0 && z[l[i]] >= 30); }
        { var wide = m.Dilate(navy, 2); navy = m.Where(i => wide[i] && op[i] && !hair[i] && !jeans[i] && !warm[i] && V[i] is > .04 and <= .19); }

        var px = (byte[])o.Clone();
        for (int i = 0; i < n; i++)
        {
            if (skin[i]) Set(px, i, _c.Skin, CherrySkin, H[i] < 23 ? V[i] * .8 : V[i]);
            else if (top[i]) Set(px, i, _c.Jacket, CherryTop, H[i] < 36 ? V[i] * .8 : V[i]);
            else if (navy[i]) Set(px, i, _c.Shirt, CherryBoots, V[i]);
            else if (jeans[i]) Set(px, i, _c.Trousers, CherryJeans, V[i]);
        }
        if (!head) return px;

        // --- tête ---
        var front = new bool[n];
        if (k.Front)
        {
            // Bras passé devant le visage : il y reste, bandages compris.
            var body = m.Where(i => op[i] && V[i] > .2 && !hair[i] && (P(i) < L * .5 || Math.Abs(Q(i)) > L * .6));
            var lb = m.Label(m.OpenCross(body, 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1);
            var arm = m.Where(i => lb[i] > 0 && size[lb[i]] > 60 && inside[lb[i]] < k.Arm * size[lb[i]]);
            var wide = m.Dilate(arm, 3); front = m.Where(i => arm[i] || (wide[i] && op[i] && V[i] < .2 && !red[i]));
        }
        var cloth = m.Where(i => top[i] || jeans[i] || navy[i]);
        var old = m.Where(i => op[i] && !front[i] && (hair[i] || (!cloth[i] && E(i) < 1.12 && P(i) < L * .3)));
        {
            // Une main posée à côté de la tête reste entière.
            var lb = m.Label(m.OpenCross(m.Where(i => op[i] && V[i] > .2 && !hair[i] && !cloth[i]), 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1.1);
            var other = m.Dilate(m.Where(i => lb[i] > 0 && inside[lb[i]] < .4 * size[lb[i]]), 3); old = m.Where(i => old[i] && (hair[i] || !other[i] || E(i) < .75));
        }
        for (int i = 0; i < n; i++) if (old[i]) px[i * 4 + 3] = 0;
        {
            var l = m.Label(m.Where(i => px[i * 4 + 3] > 40), out var z);
            var lit = PixelMask.CountIn(l, z.Length, i => V[i] > .25); // bouts de trait seuls
            for (int i = 0; i < n; i++) if (E(i) < 3 && (l[i] == 0 || z[l[i]] < 150 || (z[l[i]] < 600 && lit[l[i]] < .15 * z[l[i]]))) { px[i * 4 + 3] = 0; }
        }
        // Bras que la chevelure cachait : on relie la main ou l'avant-bras à l'épaule, derrière la tête.
        var limb = Reconnect(px, m, old, m.Where(i => skin[i] || (op[i] && !hair[i] && S[i] < .5 && V[i] > .6)), cx + ux * L * .62, cy + uy * L * .62, L);
        var shape = m.Where(i => (top[i] || skin[i]) && V[i] > .25 && !limb[i]); var from = m.Nearest(shape);
        var before = (byte[])px.Clone(); var fill = FillBehind(px, m, old, shape, L);
        for (int i = 0; i < n; i++)
        {
            if (!fill[i]) continue;
            // Aplat uni, sans recopier les points d'ombrage ; loin du cou, la peau n'a rien à prolonger.
            if (top[from[i]]) Set(px, i, _c.Jacket, CherryTop, .8);
            else if (P(i) > L * .2 && E(i) < 1.5) Set(px, i, _c.Skin, CherrySkin, .66);
            else { fill[i] = false; for (int c = 0; c < 4; c++) px[i * 4 + c] = before[i * 4 + c]; }
        }
        {
            // Les mèches portaient le trait du corps à cet endroit : on le retrace.
            var solid = m.Where(i => px[i * 4 + 3] > 40); var air = m.Dilate(m.Where(i => old[i] && !solid[i]), 2);
            for (int i = 0; i < n; i++) if (solid[i] && air[i] && !front[i] && (cloth[i] || skin[i] || fill[i])) { px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 0; }
        }
        var over = PlaceHead(w, h, k, cx, cy, ax, ay, 1.08);
        for (int i = 0; i < n; i++) if (P(i) > L * .58 || front[i]) over[i * 4 + 3] = 0;
        Pose.Over(px, over);
        return px;
    }

    /// <summary>Relie au corps les morceaux de bras que seule l'ancienne chevelure y rattachait. Renvoie ce qui a été dessiné.</summary>
    private bool[] Reconnect(byte[] px, PixelMask m, bool[] old, bool[] flesh, double sx, double sy, double length)
    {
        int n = m.N, w = m.W, h = m.H; var solid = m.Where(i => px[i * 4 + 3] > 40); var lb = m.Label(m.OpenCross(solid, 3), out var size); var done = new bool[n]; if (size.Length < 3) return done;
        int main = 1; for (int j = 2; j < size.Length; j++) if (size[j] > size[main]) main = j;
        var gone = m.Dilate(m.Where(i => old[i] && !solid[i]), 3); var meat = PixelMask.CountIn(lb, size.Length, i => flesh[i]);
        // Le morceau le plus proche rejoint l'épaule ; les suivants, le plus proche de ceux déjà reliés.
        var parts = new List<(double X, double Y, List<int> Cut)>();
        for (int j = 1; j < size.Length; j++)
        {
            if (j == main || size[j] < 150 || meat[j] < .3 * size[j]) continue;
            var c = Enumerable.Range(0, n).Where(i => lb[i] == j && gone[i]).ToList(); if (c.Count >= 12) parts.Add((c.Average(i => i % w), c.Average(i => i / w), c));
        }
        var ends = new List<(double X, double Y)> { (sx, sy) };
        foreach (var (x, y, cut) in parts.OrderBy(p => Math.Pow(p.X - sx, 2) + Math.Pow(p.Y - sy, 2)))
        {
            var goal = ends.OrderBy(q => Math.Pow(q.X - x, 2) + Math.Pow(q.Y - y, 2)).First(); ends.Add((x, y));
            double dx = goal.X - x, dy = goal.Y - y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 4 || d > length * 2.4) continue;
            double nx = -dy / d, ny = dx / d; var across = cut.Select(i => (i % w - x) * nx + (i / w - y) * ny).OrderBy(v => v).ToList();
            double wide = Math.Clamp((across[(int)(across.Count * .95)] - across[(int)(across.Count * .05)]) / 2, length * .13, length * .24);
            for (int i = 0; i < n; i++)
            {
                double u = i % w - x, v = i / w - y, s = Math.Clamp((u * dx + v * dy) / (d * d), -.06, 1), e = Math.Sqrt(Math.Pow(u - s * dx, 2) + Math.Pow(v - s * dy, 2)), half = wide + s * length * .04;
                if (e > half || solid[i]) continue;
                if (e > half - 3) { if (px[i * 4 + 3] > 40 && done[i]) continue; px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 0; } else Set(px, i, _c.Skin, CherrySkin, (u * nx + v * ny) * Math.Sign(ny) > half * .3 ? .6 : .78);
                px[i * 4 + 3] = 255; done[i] = true;
            }
        }
        return done;
    }
}
