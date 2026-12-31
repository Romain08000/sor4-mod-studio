using System.Text.Json;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>
/// Ce qu'il faut garder d'un personnage créé d'après une photo pour changer ses couleurs plus tard : ses têtes dessinées et ses couleurs.
/// La photo elle-même n'est pas conservée.
/// </summary>
public sealed record PhotoSave(PhotoColors Colors, IReadOnlyDictionary<HeadView, RgbaImage> Heads)
{
    private const string Folder = "photo", ColorsFile = "couleurs.json", RevisionFile = "dessin.txt";
    private static string HeadFile(string dir, HeadView v) => Path.Combine(dir, Folder, $"tete-{v}.png");

    public static bool Exists(string dir) => File.Exists(Path.Combine(dir, Folder, ColorsFile)) && PhotoHeads.Order.All(v => File.Exists(HeadFile(dir, v)));

    public void Write(string dir)
    {
        Directory.CreateDirectory(Path.Combine(dir, Folder));
        foreach (var (v, img) in Heads) File.WriteAllBytes(HeadFile(dir, v), TextureCodec.EncodePng(img));
        File.WriteAllText(Path.Combine(dir, Folder, ColorsFile), JsonSerializer.Serialize(Colors));
        File.WriteAllText(Path.Combine(dir, Folder, RevisionFile), PhotoCharacter.DrawingRevision.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Vrai si le personnage a été dessiné par une version plus ancienne du logiciel (sans numéro : avant la 1.1.0).</summary>
    public static bool Outdated(string dir)
    {
        if (!Exists(dir)) return false;
        string file = Path.Combine(dir, Folder, RevisionFile);
        return !File.Exists(file) || !int.TryParse(File.ReadAllText(file).Trim(), out int n) || n < PhotoCharacter.DrawingRevision;
    }

    public static PhotoSave Read(string dir)
    {
        PhotoColors? colors;
        try { colors = JsonSerializer.Deserialize<PhotoColors>(File.ReadAllText(Path.Combine(dir, Folder, ColorsFile))); }
        catch (JsonException ex) { throw new InvalidDataException("Couleurs du personnage illisibles.", ex); }
        return new PhotoSave(colors ?? throw new InvalidDataException("Couleurs du personnage illisibles."),
            PhotoHeads.Order.ToDictionary(v => v, v => TextureCodec.DecodePng(File.ReadAllBytes(HeadFile(dir, v)))));
    }
}
