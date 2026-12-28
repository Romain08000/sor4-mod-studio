namespace Sor4.Core.Characters;

/// <summary>Opérations sur des masques (un booléen par pixel) d'une image de taille fixe.</summary>
internal sealed class PixelMask
{
    public PixelMask(int width, int height) { W = width; H = height; N = width * height; }
    public int W { get; }
    public int H { get; }
    public int N { get; }

    public bool[] Where(Func<int, bool> test) { var r = new bool[N]; for (int i = 0; i < N; i++) r[i] = test(i); return r; }
    public static bool Any(bool[] m) => Array.IndexOf(m, true) >= 0;
    public static int Count(bool[] m) { int n = 0; foreach (bool b in m) if (b) n++; return n; }

    /// <summary>Nombre de pixels vrais dans le carré de côté <paramref name="side"/> autour de chaque pixel.</summary>
    public int[] BoxCount(bool[] m, int side)
    {
        int r = side / 2; var line = new int[N]; var res = new int[N];
        for (int y = 0; y < H; y++)
        {
            int s = 0, o = y * W;
            for (int x = 0; x < Math.Min(r, W); x++) if (m[o + x]) s++;
            for (int x = 0; x < W; x++) { if (x + r < W && m[o + x + r]) s++; if (x - r - 1 >= 0 && m[o + x - r - 1]) s--; line[o + x] = s; }
        }
        for (int x = 0; x < W; x++)
        {
            int s = 0;
            for (int y = 0; y < Math.Min(r, H); y++) s += line[y * W + x];
            for (int y = 0; y < H; y++) { if (y + r < H) s += line[(y + r) * W + x]; if (y - r - 1 >= 0) s -= line[(y - r - 1) * W + x]; res[y * W + x] = s; }
        }
        return res;
    }

    /// <summary>Élargit (carré de côté <paramref name="side"/>).</summary>
    public bool[] Grow(bool[] m, int side) { var c = BoxCount(m, side); return Where(i => c[i] > 0); }

    /// <summary>Retire tout ce qui est plus fin que <paramref name="side"/> (érosion puis élargissement).</summary>
    public bool[] Open(bool[] m, int side)
    {
        var c = BoxCount(Where(i => !m[i]), side);
        return Grow(Where(i => c[i] == 0), side);
    }

    /// <summary>Moyenne locale d'une valeur, sur les seuls pixels du masque.</summary>
    public double[] BoxMean(Func<int, double> value, bool[] on, int side)
    {
        int r = side / 2; var line = new double[N]; var res = new double[N]; var n = BoxCount(on, side);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            { double s = 0; for (int k = Math.Max(0, x - r); k <= Math.Min(W - 1, x + r); k++) if (on[y * W + k]) s += value(y * W + k); line[y * W + x] = s; }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            { double s = 0; for (int k = Math.Max(0, y - r); k <= Math.Min(H - 1, y + r); k++) s += line[k * W + x]; int i = y * W + x; res[i] = n[i] > 0 ? s / n[i] : 0; }
        return res;
    }

    /// <summary>Élargit en croix, <paramref name="times"/> fois.</summary>
    public bool[] Dilate(bool[] m, int times = 1)
    {
        var a = m;
        for (int t = 0; t < times; t++)
        {
            var s = a;
            a = Where(i => s[i] || (i % W > 0 && s[i - 1]) || (i % W < W - 1 && s[i + 1]) || (i >= W && s[i - W]) || (i < N - W && s[i + W]));
        }
        return a;
    }

    /// <summary>Rétrécit en croix, <paramref name="times"/> fois ; le bord de l'image compte comme vide.</summary>
    public bool[] Erode(bool[] m, int times = 1)
    {
        var a = m;
        for (int t = 0; t < times; t++)
        {
            var s = a;
            a = Where(i => s[i] && i % W > 0 && s[i - 1] && i % W < W - 1 && s[i + 1] && i >= W && s[i - W] && i < N - W && s[i + W]);
        }
        return a;
    }

    public bool[] OpenCross(bool[] m, int times) => Dilate(Erode(m, times), times);
    public bool[] CloseCross(bool[] m, int times) => Erode(Dilate(m, times), times);

    /// <summary>Numérote les taches (voisins en croix) à partir de 1 ; <paramref name="sizes"/>[n] = taille de la tache n.</summary>
    public int[] Label(bool[] m, out int[] sizes)
    {
        var lb = new int[N]; var size = new List<int> { 0 }; var stack = new Stack<int>();
        for (int s = 0; s < N; s++)
        {
            if (!m[s] || lb[s] != 0) continue;
            int id = size.Count, n = 0; lb[s] = id; stack.Push(s);
            while (stack.Count > 0)
            {
                int i = stack.Pop(), x = i % W; n++;
                void Go(int j) { if (m[j] && lb[j] == 0) { lb[j] = id; stack.Push(j); } }
                if (x > 0) Go(i - 1); if (x < W - 1) Go(i + 1); if (i >= W) Go(i - W); if (i < N - W) Go(i + W);
            }
            size.Add(n);
        }
        sizes = size.ToArray();
        return lb;
    }

    /// <summary>Pixels de <paramref name="m"/> comptés par tache.</summary>
    public static int[] CountIn(int[] labels, int count, Func<int, bool> m)
    { var r = new int[count]; for (int i = 0; i < labels.Length; i++) if (labels[i] > 0 && m(i)) r[labels[i]]++; return r; }

    /// <summary>Bouche les trous entièrement entourés.</summary>
    public bool[] FillHoles(bool[] m)
    {
        var lb = Label(Where(i => !m[i]), out var sizes); var open = new bool[sizes.Length];
        for (int x = 0; x < W; x++) { open[lb[x]] = true; open[lb[(H - 1) * W + x]] = true; }
        for (int y = 0; y < H; y++) { open[lb[y * W]] = true; open[lb[y * W + W - 1]] = true; }
        return Where(i => m[i] || !open[lb[i]]);
    }

    /// <summary>Pour chaque pixel, l'indice du pixel du masque le plus proche (-1 si le masque est vide).</summary>
    public int[] Nearest(bool[] m)
    {
        var near = new int[N]; Array.Fill(near, -1);
        for (int i = 0; i < N; i++) if (m[i]) near[i] = i;
        void Try(int i, int j)
        {
            int c = near[j]; if (c < 0) return;
            long D(int k) { long dx = i % W - k % W, dy = i / W - k / W; return dx * dx + dy * dy; }
            if (near[i] < 0 || D(c) < D(near[i])) near[i] = c;
        }
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++) { int i = y * W + x; if (x > 0) Try(i, i - 1); if (y > 0) { Try(i, i - W); if (x > 0) Try(i, i - W - 1); if (x < W - 1) Try(i, i - W + 1); } }
                for (int x = W - 2; x >= 0; x--) Try(y * W + x, y * W + x + 1);
            }
            for (int y = H - 1; y >= 0; y--)
            {
                for (int x = W - 1; x >= 0; x--) { int i = y * W + x; if (x < W - 1) Try(i, i + 1); if (y < H - 1) { Try(i, i + W); if (x > 0) Try(i, i + W - 1); if (x < W - 1) Try(i, i + W + 1); } }
                for (int x = 1; x < W; x++) Try(y * W + x, y * W + x - 1);
            }
        }
        return near;
    }

    /// <summary>Referme les creux plus étroits que deux fois <paramref name="radius"/> (disque).</summary>
    public bool[] CloseDisc(bool[] m, double radius)
    {
        double r2 = radius * radius; bool Far(int[] near, int i) { if (near[i] < 0) return true; double dx = i % W - near[i] % W, dy = i / W - near[i] / W; return dx * dx + dy * dy > r2; }
        var a = Nearest(m); var wide = Where(i => !Far(a, i)); var b = Nearest(Where(i => !wide[i])); return Where(i => m[i] || (wide[i] && Far(b, i)));
    }

    /// <summary>Remplace les pixels de <paramref name="target"/> par la couleur moyenne de leurs voisins valables.</summary>
    public void Smooth(byte[] rgba, bool[] target, bool[] valid, double sigma)
    {
        int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int i = 0; i < N; i++) if (target[i]) { x0 = Math.Min(x0, i % W); x1 = Math.Max(x1, i % W); y0 = Math.Min(y0, i / W); y1 = Math.Max(y1, i / W); }
        if (x1 < 0) return;
        int r = (int)(4 * sigma + 0.5); var g = new double[r + 1];
        for (int i = 0; i <= r; i++) g[i] = Math.Exp(-i * i / (2 * sigma * sigma));
        int w = x1 - x0 + 1, top = Math.Max(0, y0 - r), h = Math.Min(H - 1, y1 + r) - top + 1; var line = new double[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double a = 0, b = 0, c = 0, n = 0;
                for (int k = Math.Max(0, x0 + x - r); k <= Math.Min(W - 1, x0 + x + r); k++)
                { int i = (top + y) * W + k; if (!valid[i]) continue; double q = g[Math.Abs(k - x0 - x)]; a += q * rgba[i * 4]; b += q * rgba[i * 4 + 1]; c += q * rgba[i * 4 + 2]; n += q; }
                int o = (y * w + x) * 4; line[o] = a; line[o + 1] = b; line[o + 2] = c; line[o + 3] = n;
            }
        int[]? near = null; var res = new List<(int, byte, byte, byte)>();
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int i = y * W + x; if (!target[i]) continue;
                double a = 0, b = 0, c = 0, n = 0;
                for (int k = Math.Max(0, y - r); k <= Math.Min(H - 1, y + r); k++)
                { double q = g[Math.Abs(k - y)]; int o = ((k - top) * w + x - x0) * 4; a += q * line[o]; b += q * line[o + 1]; c += q * line[o + 2]; n += q * line[o + 3]; }
                if (n > 1e-3) res.Add((i, (byte)(a / n), (byte)(b / n), (byte)(c / n)));
                else if ((near ??= Nearest(valid))[i] is var j && j >= 0) res.Add((i, rgba[j * 4], rgba[j * 4 + 1], rgba[j * 4 + 2]));
            }
        foreach (var (i, a, b, c) in res) { rgba[i * 4] = a; rgba[i * 4 + 1] = b; rgba[i * 4 + 2] = c; }
    }
}
