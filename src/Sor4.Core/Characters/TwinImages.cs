using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Images de la tenue d'origine, lues par leur nom relatif. Les tables du jeu ne sont ouvertes qu'une fois ; lecture seule.</summary>
public sealed class TwinImages
{
    private readonly Dictionary<string, (string File, TextureEntry Entry)> _found = new(StringComparer.Ordinal);

    public TwinImages(string dataDir, string baseFolder)
    {
        string prefix = TextureMatcher.Normalize(baseFolder, stripExtension: false) + "/";
        foreach (var path in Directory.EnumerateFiles(dataDir).OrderBy(p => p, StringComparer.Ordinal))
        {
            string file = Path.GetFileName(path);
            if (!TextureIndex.TableFileName.IsMatch(file)) continue;
            string textures = Path.Combine(dataDir, TextureIndex.TexturesFileFor(file.ToLowerInvariant()));
            foreach (var e in TextureTable.Load(path).Entries)
            {
                string n = TextureMatcher.Normalize(e.Name, stripExtension: false);
                if (n.StartsWith(prefix, StringComparison.Ordinal)) _found[n[prefix.Length..]] = (textures, e);
            }
        }
    }

    /// <summary>Le même dessin dans la tenue d'origine, ou null s'il n'existe pas.</summary>
    public RgbaImage? Read(string relative)
    {
        if (!_found.TryGetValue(TextureMatcher.Normalize(relative, stripExtension: false), out var at)) return null;
        var buf = new byte[at.Entry.Size];
        using (var fs = new FileStream(at.File, FileMode.Open, FileAccess.Read, FileShare.Read)) { fs.Position = at.Entry.Offset; fs.ReadExactly(buf); }
        return TextureCodec.Unpremultiply(TextureCodec.GameTextureToImage(buf));
    }
}
