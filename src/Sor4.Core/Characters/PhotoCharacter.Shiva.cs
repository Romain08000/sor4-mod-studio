namespace Sor4.Core.Characters;

/// <summary>Corps de Shiva (SOR4) : torse nu, kimono sombre, corde claire à la taille, poignets et chevilles rouges. Sa longue chevelure bleu nuit part avec la tête ; tête cachée, elle est recolorée.</summary>
public sealed partial class PhotoCharacter
{
    private static readonly (double V, double K)[] ShivaSkin = { (.2, .25), (.6, .55), (.88, .76), (.94, 1), (1, 1.06) }, ShivaKimono = { (.05, .1), (.12, .5), (.17, .7), (.22, 1), (.3, 1.15) },
        ShivaRope = { (.3, .4), (.6, .7), (.88, 1), (1, 1.08) }, ShivaRed = { (.2, .25), (.6, .72), (.82, 1), (1, 1.15) }, ShivaHair = { (.05, .25), (.12, .7), (.19, 1), (.28, 1.2) };

    private byte[] PaintShiva(byte[] o, int w, int h, Mark k)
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

        // --- parties du dessin ---
        // L'ombre de la peau est rouge orangé, moins vive que le rouge franc des poignets ; les traits entre les deux suivent la zone la plus proche.
        var warm = m.Where(i => op[i] && V[i] > .3 && (H[i] <= 50 || H[i] > 335) && S[i] > (H[i] is >= 9 and <= 50 ? .5 : .72));
        var pure = m.OpenCross(m.Where(i => warm[i] && (H[i] > 335 || H[i] < 3) && S[i] > .9 && V[i] > .6), 1); var flesh = m.Where(i => warm[i] && (H[i] is >= 12 and <= 50 || (S[i] < .86 && V[i] > .8)));
        {
            var l = m.Label(pure, out var z); pure = m.Where(i => l[i] > 0 && z[l[i]] >= 12);
        }
        var kin = m.Nearest(m.Where(i => pure[i] || flesh[i])); var red = m.Where(i => warm[i] && !flesh[i] && kin[i] >= 0 && pure[kin[i]]); var skin = m.Where(i => warm[i] && !red[i]);
        var rope = m.Where(i => op[i] && V[i] > .34 && !skin[i] && !red[i]);
        // Cheveux bleu nuit et kimono violacé se touchent : on part des teintes sûres, le reste suit la plus proche.
        var dark = m.Where(i => op[i] && V[i] is > .055 and <= .34 && !skin[i] && !red[i]);
        var blue = m.OpenCross(m.Where(i => dark[i] && H[i] is >= 188 and <= 247 && S[i] > .4), 1); var plum = m.OpenCross(m.Where(i => dark[i] && (H[i] is >= 256 and <= 350 && S[i] > .15 || S[i] < .16) && V[i] > .12), 1);
        {
            var l = m.Label(blue, out var z); blue = m.Where(i => l[i] > 0 && z[l[i]] >= 14); l = m.Label(plum, out z); plum = m.Where(i => l[i] > 0 && z[l[i]] >= 14);
        }
        var side = m.Nearest(m.Where(i => blue[i] || plum[i]));
        // Le trait du corps est du même bleu nuit : une mèche est plus épaisse qu'un trait, ou tout près d'une vraie mèche.
        var thick = m.Dilate(m.OpenCross(m.Where(i => dark[i] && side[i] >= 0 && blue[side[i]]), 3), 7);
        var hair = m.Where(i => dark[i] && side[i] >= 0 && blue[side[i]] && thick[i]); bool[] cloth;
        {
            // Le bord sombre de la peau n'est pas du tissu : il faut un vrai morceau de kimono tout près.
            var l = m.Label(plum, out var z); cloth = m.Dilate(m.Where(i => l[i] > 0 && z[l[i]] >= 45), 3);
        }
        var kimono = m.Where(i => dark[i] && !hair[i] && V[i] > .09 && cloth[i] && !(H[i] <= 30 && S[i] > .6));

        var px = (byte[])o.Clone();
        for (int i = 0; i < n; i++)
        {
            if (skin[i]) Set(px, i, _c.Skin, ShivaSkin, V[i]);
            else if (red[i]) Set(px, i, _c.Trousers, ShivaRed, V[i]);
            else if (rope[i]) Set(px, i, _c.Shirt, ShivaRope, V[i]);
            else if (hair[i]) Set(px, i, _c.Hair, ShivaHair, V[i]);
            else if (kimono[i]) Set(px, i, _c.Jacket, ShivaKimono, V[i]);
        }
        if (!head) return px;

        // --- tête ---
        var bodyCore = m.OpenCross(m.Where(i => skin[i] || red[i] || rope[i] || kimono[i]), 2); var skirt = m.Dilate(bodyCore, 3);
        bool Edge(int i) => skirt[i] && E(i) >= .9;
        {
            var l = m.Label(m.Dilate(hair, 3), out var z); var near = PixelMask.CountIn(l, z.Length, i => hair[i] && E(i) < 3); var h0 = hair; hair = m.Where(i => h0[i] && l[i] > 0 && near[l[i]] > 40);
            var wide = m.CloseCross(hair, 6); var h1 = hair; hair = m.Where(i => h1[i] || (wide[i] && op[i] && V[i] < .16 && !kimono[i] && !Edge(i)));
            var rim = m.Dilate(hair, 5); var h2 = hair; hair = m.Where(i => h2[i] || (rim[i] && op[i] && V[i] < .1 && !Edge(i)));
        }
        var front = new bool[n];
        if (k.Front)
        {
            // Bras ou jambe passé devant le visage.
            // Le bandeau du front n'est pas un bras : petit morceau rouge entièrement dans la tête.
            var bl = m.Label(red, out var bz); var bin = PixelMask.CountIn(bl, bz.Length, i => E(i) < 1.1); var band = m.Where(i => bl[i] > 0 && bin[bl[i]] > .7 * bz[bl[i]] && bz[bl[i]] < 700);
            var body = m.Where(i => (skin[i] || (red[i] && !band[i]) || kimono[i]) && !hair[i]);
            var lb = m.Label(m.OpenCross(body, 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1);
            var arm = m.Where(i => lb[i] > 0 && size[lb[i]] > 60 && inside[lb[i]] < k.Arm * size[lb[i]]);
            var wide = m.Dilate(arm, 3); front = m.Where(i => arm[i] || (wide[i] && op[i] && V[i] < .2 && !hair[i]));
        }
        var old = m.Where(i => op[i] && !front[i] && (hair[i] || (!kimono[i] && E(i) < 1.12 && P(i) < L * .32)));
        {
            // Une main posée à côté de la tête reste entière ; le bandeau, lui, part avec elle.
            var lb = m.Label(m.OpenCross(m.Where(i => (skin[i] || red[i]) && !hair[i]), 1), out var size); var inside = PixelMask.CountIn(lb, size.Length, i => E(i) < 1.1);
            var other = m.Dilate(m.Where(i => lb[i] > 0 && size[lb[i]] > 120 && inside[lb[i]] < .4 * size[lb[i]]), 3); var o0 = old; old = m.Where(i => o0[i] && (hair[i] || !other[i] || E(i) < .75));
        }
        // Le flou autour des mèches part avec elles ; celui du corps reste.
        var haze = m.Dilate(old, 4); var own = m.Dilate(m.Where(i => op[i] && !old[i]), 2);
        for (int i = 0; i < n; i++) if (old[i] || (haze[i] && !op[i] && !own[i])) px[i * 4 + 3] = 0;
        {
            var l = m.Label(m.Where(i => px[i * 4 + 3] > 40), out var z); var lit = PixelMask.CountIn(l, z.Length, i => V[i] > .15);
            for (int i = 0; i < n; i++) if (E(i) < 3.5 && (l[i] == 0 || z[l[i]] < 150 || (z[l[i]] < 600 && lit[l[i]] < .15 * z[l[i]]))) px[i * 4 + 3] = 0;
        }
        {
            // Bouts de mèches détachés, même loin de la tête : petits, sombres et collés à l'ancienne chevelure.
            var l = m.Label(m.Where(i => px[i * 4 + 3] > 40), out var z); var lit = PixelMask.CountIn(l, z.Length, i => V[i] > .15); var by = m.Dilate(old, 6); var near = PixelMask.CountIn(l, z.Length, i => by[i]);
            for (int i = 0; i < n; i++) if (l[i] > 0 && z[l[i]] < 600 && near[l[i]] > 0 && lit[l[i]] < .3 * z[l[i]]) px[i * 4 + 3] = 0;
        }
        {
            // Mèches fines : du noir ou du bleu nuit trop loin de la peau et du tissu pour être leur trait.
            var trait = m.Dilate(bodyCore, 6); var lone = m.Where(i => px[i * 4 + 3] > 0 && !front[i] && E(i) < 6 && !trait[i] && V[i] < .3 && !kimono[i]);
            for (int i = 0; i < n; i++) if (lone[i]) { px[i * 4 + 3] = 0; old[i] = true; }
        }
        var limb = Reconnect(px, m, old, skin, cx + ux * L * .62, cy + uy * L * .62, L);
        var shape = m.Where(i => ((skin[i] && V[i] > .5) || kimono[i]) && !limb[i] && px[i * 4 + 3] > 40); var from = m.Nearest(shape); var before = (byte[])px.Clone(); var fill = FillBehind(px, m, old, shape, L);
        for (int i = 0; i < n; i++)
        {
            if (!fill[i]) continue;
            if (from[i] >= 0 && kimono[from[i]]) Set(px, i, _c.Jacket, ShivaKimono, .2);
            else if (P(i) > -L * .1 && E(i) < 2) Set(px, i, _c.Skin, ShivaSkin, .88);
            else { fill[i] = false; for (int c = 0; c < 4; c++) px[i * 4 + c] = before[i * 4 + c]; }
        }
        {
            // Dos, nuque et épaule cachés par la chevelure : on referme la silhouette entre le corps visible et le cou.
            double nx = cx + ux * L * .5, ny = cy + uy * L * .5; var core = m.OpenCross(m.Where(i => px[i * 4 + 3] > 40 && !front[i]), 3);
            var hull = m.CloseDisc(m.Where(i => core[i] || Math.Pow(i % w - nx, 2) + Math.Pow(i / w - ny, 2) < L * L * .05), L * .75);
            var back = m.Where(i => old[i] && hull[i] && px[i * 4 + 3] <= 40 && (P(i) > L * .12 || (Math.Abs(Q(i)) > L * .6 && P(i) > -L * .5)));
            var near = m.Nearest(m.Where(i => shape[i]));
            for (int i = 0; i < n; i++)
            {
                if (!back[i] || near[i] < 0) continue;
                px[i * 4 + 3] = 255; fill[i] = true; if (kimono[near[i]]) Set(px, i, _c.Jacket, ShivaKimono, .2); else Set(px, i, _c.Skin, ShivaSkin, .88);
            }
        }
        {
            // Les traits de mèches restés au milieu de la peau refaite s'effacent, puis on retrace le bord.
            var solid = m.Where(i => px[i * 4 + 3] > 40); var air = m.Dilate(m.Where(i => old[i] && !solid[i]), 3);
            var stray = m.Where(i => solid[i] && !fill[i] && !front[i] && V[i] < .2 && !kimono[i]); var by = m.Dilate(fill, 3);
            for (int i = 0; i < n; i++) if (stray[i] && by[i] && !air[i] && from[i] >= 0 && !kimono[from[i]]) Set(px, i, _c.Skin, ShivaSkin, .88);
            for (int i = 0; i < n; i++) if (solid[i] && air[i] && !front[i]) px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 0;
        }
        var over = PlaceHead(w, h, k, cx, cy, ax, ay, 1.08);
        for (int i = 0; i < n; i++) if (P(i) > L * .58 || front[i]) over[i * 4 + 3] = 0;
        Pose.Over(px, over);
        return px;
    }
}
