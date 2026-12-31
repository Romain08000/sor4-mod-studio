namespace Sor4.Core.Characters;

/// <summary>Raccord de la tête au corps d'Axel : le cou dessiné avec la tête est gardé, prolongé jusqu'au torse et glissé sous le col ; la veste se referme derrière la nuque.</summary>
public sealed partial class PhotoCharacter
{
    private sealed partial class Pose
    {
        private byte[] Join(byte[] ra, bool[] vest, bool[] vest5, bool[] glove, bool[] glove73, bool[] arm, bool[] gone, bool[] locks, bool[] ribbon, bool[] keep,
            double[] p, double[] q, double[] e, HeadView view, double cx, double cy, double ax, double ay, double L)
        {
            var whole = (byte[])ra.Clone();
            var m = _m; var op = _op; double ux = ax / L, uy = ay / L; bool back = view == HeadView.Back, bent = view == HeadView.Down;
            double size = bent ? 1.04 : back ? 1.1 : 1.14; // taille de la tête par rapport à celle d'Axel
            bool[] W(Func<int, bool> f) => m.Where(f);

            // --- tête et cou dessinés ---
            var hm = _p._marks[view]; var img = _p._heads[view]; var px = cx; var py = cy;
            double hx = (hm.X2 - hm.X1) * img.Width, hy = (hm.Y2 - hm.Y1) * img.Height, hl = Math.Sqrt(hx * hx + hy * hy), scale = L * size / hl;
            if (!_k.Special)
            {
                // Taille constante d'une image à l'autre ; le menton bouge moins que le crâne.
                double k0 = 63 * size / hl, k1 = k0 * Math.Clamp(scale / k0, .95, 1.05), d = L * .5 * (1 - k1 / scale) * .5; px += ux * d; py += uy * d; scale = k1;
            }
            // Axel porte la tête en arrière et enfoncée dans les épaules ; posée sur ses seuls repères, la nouvelle flotte devant le col. Corps plié : elle reste sur ses repères.
            double nx = -uy, ny = ux, sink = bent ? 0 : back ? .05 : .01, rear = bent || back || view == HeadView.Front ? 0 : .09;
            px += (ux * sink + nx * rear) * L; py += (uy * sink + ny * rear) * L;
            // Axel avance le front et rentre le menton ; les têtes dessinées regardent droit devant.
            double tilt = view == HeadView.ThreeQuarter ? 9 * Math.PI / 180 : 0;
            byte[] Draw() => _p.DrawHead(_w, m.H, view, px + .5, py + .5, scale, Math.Atan2(ay, ax) - Math.Atan2(hy, hx) + tilt, _p.Necked(view));
            var ta = Draw();
            {
                // L'image du jeu s'arrête juste au-dessus des cheveux d'Axel : la tête descend un peu plutôt que d'être coupée.
                int top = 0; while (top < _n && ta[top * 4 + 3] < 128) top++;
                int cut = Margin + 2 - top / _w; if (cut > 0 && cut < L * .15 && uy > .5) { py += cut; sink += cut / L; ta = Draw(); }
            }
            if (_k.Tint is { Length: 3 } t) for (int i = 0; i < _n; i++) for (int c = 0; c < 3; c++) ta[i * 4 + c] = (byte)Math.Clamp(ta[i * 4 + c] * t[c], 0, 255);
            // Sous la mâchoire, qui remonte vers l'oreille, c'est le cou.
double ct = Math.Cos(tilt), st = Math.Sin(tilt), zoom = bent ? 1 : size;
            double P(int i) => ((p[i] - L * sink) * ct + (q[i] - L * rear) * st) / zoom; double Q(int i) => ((q[i] - L * rear) * ct - (p[i] - L * sink) * st) / zoom;
            var neck = W(i => P(i) > L * (back ? .3 : .53 - .36 * Math.Clamp((Q(i) + L * .02) / (L * .36), 0, 1)));

            // --- cou large comme celui d'Axel : de la nuque au col, derrière la tête dessinée ---
            var thick = new bool[_n];
            if (!_k.Short && !bent)
            {
                bool both = back || view == HeadView.Front; var drawn = W(i => ta[i * 4 + 3] > 128 && !neck[i]); var under = m.Dilate(drawn, Math.Max(2, (int)(L * .1)));
                // Entre la tête et le col, tout est de la peau : on avance vers la nuque jusqu'à toucher la veste.
                bool Collar(int i)
                {
                    for (int k = 1; k < L * .75; k++)
                    {
                        int x = (int)Math.Round(i % _w + nx * k), y = (int)Math.Round(i / _w + ny * k); if (x < 0 || y < 0 || x >= _w || y >= m.H) return false;
                        if (vest5[y * _w + x]) return true;
                    }
                    return false;
                }
                var near5 = m.Dilate(ribbon, 3); // sous le ruban du bandeau, c'est la veste
                thick = W(i =>
                {
                    double a = p[i] / L, b = (both ? Math.Abs(q[i]) : q[i]) / L; if (!op[i] || drawn[i] || a < -.12 || a > 1.05) return false;
                    if (!both && b > 0 && b < .95 && a > -.1 + .5 * Math.Max(0, b - .4) && !vest5[i] && !near5[i] && Collar(i)) return true;
                    if (a < .02) return false;
                    return b > -.05 && b < (both ? .24 : .36) + Math.Max(0, a - .1) * .75;
                });
                {
                    // Bords lissés, et seulement la peau qui touche la tête : pas de tache isolée sur la veste.
                    var t0 = m.Open(m.CloseCross(thick, 2), 5); var t1 = thick; var lb = m.Label(W(i => t0[i] && (t1[i] || !vest5[i]) && op[i] && !drawn[i]), out var z);
                    var by = m.Dilate(drawn, 3); var hit = PixelMask.CountIn(lb, z.Length, i => by[i]); thick = W(i => lb[i] > 0 && hit[lb[i]] > 4);
                }
                // La peau visible du cou d'Axel garde son relief ; ailleurs (cheveux, barbe), teinte unie.
                var own = m.Open(W(i => op[i] && H[i] is >= 5 and <= 27 && S[i] > .6 && V[i] > .35), 3);
                for (int i = 0; i < _n; i++) if (thick[i]) { neck[i] = true; Set(ta, i, _p._c.Skin, SkinRamp, under[i] ? .66 : own[i] ? Math.Max(.5, V[i]) : .9); ta[i * 4 + 3] = 255; }
            }

            if (!bent && !back)
            {
                // Trait de la mâchoire, du menton à l'oreille : sans lui, le visage se fond dans le cou et la tête paraît enfoncée.
                var skin = m.Dilate(W(i => neck[i] && ta[i * 4 + 3] > 128), 2);
                for (int i = 0; i < _n; i++) if (skin[i] && !neck[i] && ta[i * 4 + 3] > 128 && Q(i) < L * .3) { Paint(ta, i, Ink); ta[i * 4 + 3] = 255; }
            }

            // --- corps gardé : vêtement avec son trait, bras, torse ---
            var near = m.Grow(vest5, 9); var cloth = W(i => op[i] && !ribbon[i] && !locks[i] && (vest5[i] || (near[i] && (vest[i] || V[i] < .2))));
            { var lb = m.Label(cloth, out var z); cloth = W(i => lb[i] > 0 && z[lb[i]] >= 150); }
            var hand = W(i => glove73[i] && !(e[i] <= 2 && q[i] > 0 && p[i] < L * .5 && !arm[i])); // l'oreille dans l'ombre a la couleur des gants
            if (_k.ClearFront)
            {
                // Le cou d'Axel tient au torse et passerait pour un bras : on juge sans lui.
                var wedge = W(i => p[i] > -L * .25 && p[i] < L * .66 && q[i] > -L * .35 && q[i] < L * 1.2 && e[i] <= 2.4);
                var a0 = arm; var lb = m.Label(m.Open(W(i => a0[i] && !wedge[i] && op[i] && V[i] > .25), 7), out var z); var far = PixelMask.CountIn(lb, z.Length, i => e[i] > 1.7);
                arm = m.Grow(W(i => lb[i] > 0 && far[lb[i]] >= 700), 9); var a1 = arm; arm = W(i => a1[i] && a0[i] && !wedge[i]);
            }
            // Une épaule levée devant le visage y reste ; un simple bout de col passe derrière le menton.
            bool shoulder = PixelMask.Count(W(i => vest5[i] && e[i] < .75)) > L * L * .06;
            var old = W(i => op[i] && !cloth[i] && (gone[i] || (p[i] < L * .66 && !arm[i] && !hand[i] && (e[i] <= 1.5 || (e[i] <= (_k.ClearFront ? 2.3 : 1.9) && q[i] > -L * .2 && H[i] is >= 5 and <= 62 && S[i] > .5)))));
            {
                // Miettes : ce qui ne tient plus au corps une fois l'ancienne tête partie.
                var lb = m.Label(m.OpenCross(W(i => op[i] && !old[i]), 1), out var z); var big = m.Dilate(W(i => lb[i] > 0 && z[lb[i]] >= 400), 2);
                old = W(i => old[i] || (op[i] && !big[i] && e[i] <= 2.8));
                // Reste de peau entre l'ancien cou et le col.
                lb = m.Label(W(i => op[i] && !old[i] && !cloth[i]), out z); var by = m.Grow(old, 5); var hit = PixelMask.CountIn(lb, z.Length, i => by[i]);
                old = W(i => old[i] || (lb[i] > 0 && z[lb[i]] < 260 && hit[lb[i]] > 0 && e[i] <= 2.8));
            }
            {
                // Oreille, nuque et mèches d'Axel restées derrière la nouvelle tête : des morceaux presque entiers dans cette zone, sans lien avec un bras.
                var nape = W(i => p[i] > -L * .5 && p[i] < L * .62 && q[i] > 0 && q[i] < L * 1.2 && e[i] <= 2.6);
                var lb = m.Label(m.OpenCross(W(i => op[i] && !old[i] && !vest5[i] && !(hand[i] && !nape[i]) && V[i] > .2), 1), out var z); var inside = PixelMask.CountIn(lb, z.Length, i => nape[i]);
                var crumb = m.Dilate(W(i => lb[i] > 0 && inside[lb[i]] > .6 * z[lb[i]]), 2); old = W(i => old[i] || (crumb[i] && op[i] && !vest5[i] && (nape[i] || !cloth[i])));
            }
            var body = W(i => op[i] && !old[i]);
            var flesh = W(i => body[i] && H[i] is >= 8 and <= 30 && S[i] > .6 && V[i] > .5 && !hand[i]);
            // Col fermé (dos, profil) : aucun torse visible sous le menton, le cou s'arrête au col.
            bool open = PixelMask.Count(W(i => flesh[i] && p[i] > L * .5 && p[i] < L * 1.2 && Math.Abs(q[i]) < (arm[i] ? L * .35 : L * .7))) > 40;
            double low = _k.Short ? .55 : open ? 1.05 : .52;
            var head = W(i => ta[i * 4 + 3] > 128 && (!neck[i] || p[i] < L * low && (op[i] || p[i] < L * .6) && !(ribbon[i] && p[i] > L * .5)));
            if (!shoulder) { var b0 = body; body = W(i => b0[i] && !(cloth[i] && head[i] && !neck[i])); }

            if (PixelMask.Any(thick))
            {
                var lb = m.Label(W(i => cloth[i] && body[i] && vest5[i]), out var z); var by = m.Dilate(thick, 2); var hit = PixelMask.CountIn(lb, z.Length, i => by[i]); var b0 = body;
                var chip = W(i => lb[i] > 0 && z[lb[i]] < L * L * .014 && hit[lb[i]] > 3); body = W(i => b0[i] && !chip[i]);
                for (int i = 0; i < _n; i++) if (chip[i]) { thick[i] = neck[i] = head[i] = old[i] = true; Set(ta, i, _p._c.Skin, SkinRamp, .66); ta[i * 4 + 3] = 255; }
            }

            // --- veste refermée derrière la nuque, là où les cheveux la cachaient ---
            var all = W(i => body[i] || head[i]); var closed = m.CloseDisc(all, L * .34); var full = m.FillHoles(all); var shut = m.FillHoles(W(i => closed[i] || all[i])); var reach = m.Grow(old, 7);
            var fill = W(i => !all[i] && reach[i] && e[i] <= 2.8 && ((closed[i] && p[i] > L * .1) || (full[i] && op[i])) || (!all[i] && ribbon[i] && (closed[i] || shut[i])));
            // La veste ne remonte pas le long du visage.
            if (view == HeadView.ThreeQuarter) { var f0 = fill; fill = W(i => f0[i] && !(p[i] < L * .22 && e[i] <= 1.7)); }
            var f = new byte[_n * 4];
            var source = W(i => body[i] && (vest5[i] || flesh[i])); var lining = new bool[_n];
            // Ruban posé sur le dos : la veste continue dessous, dans sa teinte éclairée.
            var lit = W(i => body[i] && vest5[i] && V[i] > .42); var over = W(i => fill[i] && ribbon[i] && (e[i] > 1.2 || p[i] > L * .5)); int[]? clear = PixelMask.Count(lit) > 200 ? m.Nearest(lit) : null;
            if (PixelMask.Any(source)) { var to = m.Nearest(source); for (int i = 0; i < _n; i++) if (fill[i]) { lining[i] = to[i] >= 0 && !flesh[to[i]]; Paint(f, i, over[i] ? Median(ra, clear ?? to, i, clear == null ? 6 : 12, 1) : Median(ra, to, i, 6, .8)); f[i * 4 + 3] = 255; } }
            {
                // Le trait du cou s'efface là où il touche la peau du torse ou des épaules.
                var by = m.Dilate(W(i => flesh[i] || thick[i]), 5); bool Dark(int i) => ta[i * 4] < 110 && ta[i * 4 + 1] < 80;
                var ink = W(i => head[i] && neck[i] && by[i] && p[i] > L * .2 && Dark(i)); ink = m.Grow(ink, 3);
                var plain = W(i => head[i] && neck[i] && !ink[i] && !Dark(i));
                if (PixelMask.Any(plain)) { var to = m.Nearest(plain); var t0 = (byte[])ta.Clone(); for (int i = 0; i < _n; i++) if (ink[i] && head[i] && neck[i]) { Paint(ta, i, Median(t0, to, i, 2, 1)); ta[i * 4 + 3] = 255; } }
            }
            for (int i = 0; i < _n; i++) { if (!head[i] && neck[i]) ta[i * 4 + 3] = 0; if (!body[i]) ra[i * 4 + 3] = 0; }
            Over(f, ta); Over(f, ra);

            // --- trait noir du nouveau contour, aux bords adoucis comme ceux du jeu ---
            var touch = m.Grow(W(i => old[i] || fill[i] || (head[i] && neck[i])), 5); var face = W(i => head[i] && !neck[i]);
            var vis = W(i => f[i * 4 + 3] > 128); var dense = m.BoxCount(vis, 7); var v1 = vis;
            for (int i = 0; i < _n; i++) if (touch[i] && !face[i] && v1[i] && dense[i] < 22) f[i * 4 + 3] = 0;
            vis = W(i => f[i * 4 + 3] > 128); var rim = m.Dilate(W(i => !vis[i]), 2); var beside = m.Dilate(W(i => lining[i] && !ribbon[i]), 2); var meat = m.Dilate(flesh, 3);
            for (int i = 0; i < _n; i++)
                if (vis[i] && touch[i] && !face[i] && (rim[i] || (beside[i] && head[i] && !fill[i] && !meat[i] && p[i] < L * .75))) { Paint(f, i, Ink); f[i * 4 + 3] = 255; }
            // Trait entre le cou et le col : celui du jeu quand il existe, sinon un trait fin.
            var hem = m.Dilate(W(i => body[i] && vest5[i]), 2); var edge = m.Dilate(W(i => body[i] && vest5[i]), 6);
            for (int i = 0; i < _n; i++) if (thick[i] && head[i] && !body[i] && !face[i] && vis[i] && (hem[i] || (edge[i] && V[i] < .2))) Paint(f, i, Ink);
            dense = m.BoxCount(vis, 3);
            for (int i = 0; i < _n; i++)
                if (!vis[i] && touch[i] && dense[i] > 0) { int a = dense[i] * 255 / 9; if (a > f[i * 4 + 3]) { Paint(f, i, Ink); f[i * 4 + 3] = (byte)a; } }
            Mend(f, whole, vest, glove, ribbon, e);
            Clean(f);
            return f;
        }
    }

    private readonly Dictionary<HeadView, Textures.RgbaImage> _necked = new();

    /// <summary>Tête dont le cou descend plus bas : le trait qui le fermait disparaît, sa couleur continue vers le torse.</summary>
    private Textures.RgbaImage Necked(HeadView view)
    {
        lock (_necked)
        {
            if (_necked.TryGetValue(view, out var done)) return done;
            var img = _heads[view]; var k = _marks[view]; int w = img.Width, h = img.Height, extra = h / 2; double len = (k.Y2 - k.Y1) * h;
            var px = new byte[w * (h + extra) * 4]; Buffer.BlockCopy(img.Pixels, 0, px, 0, img.Pixels.Length);
            int from = (int)(k.Y2 * h + len * (view == HeadView.Back ? -.12 : .04)), line = (int)(len * .035);
            bool Dark(int o) => Math.Max(px[o], Math.Max(px[o + 1], px[o + 2])) < 90;
            var last = new int[w]; int left = -1, right = -1;
            for (int x = 0; x < w; x++)
            {
                int y = h - 1; while (y >= from && img.Pixels[(y * w + x) * 4 + 3] < 200) y--;
                last[x] = y >= from ? y : -1; if (last[x] >= 0) { if (left < 0) left = x; right = x; }
            }
            if (left >= 0)
            {
                int half = (left + right) / 2, my = Math.Max(from, last[half]); while (my > from && Dark((my * w + half) * 4)) my--; int mid = (Math.Max(from, my - line) * w + half) * 4;
                for (int x = left; x <= right; x++)
                {
                    if (last[x] < 0) continue;
                    int y = last[x]; while (y > from && Dark((y * w + x) * 4)) y--; y = Math.Max(from, y - line);
                    int s = (y * w + Math.Clamp(x, left + 2 * line, Math.Max(left + 2 * line, right - 2 * line))) * 4; if (Dark(s) || px[s + 3] < 200) s = mid;
                    var c = (px[s], px[s + 1], px[s + 2]);
                    for (int v = y; v < h + extra; v++) { int o = (v * w + x) * 4; (px[o], px[o + 1], px[o + 2]) = c; px[o + 3] = 255; }
                }
            }
            return _necked[view] = new(w, h + extra, px, premultiplied: false);
        }
    }
}
