namespace Sor4.Core.Characters;

/// <summary>Corps de Floyd (SOR4) : torse nu tatoué, pantalon sombre, ceinture verte, chaussures rouge et jaune. Ses bras de métal sont des images à part, jamais touchées.</summary>
public sealed partial class PhotoCharacter
{
    private static readonly (double V, double K)[] FloydSkin = { (.1, .16), (.3, .4), (.5, .66), (.83, 1), (.97, 1.12) }, FloydShoes = { (.1, .15), (.5, .55), (.7, .8), (.98, 1.1) },
        FloydBelt = { (.08, .2), (.27, .5), (.65, 1), (.8, 1.1) }, FloydTrousers = { (.02, .04), (.09, .62), (.15, 1), (.22, 1.2) };

    private byte[] PaintFloyd(byte[] o, int w, int h, Mark k)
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
            // Éclair orange du coup spécial : tout le dessin n'a qu'une couleur, la nouvelle tête la prend aussi.
            var flash = (byte[])o.Clone(); if (!head) return flash;
            var face = PlaceHead(w, h, k, cx, cy, ax, ay, 1.06);
            for (int i = 0; i < n; i++) if (P(i) < L * (k.Front ? .02 : Q(i) > L * .5 ? -.55 : Q(i) < 0 ? .35 : .02) && Q(i) > -L * (k.Front ? .75 : 1)) flash[i * 4 + 3] = 0;
            for (int i = 0; i < n; i++)
            {
                if (P(i) > L * .5) { face[i * 4 + 3] = 0; continue; }
                bool ink = Math.Max(face[i * 4], Math.Max(face[i * 4 + 1], face[i * 4 + 2])) < 70;
                face[i * 4] = (byte)(ink ? 0 : 212); face[i * 4 + 1] = (byte)(ink ? 0 : 126); face[i * 4 + 2] = (byte)(ink ? 0 : 36);
            }
            Pose.Over(flash, face); return flash;
        }

        // --- parties du dessin ---
        // Peau et chaussures ont les mêmes rouges : les chaussures se reconnaissent à leur jaune vif, puis aux morceaux voisins.
        var warm = m.Where(i => op[i] && V[i] > .22 && (H[i] is >= 20 and <= 56 ? S[i] > .6 : (H[i] < 20 || H[i] > 354) && S[i] > .82));
        var lw = m.Label(warm, out var zw); var yellow = PixelMask.CountIn(lw, zw.Length, i => H[i] is >= 40 and <= 54 && S[i] > .84 && V[i] > .85);
        var shoe = m.Where(i => lw[i] > 0 && yellow[lw[i]] > .12 * zw[lw[i]] && yellow[lw[i]] > 25);
        {
            // Le torse est le plus grand morceau sans jaune de chaussure ; de proche en proche, ce qui le touche est de la peau, le reste est une chaussure à l'ombre.
            int torso = 0; for (int j = 1; j < zw.Length; j++) if (yellow[j] <= .12 * zw[j] && (torso == 0 || zw[j] > zw[torso])) torso = j;
            var flesh = new bool[zw.Length]; if (torso > 0) flesh[torso] = true;
            for (int pass = 0; pass < 6 && torso > 0; pass++)
            {
                var reach = m.Dilate(m.Where(i => lw[i] > 0 && flesh[lw[i]]), 7); var near = PixelMask.CountIn(lw, zw.Length, i => reach[i]); bool more = false;
                for (int j = 1; j < zw.Length; j++) if (!flesh[j] && near[j] > 0 && !(yellow[j] > .12 * zw[j] && yellow[j] > 25)) { flesh[j] = true; more = true; }
                if (!more) break;
            }
            shoe = m.Where(i => lw[i] > 0 && !flesh[lw[i]] && (!head || E(i) > 1.6));
        }
        var skin = m.Where(i => warm[i] && !shoe[i]);
        var belt = m.Where(i => op[i] && H[i] is >= 85 and <= 155 && S[i] > .5 && V[i] > .1);
        var dark = m.Where(i => op[i] && !warm[i] && !belt[i] && V[i] is > .05 and < .24 && (S[i] < .5 || H[i] is >= 325 or <= 8));
        var dl = m.Label(m.OpenCross(dark, 1), out var dz);
        // Nattes et cheveux : mêmes teintes que le pantalon, mais en petits morceaux autour du crâne.
        var hair = new bool[n];
        if (head)
        {
            var near = PixelMask.CountIn(dl, dz.Length, i => E(i) < 2.5 && P(i) < L * .15); var body = m.Dilate(m.OpenCross(skin, 2), 3);
            var core = m.Where(i => dl[i] > 0 && dz[dl[i]] < 2600 && near[dl[i]] > .55 * dz[dl[i]]);
            bool Edge(int i) => body[i] && E(i) > .9;
            var wide = m.CloseCross(core, 6); hair = m.Where(i => core[i] || (wide[i] && op[i] && V[i] < .2 && !Edge(i)));
            var rim = m.Dilate(hair, 5); hair = m.Where(i => hair[i] || (rim[i] && op[i] && V[i] < .16 && !Edge(i)) || (belt[i] && E(i) < 1.8));
        }
        bool metal = PixelMask.Count(m.Where(i => op[i] && H[i] is >= 55 and <= 100 && S[i] < .3 && V[i] > .6)) > 500; double belly = 0;
        if (metal) { var b = Enumerable.Range(0, n).Where(i => belt[i] && !hair[i] && V[i] > .3).Select(i => i / w).OrderBy(v => v).ToList(); belly = b.Count > 40 ? b[b.Count / 10] : h; if (head) belly = Math.Min(belly, cy + L * 1.45); }
        var trousers = new bool[n];
        {
            // Semelles : petits morceaux sombres collés à une chaussure ; elles restent noires.
            var sole = m.Dilate(shoe, 13); var touch = PixelMask.CountIn(dl, dz.Length, i => sole[i]);
            var core = m.Where(i => dl[i] > 0 && dz[dl[i]] >= 60 && !hair[i] && i / w >= belly && !(dz[dl[i]] < 1500 && touch[dl[i]] > .55 * dz[dl[i]]));
            var wide = m.Dilate(core, 2); trousers = m.Where(i => wide[i] && op[i] && !hair[i] && !warm[i] && !belt[i] && V[i] is > .02 and < .24);
        }

        var px = (byte[])o.Clone();
        for (int i = 0; i < n; i++)
        {
            if (skin[i]) Set(px, i, _c.Skin, FloydSkin, H[i] < 20 || H[i] > 354 ? V[i] * .76 : H[i] < 27 ? V[i] * .9 : V[i]);
            else if (shoe[i]) Set(px, i, _c.Jacket, FloydShoes, H[i] < 20 || H[i] > 354 ? V[i] * .85 : V[i]);
            else if (belt[i]) Set(px, i, _c.Shirt, FloydBelt, V[i]);
            else if (trousers[i]) Set(px, i, _c.Trousers, FloydTrousers, V[i]);
        }
        if (!head) return px;

        // --- tête ---
        var front = new bool[n];
        if (k.Front)
        {
            var body = m.Where(i => op[i] && V[i] > .2 && !hair[i]);
            var lb = m.Label(m.OpenCross(body, 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1);
            var arm = m.Where(i => lb[i] > 0 && size[lb[i]] > 60 && inside[lb[i]] < k.Arm * size[lb[i]]);
            var wide = m.Dilate(arm, 3); front = m.Where(i => arm[i] || (wide[i] && op[i] && V[i] < .2 && !hair[i]));
        }
        var over = PlaceHead(w, h, k, cx, cy, ax, ay, 1.06);
        for (int i = 0; i < n; i++) if (P(i) > L * .58 || front[i]) over[i * 4 + 3] = 0;
        // Ce que la nouvelle tête ne couvre pas : les restes du visage partent, l'épaule et la nuque restent.
        var bare = m.Where(i => skin[i] && !front[i] && over[i * 4 + 3] <= 40); var bl = m.Label(m.OpenCross(bare, 1), out var bz); var keep = m.Dilate(m.Where(i => bl[i] > 0 && bz[bl[i]] > 1500 && E(i) > .95), 2);
        var old = m.Where(i => op[i] && !front[i] && !trousers[i] && !shoe[i] && (hair[i] || (H[i] is >= 285 and <= 345 && S[i] > .3 && V[i] > .25 && (k.Left ? -Q(i) : Q(i)) > L * .25 && P(i) < L * .1 && E(i) < 4.5) || (E(i) < 1.2 && P(i) < L * .42 && !(keep[i] && P(i) > -L * .25)))); var old0 = old;
        // Au canon, l'épaule est plus basse que le milieu de la tête : tout ce qui dépasse derrière est une natte.
        if (metal && k.Front) old = m.Where(i => old[i] || (op[i] && P(i) < L * .07 && E(i) < 4.5 && (k.Left ? -Q(i) : Q(i)) > L * .4));
        for (int i = 0; i < n; i++) if (old[i]) px[i * 4 + 3] = 0;
        {
            var l = m.Label(m.Where(i => px[i * 4 + 3] > 40), out var z); var lit = PixelMask.CountIn(l, z.Length, i => V[i] > .25);
            // Bouts de nattes éclairés par le canon, détachés derrière la tête.
            for (int i = 0; i < n; i++) if (E(i) < 4.5 && P(i) < L * .3 && (k.Left ? -Q(i) : Q(i)) > 0 && l[i] > 0 && z[l[i]] < 500) px[i * 4 + 3] = 0;
            for (int i = 0; i < n; i++) if (E(i) < 3 && (l[i] == 0 || z[l[i]] < 150 || (z[l[i]] < 600 && lit[l[i]] < .15 * z[l[i]]))) px[i * 4 + 3] = 0;
        }
        var fill = FillBehind(px, m, old0, m.Where(i => skin[i] && V[i] > .25), L);
        for (int i = 0; i < n; i++) if (fill[i]) Set(px, i, _c.Skin, FloydSkin, .5);
        {
            var solid = m.Where(i => px[i * 4 + 3] > 40); var air = m.Dilate(m.Where(i => old0[i] && !solid[i]), 3);
            for (int i = 0; i < n; i++) if (solid[i] && air[i] && !front[i] && (skin[i] || fill[i])) px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 0;
        }
        Pose.Over(px, over);
        return px;
    }
}
