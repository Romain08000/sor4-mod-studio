using Sor4.Core.Formats;

namespace Sor4.Core.Textures;

/// <summary>Une image d'une animation : le sprite, son centre par rapport au point d'appui (unités, y vers le haut), sa rotation (radians), son échelle et son opacité.</summary>
public readonly record struct SpritePart(string Sprite, double X, double Y, double Angle, double ScaleX, double ScaleY, double Alpha);

/// <summary>Emprise en pixels du jeu autour du point d'appui (y vers le bas : Top est négatif pour ce qui dépasse au-dessus des pieds).</summary>
public readonly record struct SpriteBounds(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
    public bool IsEmpty => Right <= Left || Bottom <= Top;
    public SpriteBounds Union(SpriteBounds o) => IsEmpty ? o : o.IsEmpty ? this
        : new(Math.Min(Left, o.Left), Math.Min(Top, o.Top), Math.Max(Right, o.Right), Math.Max(Bottom, o.Bottom));
}

/// <summary>
/// Animations du jeu (fiches AnimatedSpriteData) recomposées à leur taille réelle : 1 unité = 100 pixels, 60 images par seconde.
/// Fiche : 1 = animation {1 = nom, 3 = image {1 = dessin {1.1 = sprite, 2 = centre, 4 = rotation, 5 = échelle, 6 = couleur}}}.
/// </summary>
public static class AnimatedSprites
{
    public const double PxPerUnit = 100, FramesPerSecond = 60;
    private const string Type = "AnimatedSpriteData", Dummy = "/sprdummy/";

    /// <summary>Images de chaque animation, dans l'ordre de la fiche. Les repères invisibles (point d'arme) sont écartés.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<IReadOnlyList<SpritePart>> Frames)> Read(Bigfile bf, string animatedSprite)
    {
        var res = new List<(string, IReadOnlyList<IReadOnlyList<SpritePart>>)>();
        if (bf.Find(Type, animatedSprite) is not { } e || !ProtoMessage.TryParse(e.Payload, out var m)) return res;
        foreach (var anim in m.GetAll(1).Select(f => f.AsMessage()).OfType<ProtoMessage>())
            res.Add((anim.Get(1) is { Wire: WireType.LengthDelimited } n ? n.String : "",
                anim.GetAll(3).Select(f => f.AsMessage()).OfType<ProtoMessage>().Select(Parts).ToList()));
        return res;
    }

    private static IReadOnlyList<SpritePart> Parts(ProtoMessage frame)
    {
        var list = new List<SpritePart>();
        foreach (var q in frame.GetAll(1).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            if (q.GetPath("1.1") is not { Wire: WireType.LengthDelimited } s || s.String.Length == 0 || s.String.Contains(Dummy, StringComparison.Ordinal)) continue;
            var c = q.GetMessage(2); var k = q.GetMessage(5);
            list.Add(new(s.String, Real(c?.Get(1), 0), Real(c?.Get(2), 0), Real(q.Get(4), 0), Real(k?.Get(1), 1), Real(k?.Get(2), 1),
                q.GetMessage(6)?.Get(4) is { Wire: WireType.Varint } a ? a.Varint / 255.0 : 1));
        }
        return list;
    }

    private static double Real(ProtoField? f, double absent) => f is { Wire: WireType.Fixed32 } ? f.Float : absent;

    /// <summary>Emprise d'une image, d'après la partie dessinée de chaque sprite (sans les bords vides du cadre).</summary>
    public static SpriteBounds Bounds(IEnumerable<SpritePart> frame, Func<string, RgbaImage?> sprite)
    {
        SpriteBounds b = default;
        foreach (var p in frame)
        {
            if (sprite(p.Sprite) is not { } img || Drawn(img) is not { } d) continue;
            double cos = Math.Cos(p.Angle), sin = Math.Sin(p.Angle);
            foreach (var (u, v) in new[] { (d.X0, d.Y0), (d.X1, d.Y0), (d.X0, d.Y1), (d.X1, d.Y1) })
            {
                double x = (u - img.Width / 2.0) * p.ScaleX, y = (v - img.Height / 2.0) * p.ScaleY;
                double px = p.X * PxPerUnit + x * cos + y * sin, py = -p.Y * PxPerUnit - x * sin + y * cos;
                b = b == default ? new(px, py, px, py) : new(Math.Min(b.Left, px), Math.Min(b.Top, py), Math.Max(b.Right, px), Math.Max(b.Bottom, py));
            }
        }
        return b;
    }

    /// <summary>Rectangle des pixels visibles, ou null si l'image est vide.</summary>
    private static (double X0, double Y0, double X1, double Y1)? Drawn(RgbaImage img)
    {
        int x0 = img.Width, y0 = img.Height, x1 = -1, y1 = -1;
        for (int y = 0; y < img.Height; y++)
            for (int x = 0, o = y * img.Width * 4 + 3; x < img.Width; x++, o += 4)
                if (img.Pixels[o] >= 16) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; y1 = y; }
        return x1 < 0 ? null : (x0, y0, x1 + 1, y1 + 1);
    }

    /// <summary>Dessine une image de l'animation dans l'emprise donnée. <paramref name="scale"/> = 1 : taille réelle.</summary>
    public static RgbaImage Render(IEnumerable<SpritePart> frame, Func<string, RgbaImage?> sprite, SpriteBounds area, double scale)
    {
        int W = Math.Max(1, (int)Math.Ceiling(area.Width * scale)), H = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        var acc = new float[W * H * 4];
        // Réduction : plusieurs mesures par pixel, sinon les contours scintillent.
        int n = Math.Clamp((int)Math.Ceiling(1 / scale), 1, 4);
        foreach (var p in frame)
        {
            if (sprite(p.Sprite) is not { } img || Math.Abs(p.ScaleX) < 1e-4 || Math.Abs(p.ScaleY) < 1e-4 || p.Alpha <= 0) continue;
            double cos = Math.Cos(p.Angle), sin = Math.Sin(p.Angle);
            var one = Bounds(new[] { p }, _ => img);
            int i0 = Math.Max(0, (int)((one.Left - area.Left) * scale) - 1), i1 = Math.Min(W, (int)((one.Right - area.Left) * scale) + 2);
            int j0 = Math.Max(0, (int)((one.Top - area.Top) * scale) - 1), j1 = Math.Min(H, (int)((one.Bottom - area.Top) * scale) + 2);
            for (int j = j0; j < j1; j++)
                for (int i = i0; i < i1; i++)
                {
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int s = 0; s < n * n; s++)
                    {
                        double dx = area.Left + (i + (s % n + .5) / n) / scale - p.X * PxPerUnit, dy = area.Top + (j + (s / n + .5) / n) / scale + p.Y * PxPerUnit;
                        Sample(img, (dx * cos - dy * sin) / p.ScaleX + img.Width / 2.0, (dx * sin + dy * cos) / p.ScaleY + img.Height / 2.0, ref r, ref g, ref b, ref a);
                    }
                    if (a <= 0) continue;
                    double k = p.Alpha / (n * n * 255.0), under = 1 - a * k; int o = (j * W + i) * 4;
                    acc[o] = (float)(acc[o] * under + r * k); acc[o + 1] = (float)(acc[o + 1] * under + g * k);
                    acc[o + 2] = (float)(acc[o + 2] * under + b * k); acc[o + 3] = (float)(acc[o + 3] * under + a * k);
                }
        }
        var px = new byte[W * H * 4];
        for (int o = 0; o < px.Length; o += 4)
        {
            float a = acc[o + 3]; if (a <= 0) continue;
            for (int c = 0; c < 3; c++) px[o + c] = (byte)Math.Clamp(acc[o + c] / a * 255 + .5, 0, 255);
            px[o + 3] = (byte)Math.Clamp(a * 255 + .5, 0, 255);
        }
        return new RgbaImage(W, H, px, premultiplied: false);
    }

    /// <summary>Ajoute la couleur (alpha prémultiplié) de l'image au point donné, lissée entre les quatre pixels voisins.</summary>
    private static void Sample(RgbaImage img, double u, double v, ref double r, ref double g, ref double b, ref double a)
    {
        u -= .5; v -= .5; int x = (int)Math.Floor(u), y = (int)Math.Floor(v); double fx = u - x, fy = v - y;
        for (int q = 0; q < 4; q++)
        {
            int sx = x + (q & 1), sy = y + (q >> 1);
            if (sx < 0 || sy < 0 || sx >= img.Width || sy >= img.Height) continue;
            int o = (sy * img.Width + sx) * 4; double w = ((q & 1) == 1 ? fx : 1 - fx) * ((q >> 1) == 1 ? fy : 1 - fy), pa = img.Pixels[o + 3];
            double m = img.Premultiplied ? w : w * pa / 255;
            r += img.Pixels[o] * m; g += img.Pixels[o + 1] * m; b += img.Pixels[o + 2] * m; a += pa * w;
        }
    }
}
