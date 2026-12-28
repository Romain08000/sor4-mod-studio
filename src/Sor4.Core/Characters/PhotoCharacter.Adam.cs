namespace Sor4.Core.Characters;

/// <summary>Corps d'Adam (SOR4) : chemise jaune, pantalon, gants et bottes noirs, cheveux courts entièrement remplacés par la tête de la personne.</summary>
public sealed partial class PhotoCharacter
{
    private static readonly (double V, double K)[] AdamSkin = { (.12, .22), (.36, .62), (.5, .8), (.61, 1), (.75, 1.12) }, AdamShirt = { (.3, .3), (.6, .55), (.8, .78), (.93, 1), (1, 1.15) },
        AdamTrousers = { (.05, .2), (.1, .5), (.16, .85), (.2, 1), (.32, 1.25) }, AdamGloves = { (.04, .1), (.07, .45), (.105, 1), (.2, 1.3) };

    private byte[] PaintAdam(byte[] o, int w, int h, Mark k)
    {
        int n = w * h; var m = new PixelMask(w, h); var H = new double[n]; var S = new double[n]; var V = new double[n];
        for (int i = 0; i < n; i++) (H[i], S[i], V[i]) = Hsv(o[i * 4], o[i * 4 + 1], o[i * 4 + 2]);
        var op = m.Where(i => o[i * 4 + 3] > 40);
        double X(double x) => k.Left ? w - 1 - (x + Margin) : x + Margin;

        // Sur les coups, le jeu trace le contour en gris foncé au lieu du noir : le trait ne doit pas passer pour du tissu.
        int edge = 0, gray = 0;
        for (int i = 0; i < n; i++)
        {
            int x = i % w, y = i / w; if (!op[i] || x == 0 || y == 0 || x == w - 1 || y == h - 1 || (op[i - 1] && op[i + 1] && op[i - w] && op[i + w])) continue;
            edge++; if (V[i] is > .07 and < .1) gray++;
        }
        double line = gray > .25 * edge ? .0922 : .07;

        // --- parties du dessin ---
        var yellow = m.Where(i => op[i] && H[i] is >= 25 and <= 65 && S[i] > .70 && V[i] > .45);
        var warm = m.Where(i => op[i] && !yellow[i] && (H[i] <= 34 || H[i] >= 345) && S[i] > .30 && V[i] > .24);
        // Plis rouge brun de la chemise : même teinte que la peau, mais fins et entourés de jaune.
        var core = m.OpenCross(m.Where(i => warm[i] && S[i] < .78), 1); { var l = m.Label(core, out var z); core = m.Where(i => l[i] > 0 && z[l[i]] >= 25); }
        var solid = m.Where(i => core[i] || yellow[i]); var near = m.Nearest(solid);
        var shirt = m.Where(i => yellow[i] || (warm[i] && !core[i] && near[i] >= 0 && yellow[near[i]]));
        var skin = m.Where(i => warm[i] && !shirt[i]);
        var dark = m.Where(i => op[i] && !shirt[i] && !skin[i] && V[i] is > .05 and < .55);
        // Le pantalon est un peu plus clair que les gants, genouillères et bottes. Les contours, très fins, gardent leur noir.
        var glove = new bool[n]; var cloth = new bool[n];
        {
            // Ombrage en points : la couleur se juge sur la moyenne des points voisins, traits exclus.
            double low = Math.Max(line, .078); var mean = new double[n];
            for (int i = 0; i < n; i++)
            {
                if (!dark[i] || V[i] <= .05) continue;
                int x = i % w, y = i / w, c = 0, all = 0; double sum = 0;
                for (int v = Math.Max(0, y - 3); v <= Math.Min(h - 1, y + 3); v++) for (int u = Math.Max(0, x - 3); u <= Math.Min(w - 1, x + 3); u++) { int j = v * w + u; all++; if (dark[j] && V[j] > low) { sum += V[j]; c++; } }
                if (V[i] > low || c > .55 * all) mean[i] = c == 0 ? V[i] : sum / c;
            }
            var trousers = m.OpenCross(m.Where(i => mean[i] >= .135), 1); var gear = m.OpenCross(m.Where(i => mean[i] > low && mean[i] < .135), 2); // 2 : sans les bords des plis
            { var l = m.Label(gear, out var z); gear = m.Where(i => l[i] > 0 && z[l[i]] >= 40); }
            // Une très grande pièce est la traînée de la jambe, pas une genouillère.
            { var l = m.Label(gear, out var z); trousers = m.Where(i => trousers[i] || (l[i] > 0 && z[l[i]] > 3000)); gear = m.Where(i => l[i] > 0 && z[l[i]] <= 3000); }
            if (line > .08)
            {
                // Certains gants ont exactement le gris du contour : ils s'en distinguent par leur épaisseur et la peau qui les borde.
                var l = m.Label(m.OpenCross(m.Where(i => dark[i] && V[i] > .07 && V[i] <= line), 2), out var z);
                var s = m.Dilate(skin, 4); var c = m.Dilate(shirt, 4); var a = PixelMask.CountIn(l, z.Length, i => s[i]); var b = PixelMask.CountIn(l, z.Length, i => c[i]);
                gear = m.Where(i => gear[i] || (l[i] > 0 && z[l[i]] >= 40 && a[l[i]] > .2 * z[l[i]] && a[l[i]] > 2 * b[l[i]]));
            }
            { var l = m.Label(trousers, out var z); trousers = m.Where(i => l[i] > 0 && z[l[i]] >= 60); }
            var to = m.Nearest(m.Where(i => trousers[i] || gear[i]));
            for (int i = 0; i < n; i++)
            {
                if (!dark[i] || to[i] < 0) continue;
                int dx = i % w - to[i] % w, dy = i / w - to[i] / w; if (dx * dx + dy * dy > 5) continue;
                if (gear[to[i]]) glove[i] = true; else cloth[i] = true;
            }
        }
        var px = (byte[])o.Clone();
        for (int i = 0; i < n; i++)
        {
            if (skin[i]) Set(px, i, _c.Skin, AdamSkin, V[i]);
            else if (shirt[i]) Set(px, i, _c.Jacket, AdamShirt, V[i]);
            else if (glove[i]) Set(px, i, _c.Shirt, AdamGloves, V[i]);
            else if (cloth[i]) Set(px, i, _c.Trousers, AdamTrousers, V[i]);
        }
        if (k.Crown == null || k.Chin == null) return px;

        // --- tête ---
        double x1 = X(k.Crown[0]), y1 = k.Crown[1] + Margin, x2 = X(k.Chin[0]), y2 = k.Chin[1] + Margin, cx = (x1 + x2) / 2, cy = (y1 + y2) / 2;
        double ax = x2 - x1, ay = y2 - y1, L = Math.Sqrt(ax * ax + ay * ay), ux = ax / L, uy = ay / L;
        double P(int i) => (i % w - cx) * ux + (i / w - cy) * uy; double Q(int i) => -(i % w - cx) * uy + (i / w - cy) * ux;
        double E(int i) => Math.Sqrt(Math.Pow(P(i) / (L * .56), 2) + Math.Pow(Q(i) / (L * .52), 2));

        // Bras et chemise passés devant le visage : ils y restent.
        var front = new bool[n];
        if (k.Front)
        {
            var body = m.Where(i => op[i] && V[i] > line && !shirt[i] && (P(i) < L * .5 || Math.Abs(Q(i)) > L * .6)); // sans le cou, qui relie le visage au torse
            var lb = m.Label(m.OpenCross(body, 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1);
            var arm = m.Where(i => shirt[i] || (lb[i] > 0 && size[lb[i]] > 60 && inside[lb[i]] < k.Arm * size[lb[i]])); var sl = m.Label(m.OpenCross(arm, 1), out var ss); arm = m.Where(i => sl[i] > 0 && ss[sl[i]] > 60);
            var wide = m.Dilate(arm, 3); front = m.Where(i => arm[i] || (wide[i] && op[i] && V[i] < .2));
        }
        // Ancienne tête : tout ce qui dépasserait derrière la nouvelle.
        var old = m.Where(i => op[i] && !shirt[i] && !front[i] && E(i) < 1.32 && P(i) < L * .22 && (P(i) < -L * .08 || Math.Abs(Q(i)) < L * .47)); // plus bas et plus loin, ce sont les épaules
        {
            // Seulement les morceaux de la tête elle-même : une main ou un bras posé à côté reste entier.
            var lb = m.Label(m.OpenCross(m.Where(i => op[i] && V[i] > line && !shirt[i]), 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1.2);
            var other = m.Dilate(m.Where(i => lb[i] > 0 && inside[lb[i]] < .5 * size[lb[i]] && P(i) > -L * .6), 3); old = m.Where(i => old[i] && (!other[i] || E(i) < .8));
        }
        // Le trait du col reste : il appartient à la chemise.
        var collar = m.Dilate(shirt, 3);
        // Tempes rasées d'Adam encore visibles près de la nuque : de la peau.
        for (int i = 0; i < n; i++) if (dark[i] && V[i] > .26 && E(i) < 1.7) Set(px, i, _c.Skin, AdamSkin, V[i]);
        for (int i = 0; i < n; i++) if (old[i] && !(collar[i] && V[i] < .1 && E(i) > 1)) px[i * 4 + 3] = 0;
        {
            // Miettes de l'ancienne tête, détachées du corps.
            var l = m.Label(m.Where(i => px[i * 4 + 3] > 40), out var z);
            for (int i = 0; i < n; i++) if (E(i) < 2 && (l[i] == 0 || z[l[i]] < 150)) px[i * 4 + 3] = 0;
        }

        FillBehind(px, m, old, m.Where(i => shirt[i] || skin[i]), L);
        var top = PlaceHead(w, h, k, cx, cy, ax, ay, 1.05);
        for (int i = 0; i < n; i++) if (P(i) > L * .56 || front[i]) top[i * 4 + 3] = 0;
        Pose.Over(px, top);
        return px;
    }
}
