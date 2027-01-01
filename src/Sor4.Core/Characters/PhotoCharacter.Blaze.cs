namespace Sor4.Core.Characters;

/// <summary>Corps féminin : celui de Blaze. Ses longs cheveux restent, recolorés ; la tête de la personne est posée devant.</summary>
public sealed partial class PhotoCharacter
{
    private static readonly (double V, double K)[] BlazeSkin = { (.6, .72), (.85, .9), (.95, 1), (1, 1.1) }, BlazeHair = { (.1, .25), (.3, .55), (.5, 1), (.6, 1.15) },
        BlazeJacket = { (.1, .3), (.22, .75), (.4, 1), (.75, 1.4) }, BlazeBoots = { (.1, .3), (.22, .6), (.4, .8), (.75, 1.2) }, BlazeRed = { (.25, .4), (.6, .75), (.8, 1), (1, 1.3) },
        BlazeEdge = { (.1, .2), (.3, .42), (.6, .68), (1, .88) }, BlazeShade = { (8, .72), (20, .86), (30, 1) };

    private byte[] PaintBlaze(byte[] o, int w, int h, Mark k)
    {
        int n = w * h; var m = new PixelMask(w, h); var H = new double[n]; var S = new double[n]; var V = new double[n];
        for (int i = 0; i < n; i++) (H[i], S[i], V[i]) = Hsv(o[i * 4], o[i * 4 + 1], o[i * 4 + 2]);
        bool Op(int i) => o[i * 4 + 3] > 40;
        double X(double x) => k.Left ? w - 1 - (x + Margin) : x + Margin;
        bool head = k.Crown != null && k.Chin != null;
        double x1 = 0, y1 = 0, x2 = 0, y2 = 0;
        if (head) { x1 = X(k.Crown![0]); y1 = k.Crown[1] + Margin; x2 = X(k.Chin![0]); y2 = k.Chin[1] + Margin; }
        (double X, double Y)? at = head ? ((x1 + x2) / 2, (y1 + y2) / 2) : k.Middle is { Length: 2 } c ? (X(c[0]), c[1] + Margin) : null;

        // Les ombres de la peau sont des points rouges sur fond orange : on juge la couleur moyenne, pas chaque point.
        var red0 = m.Where(i => Op(i) && (H[i] <= 11 || H[i] >= 350) && S[i] > .72 && V[i] > .25);
        var warm = m.Where(i => red0[i] || (Op(i) && H[i] is >= 11 and <= 40 && S[i] > .35 && V[i] >= .60));
        double[] r = m.BoxMean(i => o[i * 4], warm, 5), g = m.BoxMean(i => o[i * 4 + 1], warm, 5), b = m.BoxMean(i => o[i * 4 + 2], warm, 5); var tone = new double[n];
        var skin = m.Where(i => { if (!warm[i]) return false; var (hm, sm, vm) = Hsv(r[i], g[i], b[i]); tone[i] = hm; return sm < .86 && vm > .90 && hm is >= 5 and <= 40; });
        // Images éclairées par un coup : la peau tire sur le rose, le jaune pâle ou le vert d'eau, et le rouge sur le magenta.
        var pink = m.Where(i => !warm[i] && Op(i) && (H[i] <= 14 || H[i] >= 285) && S[i] > .25 && V[i] > .3);
        var glow = new bool[n];
        if (pink.Count(p => p) > 150)
        {
            for (int i = 0; i < n; i++)
            {
                if (!Op(i) || skin[i]) continue;
                if (warm[i]) { if (V[i] > .90 && (S[i] < .74 || (S[i] < .82 && H[i] is >= 7 and <= 40))) { skin[i] = true; tone[i] = 8; } continue; }
                bool pale = V[i] > .80 && S[i] < .35 && H[i] is >= 20 and <= 190;
                if (pale || (pink[i] && V[i] > .93 && S[i] < .68)) { skin[i] = true; tone[i] = S[i] > .45 ? 8 : 30; }
                else if (pink[i] || (H[i] >= 245 && H[i] < 285 && S[i] > .12 && V[i] > .35)) glow[i] = true;
            }
        }
        var red = m.Where(i => (warm[i] && !skin[i]) || glow[i]);
        var hair = m.Where(i => !warm[i] && Op(i) && H[i] is >= 10 and <= 34 && S[i] > .45 && V[i] is > .12 and < .60);
        var dark = m.Where(i => !hair[i] && Op(i) && S[i] < .45 && V[i] is > .1 and < .75);

        // Bord de la peau contre le trait noir : ses points rouges ou bruns, fins et isolés, sont de la peau à l'ombre, pas du tissu ni des cheveux.
        var redCore = m.OpenCross(red, 1); { var rl = m.Label(redCore, out var rs); redCore = m.Where(i => rl[i] > 0 && rs[rl[i]] >= 60); } var hl = m.Label(hair, out var hs); var solid = m.Where(i => skin[i] || redCore[i] || (hair[i] && hs[hl[i]] >= 40));
        var body = m.Nearest(solid);
        var edge = m.Where(i => !solid[i] && (red[i] || hair[i]) && body[i] is var j && j >= 0 && skin[j] && Math.Abs(j % w - i % w) <= 6 && Math.Abs(j / w - i / w) <= 6);

        // Panneaux sombres des bottes : loin de la tête et au contact du rouge.
        var boots = new bool[n];
        if (at is { } t)
        {
            var lb = m.Label(m.OpenCross(dark, 1), out var size); var sx = new double[size.Length]; var sy = new double[size.Length];
            for (int i = 0; i < n; i++) if (lb[i] > 0) { sx[lb[i]] += i % w; sy[lb[i]] += i / w; }
            for (int id = 1; id < size.Length; id++)
            {
                double dx = sx[id] / size[id] - t.X, dy = sy[id] / size[id] - t.Y; if (dx * dx + dy * dy <= 185 * 185) continue;
                var z = m.Where(i => lb[i] == id); var near = m.Dilate(z, 8); int all = 0, touch = 0;
                for (int i = 0; i < n; i++) if (near[i] && !z[i]) { all++; if (red[i]) touch++; }
                if (touch <= .10 * all) continue;
                var wide = m.Dilate(z); for (int i = 0; i < n; i++) if (wide[i] && dark[i]) boots[i] = true;
            }
        }
        // Éclairage bleu d'un coup : veste et cheveux changent de teinte d'une image à l'autre.
        var cloth = new bool[n]; var panel = new bool[n];
        if (k.Cold)
        {
            // Peau à l'ombre : orangée et peu saturée, alors que le tissu tire sur le rouge franc, le rose ou le mauve.
            for (int i = 0; i < n; i++) if (red[i] && H[i] is >= 9 and <= 45 && S[i] < .76 && V[i] > .68) { red[i] = false; skin[i] = true; tone[i] = S[i] > .55 ? 8 : 20; }
            // Points roses ou mauves isolés au milieu de la peau : de l'ombre, pas du tissu.
            var spots = m.Label(red, out var area); var beside = new int[area.Length]; var round = new int[area.Length];
            for (int i = 0; i < n; i++)
                if (spots[i] > 0) foreach (int j in new[] { i - 2, i + 2, i - 2 * w, i + 2 * w }) if (j >= 0 && j < n && spots[j] != spots[i] && Op(j)) { round[spots[i]]++; if (skin[j]) beside[spots[i]]++; }
            for (int i = 0; i < n; i++) if (spots[i] > 0 && area[spots[i]] < 150 && beside[spots[i]] > .6 * round[spots[i]]) { red[i] = false; skin[i] = true; tone[i] = 20; }

            var blue = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!Op(i) || skin[i] || edge[i] || red[i] || V[i] <= .1 || (H[i] is >= 40 and <= 75 && S[i] > .5)) continue;
                bool teal = H[i] is >= 165 and <= 235 && S[i] >= .42;
                bool strand = k.HairZone != null ? Inside(k.HairZone, k.Left ? w - 1 - i % w - Margin : i % w - Margin, i / w - Margin) : !teal && (S[i] < .42 || H[i] is >= 10 and <= 50);
                hair[i] = strand; blue[i] = !strand && (teal || S[i] < .42 && V[i] < .75);
            }
            var lb = m.Label(blue, out var size); var touch = new int[size.Length]; var rim = new int[size.Length]; var wide = m.Dilate(red, 6);
            for (int i = 0; i < n; i++) if (lb[i] > 0) { rim[lb[i]]++; if (wide[i]) touch[lb[i]]++; }
            // Semelles et panneaux des bottes : au contact du rouge, et jamais le plus grand morceau, qui est la veste.
            int coat = 0; for (int id = 1; id < size.Length; id++) if (coat == 0 || size[id] > size[coat]) coat = id;
            for (int i = 0; i < n; i++) if (lb[i] > 0) { if (lb[i] != coat && touch[lb[i]] > .2 * rim[lb[i]]) panel[i] = true; else cloth[i] = true; }
        }
        var px = (byte[])o.Clone();
        for (int i = 0; i < n; i++)
        {
            if (skin[i]) Set(px, i, _c.Skin, BlazeShade, tone[i]);
            else if (edge[i]) Set(px, i, _c.Skin, BlazeEdge, V[i]);
            else if (red[i]) Set(px, i, _c.Shirt, BlazeRed, V[i]);
            else if (cloth[i]) Set(px, i, _c.Jacket, BlazeJacket, V[i]);
            else if (panel[i]) Set(px, i, _c.Trousers, BlazeBoots, V[i]);
            else if (hair[i]) Set(px, i, _c.Hair, BlazeHair, V[i]);
            else if (dark[i] && !k.Cold) { if (boots[i]) Set(px, i, _c.Trousers, BlazeBoots, V[i]); else Set(px, i, _c.Jacket, BlazeJacket, V[i]); }
        }
        if (!head) return px;

        var view = ViewOf(k.View); var hm0 = _marks[view]; var img = _heads[view];
        double hx = (hm0.X2 - hm0.X1) * img.Width, hy = (hm0.Y2 - hm0.Y1) * img.Height, ax = x2 - x1, ay = y2 - y1, L = Math.Sqrt(ax * ax + ay * ay);
        var top = DrawHead(w, h, view, at!.Value.X + .5, at.Value.Y + .5, L * 1.06 / Math.Sqrt(hx * hx + hy * hy), Math.Atan2(ay, ax) - Math.Atan2(hy, hx));
        for (int i = 0; i < n; i++) if (((i % w - at.Value.X) * ax + (i / w - at.Value.Y) * ay) / L > L * .56) top[i * 4 + 3] = 0;
        Pose.Over(px, top);
        return px;
    }

    private static bool Inside(double[][] zone, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = zone.Length - 1; i < zone.Length; j = i++)
            if (zone[i][1] > y != zone[j][1] > y && x < (zone[j][0] - zone[i][0]) * (y - zone[i][1]) / (zone[j][1] - zone[i][1]) + zone[i][0]) inside = !inside;
        return inside;
    }
}
