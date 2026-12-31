using Sor4.Core.Ai;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>
/// Peinture d'une carte par l'IA locale, par tronçons : chaque tronçon est une image entière du lieu, les couleurs sont
/// accordées, les jonctions repeintes par un modèle qui sait repeindre une zone, puis la qualité haute (facultative)
/// repasse la carte à 1 400 px de haut par morceaux. Partagé par le studio et les outils d'essai.
/// </summary>
public sealed class MapPainter(AiClient client, Action<string> busy, Action<string> log)
{
    /// <summary>Ce que la qualité haute demande en plus : une peinture détaillée et douce (sans nommer le jeu : FLUX écrit alors son titre).</summary>
    public const string HdDetail = " Peinture numérique détaillée et douce : textures fines (briques, béton, métal, bois), petits détails nets, lumières douces, pas de gros contours noirs.";

    /// <summary>Force de la finition : assez pour redessiner les traits et les textures, trop faible pour changer le décor.</summary>
    public const double HdStrength = 0.35;

    /// <summary>
    /// Force quand le 9B repasse une image de FLUX.3 : à 0,35 il la recopiait presque à l'identique (essai : aucune différence) ;
    /// à 0,6 il adoucit les contours et peint les matières sans changer le décor ni laisser de raccord entre morceaux ; à 0,8 il change le décor.
    /// </summary>
    public const double HdStrengthOverFlux = 0.6;

    /// <summary>Largeur d'un tronçon dans la dernière carte peinte (pour retrouver ses raccords).</summary>
    public int SectionPx { get; private set; }

    /// <summary>Tronçons, accord des couleurs, raccords, puis qualité haute si <paramref name="high"/>.</summary>
    public async Task<RgbaImage> SectionsAsync(string scene, int target, int wanted, string style, string? title, bool arena, bool high,
        int minW, int maxW, IProgress<double>? progress = null, long? seedIn = null)
    {
        // IA locale : même méthode que Cloudflare dès qu'un modèle qui suit une référence (9B ou 4B) est sur le PC.
        // Repeindre seulement une bande à chaque raccord dédoublait les objets (essai des docks, 31/12/2026).
        bool byFrame = client.EditsByReference;
        if (!arena && !byFrame && await client.SeamModelAsync() is { } fix) { await client.EnsureLoadedAsync(fix, busy); byFrame = true; }
        var (w, h) = byFrame ? FrameSize : client.ImageSize;
        int n;
        SectionPx = SectionMap.SectionWidth(w, h);
        (n, target) = arena ? (1, target) : SectionMap.Plan(target, wanted, w, h, minW, maxW);
        long seed = seedIn ?? Random.Shared.NextInt64(1, 1L << 40);
        var sections = new List<RgbaImage>();
        bool framed = n > 1 && byFrame;
        if (framed) return await FramedAsync(await DraftsAsync(scene, n, style, title, seed), scene, style, title, seed, target, high, progress);
        for (int i = 0; i < n; i++)
        {
            busy($"✨ {Prefix(title)}{(n > 1 ? $"tronçon {i + 1} sur {n}" : "image")}… (la première peut prendre quelques minutes)");
            progress?.Report(i / (double)(n + Math.Max(0, n - 1) * 0.3));
            var bytes = await client.DrawFromAsync(SectionMap.SectionPrompt(scene, i, n, style, seed), Array.Empty<byte>(), null, 0, seed + i);
            sections.Add(await Task.Run(() => ChainedMap.Resize(TextureCodec.DecodePng(bytes), w, h)));
        }
        var strip = await Task.Run(() =>
        {
            var edges = SectionMap.AlignFloor(sections, ChainedMap.FloorLine);
            if (n > 1) log($"Limite mur / sol des tronçons : {string.Join(", ", edges)} px (sur {h}), alignée sur la médiane.");
            SectionMap.Harmonize(sections, edges.OrderBy(v => v).ElementAt(edges.Length / 2) / (double)h);
            return SectionMap.Stitch(sections);
        });
        if (n > 1) await SeamsAsync(strip, n, w, scene, style, title, seed);
        progress?.Report(1);
        var map = await Task.Run(() => ChainedMap.ToMap(strip, target));
        return high ? await FinishAsync(map, StoryGenerator.ImagePrompt(scene, 0, 1, style), title) : map;
    }

    /// <summary>
    /// Forme d'un tronçon peint d'après le croquis. L'IA locale peint un mégapixel au plus : des tronçons presque carrés
    /// sont moins agrandis que ses images larges de 2 048 x 880.
    /// </summary>
    (int W, int H) FrameSize => client.EditsByReference ? client.ImageSize : LocalFrame;
    public static readonly (int W, int H) LocalFrame = (1920, 1408);

    /// <summary>Brouillons des tronçons : un mégapixel chacun.</summary>
    async Task<List<RgbaImage>> DraftsAsync(string scene, int n, string style, string? title, long seed)
    {
        var drafts = new List<RgbaImage>();
        var (sw, sh) = FrameSize; var (dw, dh) = SectionFrame.DraftSize(SectionMap.SectionWidth(sw, sh));
        byte[] sketch = TextureCodec.EncodePng(SectionFrame.Sketch(ChainedMap.FloorLine, 504, Math.Max(64, 504 * dh / dw), SectionFrame.IsStreet(scene)));
        for (int i = 0; i < n; i++)
        {
            busy($"✨ {Prefix(title)}brouillon {i + 1} sur {n}…");
            var bytes = await client.RedrawAsync(SectionFrame.DraftPrompt(scene, i, style, seed), sketch, seed + 900 + i, dw, dh);
            drafts.Add(await Task.Run(() => TextureCodec.DecodePng(bytes)));
        }
        return drafts;
    }

    /// <summary>Pose les brouillons bout à bout, prépare chaque raccord, puis repeint et coud des fenêtres qui se chevauchent.</summary>
    async Task<RgbaImage> FramedAsync(List<RgbaImage> drafts, string scene, string style, string? title, long seed, int target, bool high, IProgress<double>? progress)
    {
        var (w, h) = FrameSize; int step = SectionMap.SectionWidth(w, h);
        var flat = await Task.Run(() =>
        {
            // Le pied des murs arrive là où les personnages marchent, pas à la médiane des brouillons.
            var feet = drafts.Select(d => SectionFrame.WallFoot(d, ChainedMap.FloorLine)).ToArray();
            for (int k = 0; k < drafts.Count; k++) drafts[k] = SectionMap.StretchRows(drafts[k], feet[k], (int)(drafts[k].Height * ChainedMap.FloorLine));
            log($"Pied des murs : {string.Join(", ", feet.Select(f => (100.0 * f / drafts[0].Height).ToString("0")))} % ➜ {100 * ChainedMap.FloorLine:0} %.");
            SectionMap.Harmonize(drafts, ChainedMap.FloorLine, soften: drafts[0].Height / 10);
            var strip = ChainedMap.ToMap(SectionMap.Stitch(drafts.Select(d => ImageScale.Lanczos(d, step, Sor4.Core.Levels.MapImage.StandardHeight)).ToList()), target);
            return SectionFrame.CommonFloor(strip, step, (int)(strip.Height * ChainedMap.FloorLine));
        });
        SectionPx = step;
        var map = await RefitAsync(flat, step, scene, style, (int)(Sor4.Core.Levels.MapImage.StandardHeight * ChainedMap.FloorLine), seed, progress, title: title, slideFloor: false);
        return high ? await FinishAsync(map, StoryGenerator.ImagePrompt(scene, 0, 1, style), title) : map;
    }

    /// <summary>
    /// Refait tous les raccords d'une carte : chacune de ses images garde son contenu, un pilier et un sol continu passent sur chaque raccord.
    /// Demande une IA qui suit une image de référence : Cloudflare, ou l'IA locale avec le 9B ou le 4B.
    /// </summary>
    public async Task<RgbaImage> RefitAsync(RgbaImage map, int sectionPx, string scene, string style, int floorY, long? seedIn = null, IProgress<double>? progress = null, CancellationToken ct = default, string? title = null, bool slideFloor = true)
    {
        var windows = SectionFrame.Windows(map.Width, map.Height, sectionPx); int n = windows.Count;
        if (n < 2) return map;
        // IA locale : le modèle qui dessine d'après une référence (9B ou 4B), pas FLUX.3.
        if (await client.SeamModelAsync(ct) is { } fix) await client.EnsureLoadedAsync(fix, busy, ct);
        var (pw, ph) = SectionFrame.WindowSize(windows[0].W, windows[0].H);
        long seed = seedIn ?? Random.Shared.NextInt64(1, 1L << 40);
        var guide = await Task.Run(() => { var g = map; for (int k = 1; k < n; k++) g = SectionFrame.Bridge(g, k * sectionPx, floorY, slideFloor, slideFloor ? SectionFrame.OldPillarHalf : SectionFrame.PillarHalf); return g; }, ct);
        var painted = new List<RgbaImage>();
        for (int k = 0; k < n; k++)
        {
            busy($"✨ {Prefix(title)}image {k + 1} sur {n}, avec ses raccords…");
            progress?.Report(k / (double)n);
            var part = MapRetouch.Crop(guide, windows[k]);
            var bytes = await client.RedrawAsync(SectionFrame.FinalPrompt(scene, style), await Task.Run(() => TextureCodec.EncodePng(part), ct), seed + k, pw, ph, ct);
            painted.Add(await Task.Run(() => ImageScale.Lanczos(TextureCodec.DecodePng(bytes), part.Width, part.Height), ct));
        }
        var made = await Task.Run(() => SectionFrame.Sew(guide, windows, painted, sectionPx), ct);
        log($"Raccords cousus : {n} images, visibilité {string.Join(", ", Enumerable.Range(1, n - 1).Select(k => SectionMap.SeamVisibility(made, k * sectionPx).ToString("0.0")))}.");
        progress?.Report(1);
        return made;
    }

    static string Prefix(string? title) => title == null ? "" : title + " — ";

    /// <summary>
    /// Repeint chaque jonction entre deux tronçons sur une bande étroite, avec un modèle qui sait repeindre une zone
    /// (le modèle choisi, ou le 9B / 4B si c'est FLUX.3). Une jonction ratée garde un simple fondu.
    /// </summary>
    async Task SeamsAsync(RgbaImage strip, int n, int w, string scene, string style, string? title, long seed)
    {
        if (await client.SeamModelAsync() is { } seamModel && await client.EnsureLoadedAsync(seamModel, busy))
            log($"IA locale : {seamModel.Short} chargé pour repeindre les jonctions des tronçons.");
        var joins = SectionMap.Joins(n, w);
        bool byRef = client.EditsByReference;
        string prompt = byRef ? SectionMap.SeamEditPrompt(scene, style) : SectionMap.SeamPrompt(scene, style);
        int ok = 0;
        for (int k = 0; k < joins.Count; k++)
        {
            busy($"✨ {Prefix(title)}raccord {k + 1} sur {joins.Count}…");
            int x0 = SectionMap.WindowX(joins[k], strip.Width), center = joins[k] - x0, ww = Math.Min(SectionMap.SeamWindow, strip.Width - x0);
            try
            {
                var original = SectionMap.Window(strip, x0);
                byte[] mask = await Task.Run(() => TextureCodec.EncodePng(SectionMap.SeamMask(ww, strip.Height, center)));
                // Deux tirages au plus : le second seulement si la jonction reste visible (cassure ou pan uni), on garde le meilleur.
                RgbaImage? best = null; double bestScore = double.MaxValue;
                // Par référence (Cloudflare), l'image redessinée peut se décaler : le simple fondu sert d'étalon, et gagne s'il se voit moins.
                double fadeScore = double.MaxValue;
                if (byRef)
                    fadeScore = await Task.Run(() =>
                    {
                        var probe = new RgbaImage(strip.Width, strip.Height, (byte[])strip.Pixels.Clone(), strip.Premultiplied);
                        SectionMap.CrossFade(probe, joins[k]);
                        return SectionMap.SeamVisibility(probe, joins[k]);
                    });
                for (int attempt = 0; attempt < 2 && bestScore > SectionMap.SeamRetryAbove; attempt++)
                {
                    var win = await Task.Run(() => TextureCodec.EncodePng(SectionMap.SeamInit(original, center, shift: attempt == 0 ? 1.0 : 0.6)));
                    var bytes = await client.DrawFromAsync(prompt, win, mask, SectionMap.SeamStrength, seed + 500 + k + attempt * 1000, default, ww, strip.Height);
                    var (trial, score) = await Task.Run(() =>
                    {
                        var p = TextureCodec.DecodePng(bytes);
                        if (p.Width != ww || p.Height != strip.Height) p = ImageScale.Lanczos(p, ww, strip.Height);
                        SectionMap.MatchBand(original, p, center);
                        var probe = new RgbaImage(strip.Width, strip.Height, (byte[])strip.Pixels.Clone(), strip.Premultiplied);
                        SectionMap.PasteSeam(probe, x0, p, center);
                        return (p, SectionMap.SeamVisibility(probe, joins[k]));
                    });
                    if (attempt > 0) log($"Raccord {k + 1} : second tirage, visibilité {bestScore:0.0} ➜ {score:0.0}.");
                    if (score < bestScore) { best = trial; bestScore = score; }
                }
                if (byRef && fadeScore <= bestScore)
                {
                    log($"Raccord {k + 1} : simple fondu gardé (visibilité {fadeScore:0.0}, contre {bestScore:0.0} pour l'image redessinée).");
                    SectionMap.CrossFade(strip, joins[k]);
                    continue;
                }
                await Task.Run(() => SectionMap.PasteSeam(strip, x0, best!, center));
                ok++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log($"Raccord {k + 1} sur {joins.Count} non repeint ({ex.Message}) : simple fondu.");
                SectionMap.CrossFade(strip, joins[k]);
            }
        }
        log($"Niveau par tronçons : {n} tronçons, {ok} raccord(s) sur {joins.Count} repeints.");
    }

    /// <summary>
    /// Qualité haute (IA locale) : l'IA peint chaque image à moins de la moitié de la hauteur de la carte, donc la carte
    /// agrandie manque de détails. Elle est repassée par morceaux de 1 024 px, à sa taille réelle : l'IA garde le dessin
    /// et ajoute les détails fins ; les morceaux se fondent sur leurs recouvrements. Un morceau raté garde l'image agrandie.
    /// </summary>
    public async Task<RgbaImage> FinishAsync(RgbaImage map, string prompt, string? title)
    {
        // Qualité haute avec FLUX.3 (qui ne repeint pas une zone) : le 9B, ou le 4B, fait ce passage s'il est sur le PC.
        double strength = HdStrength;
        if (!await client.LoadedCanInpaintAsync())
        {
            strength = HdStrengthOverFlux;
            if (await client.SeamModelAsync() is { } fix && await client.EnsureLoadedAsync(fix, busy))
                log($"Qualité haute : {fix.Short} chargé pour repasser l'image à {map.Height} px de haut.");
            if (!await client.LoadedCanInpaintAsync()) { log("Qualité haute : ni le 9B ni le 4B sur le PC, image agrandie seulement."); return map; }
        }
        prompt += HdDetail;
        var tiles = ImageScale.Tiles(map.Width, map.Height);
        byte[] mask = await Task.Run(() => TextureCodec.EncodePng(new RgbaImage(tiles[0].Size, tiles[0].Size, Enumerable.Repeat((byte)255, tiles[0].Size * tiles[0].Size * 4).ToArray(), false)));
        var done = new List<((int X, int Y, int Size) Tile, RgbaImage Image)>();
        long seed = Random.Shared.NextInt64(1, 1L << 40);
        int failed = 0;
        for (int i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            busy($"✨ {Prefix(title)}qualité haute, morceau {i + 1} sur {tiles.Count}…");
            try
            {
                byte[] part = await Task.Run(() => TextureCodec.EncodePng(Crop(map, t.X, t.Y, t.Size)));
                var bytes = await client.DrawFromAsync(prompt, part, mask, strength, seed + i, default, t.Size, t.Size);
                done.Add((t, await Task.Run(() => TextureCodec.DecodePng(bytes))));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++; log($"Qualité haute : morceau {i + 1} sur {tiles.Count} non repeint ({ex.Message}).");
                // Modèle qui refuse de repeindre une zone : inutile d'essayer les autres morceaux.
                if (done.Count == 0 && ex.Message.Contains("inpaint", StringComparison.OrdinalIgnoreCase)) { failed = tiles.Count; break; }
            }
        }
        log($"Qualité haute : {done.Count} morceau(x) sur {tiles.Count} repeints à {map.Width} x {map.Height}{(failed > 0 ? $", {failed} gardé(s) tel(s) quel(s)" : "")}.");
        return done.Count == 0 ? map : await Task.Run(() => ImageScale.Blend(map, done));
    }

    /// <summary>
    /// Retouche d'une zone d'après une demande écrite. Renvoie une proposition (nouvelle image) : c'est à l'utilisateur de l'accepter.
    /// </summary>
    /// <param name="floorTopPx">Haut du sol, en pixels depuis le bas : le pilier d'un raccord s'y pose.</param>
    /// <param name="attempt">0 au premier essai, puis 1, 2… quand l'utilisateur relance.</param>
    public async Task<RetouchProposal> RetouchAsync(RgbaImage map, PxZone zone, RetouchKind kind, string request, int floorTopPx, int attempt = 0, CancellationToken ct = default)
    {
        if (!client.PaintsSections) throw new AiException("La retouche demande une IA d'images qui sait repeindre une zone : l'IA locale ou Cloudflare (Réglages ➜ 🤖 Intelligence artificielle).");
        if (await client.SeamModelAsync(ct) is { } fix) await client.EnsureLoadedAsync(fix, busy, ct);
        if (!await client.LoadedCanInpaintAsync(ct)) throw new AiException("Le modèle d'images chargé ne sait pas repeindre une zone, et ni le 9B ni le 4B ne sont sur le PC.");
        zone = MapRetouch.Clamp(zone, map.Width, map.Height);
        busy("✨ L'IA repeint la zone… (souvent moins d'une minute)");
        long seed = Random.Shared.NextInt64(1, 1L << 40);
        log($"Retouche ({kind}, essai {attempt + 1}) : zone {zone.W} x {zone.H} px en {zone.X}, {zone.Y}.");
        if (kind == RetouchKind.Seam) return await RepairSeamAsync(map, zone.X + zone.W / 2, floorTopPx, seed, attempt, ct);

        var win = MapRetouch.Window(zone, map.Width, map.Height, attempt);
        var (w, h) = MapRetouch.AiSize(win);
        var (init, mask) = await Task.Run(() =>
        {
            var part = MapRetouch.Crop(map, win);
            return (TextureCodec.EncodePng(ImageScale.Lanczos(MapRetouch.Sketch(part, win, zone, kind), w, h)),
                    TextureCodec.EncodePng(ImageScale.Lanczos(MapRetouch.Mask(win, zone), w, h)));
        }, ct);
        var bytes = await client.DrawFromAsync(MapRetouch.Prompt(kind, request, client.EditsByReference), init, mask, MapRetouch.Strength(kind), seed, ct, w, h);
        return new(await Task.Run(() => MapRetouch.Apply(map, win, zone, TextureCodec.DecodePng(bytes)), ct), win);
    }

    /// <summary>
    /// Raccord refait : un pilier couvre la rencontre des murs, les lignes du sol se rejoignent, l'IA repeint le tout,
    /// puis la réponse est recalée sur le décor avant d'être recollée.
    /// </summary>
    async Task<RetouchProposal> RepairSeamAsync(RgbaImage map, int join, int floorTopPx, long seed, int attempt, CancellationToken ct)
    {
        var win = SectionFrame.RepairWindow(join, map.Width, map.Height);
        int center = join - win.X;
        var window = MapRetouch.Crop(map, win);
        var guide = await Task.Run(() => TextureCodec.EncodePng(SectionFrame.Bridge(window, center, map.Height - floorTopPx, half: SectionFrame.OldPillarHalf)), ct);
        var bytes = await client.RedrawAsync(SectionFrame.RepairPrompt(attempt), guide, seed, SectionFrame.RepairW, SectionFrame.RepairH, ct);
        return new(await Task.Run(() => SectionFrame.ApplyRepair(map, win, window, ImageScale.Lanczos(TextureCodec.DecodePng(bytes), win.W, win.H), center, SectionFrame.RepairHalf), ct), win);
    }

    static RgbaImage Crop(RgbaImage src, int x0, int y0, int size)
    {
        var px = new byte[size * size * 4];
        for (int y = 0; y < size; y++) Buffer.BlockCopy(src.Pixels, ((y0 + y) * src.Width + x0) * 4, px, y * size * 4, size * 4);
        return new RgbaImage(size, size, px, src.Premultiplied);
    }
}
