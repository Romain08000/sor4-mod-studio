using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App;

/// <summary>Création de l'image d'une carte neuve par l'IA d'images (plusieurs images assemblées en une longue rue).</summary>
public static class AiMaps
{
    /// <summary>Largeur des tronçons de la dernière carte peinte, à garder dans son niveau (-1 : assemblée autrement).</summary>
    public static int LastSectionPx { get; private set; } = -1;

    /// <summary>Crée l'image d'une carte de <paramref name="width"/> pixels (1 400 de haut) à partir d'une description.</summary>
    /// <param name="arena">Arène de Survie : largeur d'un écran, une seule image (pas de raccord), réglage « images par carte » ignoré.</param>
    /// <param name="job">Longueur de la demande ; par défaut : courte pour une arène, longue pour une carte.</param>
    public static async Task<RgbaImage> DrawAsync(string scene, int width, IProgress<double>? progress, string? title = null, bool arena = false, Sor4.Core.Ai.AiJob? job = null)
    {
        var client = AiKeyStore.Client(job ?? (arena ? Sor4.Core.Ai.AiJob.Short : Sor4.Core.Ai.AiJob.Long));
        if (!client.CanDraw) throw new InvalidOperationException("Aucune IA d'images n'est prête : réglez-la dans Réglages ➜ 🤖 Intelligence artificielle (IA locale avec son adresse, Cloudflare gratuit avec son compte, ou OpenAI avec sa clé).");
        // Le modèle choisi (FLUX.3, 9B ou 4B) est chargé s'il ne l'est pas : sinon l'IA dessinerait avec un autre sans le dire.
        void Busy(string t) => MainWindow.Instance.SetBusyText(t);
        if (await client.EnsureImageModelAsync(Busy))
            Services.Log($"IA locale : modèle d'images {Services.Studio?.State.Ai.LocalImageModel} chargé avant de dessiner.");
        string mode = Services.Studio?.State.Ai.HdFinish ?? Sor4.Core.Ai.AiSettings.HdAll;
        bool high = mode == Sor4.Core.Ai.AiSettings.HdAll || (mode == Sor4.Core.Ai.AiSettings.HdArenas && arena);
        // Cloudflare : la qualité haute peint directement à la hauteur de la carte (pas de repassage par morceaux).
        client.Tall = high;
        var (w, h) = client.ImageSize;
        string style = Services.Studio?.State.Ai.CustomImageStyle ?? "";
        int minW = arena ? NewMapBuilder.ArenaMinWidthPx : NewMapBuilder.MinWidthPx, maxW = arena ? NewMapBuilder.ArenaMaxWidthPx : NewMapBuilder.MaxWidthPx;
        int target = Math.Clamp(width, minW, maxW);
        int wanted = arena ? 1 : Services.Studio?.State.Ai.ImagesPerMap ?? 0;
        LastSectionPx = -1;
        if (client.PaintsSections)
        {
            var painter = new MapPainter(client, Busy, Services.Log);
            var painted = await painter.SectionsAsync(scene, target, wanted, style, title, arena, high && client.CanChain, minW, maxW, progress);
            LastSectionPx = painter.SectionPx;
            return painted;
        }
        int parts = wanted > 0 ? Math.Clamp(wanted, 1, 12) : StoryGenerator.PartsFor(width, w, h);
        if (arena) parts = 1;
        var images = new List<RgbaImage>();
        for (int i = 0; i < parts; i++)
        {
            MainWindow.Instance.SetBusyText($"✨ {(title == null ? "" : title + " — ")}image {i + 1} sur {parts}… (une IA locale met souvent une minute par image)");
            progress?.Report(i / (double)parts);
            var bytes = await client.DrawAsync(StoryGenerator.ImagePrompt(scene, i, parts, style));
            images.Add(await Task.Run(() => TextureCodec.DecodePng(bytes)));
        }
        progress?.Report(1);
        return await Task.Run(() => StoryGenerator.Compose(images, Math.Clamp(width, minW, maxW)));
    }
}
