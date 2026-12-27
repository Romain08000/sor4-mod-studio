using System.Text;
using Sor4.Core.Formats;

namespace Sor4.Core.Mods;

/// <summary>Compte rendu d'une combinaison de mods.</summary>
public sealed class MergeReport
{
    /// <summary>Ressources réellement changées ou ajoutées par chaque mod, dans l'ordre d'application.</summary>
    public List<MergeModCount> Mods { get; set; } = new();
    /// <summary>Ressources où deux mods veulent une valeur différente : le dernier mod l'emporte.</summary>
    public List<MergeConflict> Conflicts { get; set; } = new();
    /// <summary>Ressources changées par plusieurs mods et réunies sans désaccord.</summary>
    public int MergedCleanly { get; set; }
}

public sealed record MergeModCount(string Name, int Changed, int Added);

/// <param name="Values">Nombre de valeurs en désaccord dans cette ressource.</param>
public sealed record MergeConflict(string TypeName, string Name, string Winner, int Values);

/// <summary>
/// Combine plusieurs mods qui remplacent le bigfile en entier (0.3.6). Chacun est comparé au jeu d'origine : seul ce qu'il
/// change est repris, champ par champ. Si deux mods changent la même valeur, le dernier l'emporte et c'est signalé.
/// Les outils de mods retirent souvent les valeurs vides en réécrivant le fichier : ce n'est pas compté comme un changement.
/// </summary>
public static class BigfileMerger
{
    /// <summary>À augmenter quand le résultat d'une même combinaison change (invalide la copie gardée).</summary>
    public const int Revision = 1;

    private const long MaxTable = 30_000_000;

    /// <summary>Raison pour laquelle ce bigfile ne peut pas être combiné, ou null.</summary>
    public static string? Refusal(Bigfile origin, Bigfile mod)
    {
        var keys = Index(mod);
        int missing = Index(origin).Keys.Count(k => !keys.ContainsKey(k));
        return missing == 0 ? null
            : $"il est prévu pour une autre version du jeu ({missing} ressource(s) de votre jeu y manquent)";
    }

    public static (Bigfile Result, MergeReport Report) Merge(Bigfile origin, IReadOnlyList<(string Name, Bigfile Bigfile)> mods)
    {
        var report = new MergeReport();
        var origins = Index(origin);
        var current = new Dictionary<(string, string, int), byte[]>();   // ressources déjà changées
        var added = new List<(string, string, int)>();
        var shared = new HashSet<(string, string, int)>();
        foreach (var (name, bf) in mods)
        {
            if (Refusal(origin, bf) is { } why) throw new InvalidOperationException($"« {name} » ne peut pas être combiné : {why}.");
            int changed = 0, news = 0;
            foreach (var (key, theirs) in Index(bf))
            {
                bool known = origins.TryGetValue(key, out var o);
                if (known && (o!.AsSpan().SequenceEqual(theirs) || SameContent(o!, theirs))) continue;
                if (known) changed++; else news++;
                if (!current.TryGetValue(key, out var mine))
                {
                    current[key] = theirs;   // seul ce mod y touche : son contenu exact
                    if (!known) added.Add(key);
                    continue;
                }
                if (mine.AsSpan().SequenceEqual(theirs)) continue;
                shared.Add(key);
                var run = new Run();
                current[key] = run.Payload(o ?? Array.Empty<byte>(), mine, theirs);
                if (run.Conflicts > 0) report.Conflicts.Add(new MergeConflict(key.Item1, key.Item2, name, run.Conflicts));
            }
            report.Mods.Add(new MergeModCount(name, changed, news));
        }
        report.MergedCleanly = shared.Count(k => !report.Conflicts.Any(c => c.TypeName == k.Item1 && c.Name == k.Item2));

        var result = new Bigfile();
        var seen = new Dictionary<(string, string), int>();
        foreach (var e in origin.Entries)
        {
            var key = Key(e, seen);
            result.Entries.Add(new BigfileEntry(e.TypeName, e.Name, current.TryGetValue(key, out var p) ? p : e.Payload));
        }
        foreach (var key in added) result.Entries.Add(new BigfileEntry(key.Item1, key.Item2, current[key]));
        return (result, report);
    }

    // Le jeu contient des ressources en double (même type, même nom) : on les distingue par leur rang.
    private static (string, string, int) Key(BigfileEntry e, Dictionary<(string, string), int> seen)
    {
        int n = seen.GetValueOrDefault((e.TypeName, e.Name));
        seen[(e.TypeName, e.Name)] = n + 1;
        return (e.TypeName, e.Name, n);
    }

    private static Dictionary<(string, string, int), byte[]> Index(Bigfile bf)
    {
        var seen = new Dictionary<(string, string), int>();
        var map = new Dictionary<(string, string, int), byte[]>(bf.Entries.Count);
        foreach (var e in bf.Entries) map[Key(e, seen)] = e.Payload;
        return map;
    }

    // ---------- Comparaison sans tenir compte des valeurs vides ni de l'ordre des champs ----------

    private static bool SameContent(byte[] a, byte[] b) =>
        ProtoMessage.TryParse(a, out var x) && ProtoMessage.TryParse(b, out var y) && Canon(x) == Canon(y);

    private static bool IsText(byte[] b)
    {
        if (b.Length == 0) return false;
        foreach (byte c in b) if (c < 32 || c == 127) return false;
        return System.Text.Unicode.Utf8.IsValid(b);
    }

    private static ProtoMessage? Sub(ProtoField f) =>
        f.Wire == WireType.LengthDelimited && !IsText(f.Bytes) ? f.AsMessage() : null;

    private static bool IsEmpty(string canon) => canon is "v0" or "f0" or "d0" or "b" or "{}";

    private static bool IsDefault(ProtoField f) => IsEmpty(Canon(f));

    private static string Canon(ProtoField f) => f.Wire switch
    {
        WireType.Varint => "v" + f.Varint,
        WireType.Fixed32 => "f" + f.Fixed32,
        WireType.Fixed64 => "d" + f.Fixed64,
        _ => Sub(f) is { } m ? "{" + Canon(m) + "}" : "b" + Convert.ToHexString(f.Bytes),
    };

    private static string Canon(ProtoMessage m)
    {
        var sb = new StringBuilder();
        foreach (var g in m.Fields.GroupBy(f => f.Number).OrderBy(g => g.Key))
        {
            var list = g.ToList();
            foreach (var f in list)
            {
                string c = Canon(f);   // calculé une seule fois : sinon le temps double à chaque niveau d'imbrication
                if (list.Count == 1 && IsEmpty(c)) continue;
                sb.Append(g.Key).Append(':').Append(c).Append(';');
            }
        }
        return sb.ToString();
    }

    // ---------- Fusion à trois voies d'une ressource ----------

    private sealed class Run
    {
        public int Conflicts { get; private set; }
        private readonly HashSet<string> _lists = new();   // chemins vus au moins une fois avec plusieurs éléments

        public byte[] Payload(byte[] o, byte[] mine, byte[] theirs)
        {
            if (!ProtoMessage.TryParse(o, out var a) || !ProtoMessage.TryParse(mine, out var b) || !ProtoMessage.TryParse(theirs, out var c))
            {
                Conflicts++;
                return theirs;
            }
            foreach (var m in new[] { a, b, c }) FindLists(m, "", 0);
            return Message(a, b, c, "").ToBytes();
        }

        private void FindLists(ProtoMessage m, string path, int depth)
        {
            foreach (var g in m.Fields.GroupBy(f => f.Number))
            {
                string p = path + "." + g.Key;
                int n = 0;
                foreach (var f in g)
                {
                    n++;
                    if (depth < 24 && Sub(f) is { } s) FindLists(s, p, depth + 1);
                }
                if (n > 1) _lists.Add(p);
            }
        }

        private ProtoMessage Message(ProtoMessage o, ProtoMessage mine, ProtoMessage theirs, string path)
        {
            // L'ordre des champs du premier mod est gardé (le jeu veut certains champs en tête) ; un champ nouveau se range
            // derrière celui qui le précède chez l'autre mod.
            var order = mine.Fields.Select(f => f.Number).Distinct().ToList();
            int previous = 0;
            foreach (int n in theirs.Fields.Select(f => f.Number).Distinct())
            {
                if (!order.Contains(n)) order.Insert(previous == 0 ? 0 : order.IndexOf(previous) + 1, n);
                previous = n;
            }
            var result = new ProtoMessage();
            foreach (int n in order)
                result.Fields.AddRange(Field(o.GetAll(n).ToList(), mine.GetAll(n).ToList(), theirs.GetAll(n).ToList(), path + "." + n));
            return result;
        }

        private List<ProtoField> Field(List<ProtoField> o, List<ProtoField> mine, List<ProtoField> theirs, string path)
        {
            bool list = _lists.Contains(path);
            if (Same(o, theirs, list)) return theirs.Count > o.Count && mine.Count == o.Count ? theirs : mine;
            if (Same(o, mine, list)) return theirs;
            if (Same(mine, theirs, list)) return mine;
            if (list) return Sequence(o, mine, theirs, path);
            if (mine.Count == 1 && theirs.Count == 1) return new() { Element(o.FirstOrDefault(), mine[0], theirs[0], path) };
            Conflicts++;
            return theirs;
        }

        private static bool Same(List<ProtoField> a, List<ProtoField> b, bool list)
        {
            if (!list && a.Count <= 1 && b.Count <= 1)
            {
                bool x = a.Count == 0 || IsDefault(a[0]), y = b.Count == 0 || IsDefault(b[0]);
                if (x || y) return x && y;
            }
            return a.Count == b.Count && a.Zip(b).All(p => Canon(p.First) == Canon(p.Second));
        }

        private ProtoField Element(ProtoField? o, ProtoField mine, ProtoField theirs, string path)
        {
            string a = o == null ? "" : Canon(o), b = Canon(mine), c = Canon(theirs);
            if (a == c || b == c) return mine;
            if (a == b) return theirs;
            if (Sub(mine) is { } m && Sub(theirs) is { } t && (o == null || Sub(o) != null || o.Bytes.Length == 0))
                return ProtoField.CreateMessage(mine.Number, Message(o == null ? new ProtoMessage() : Sub(o) ?? new ProtoMessage(), m, t, path));
            Conflicts++;
            return theirs;
        }

        /// <summary>Liste : les ajouts, retraits et changements des deux côtés sont repérés par rapport à l'origine.</summary>
        private List<ProtoField> Sequence(List<ProtoField> o, List<ProtoField> mine, List<ProtoField> theirs, string path)
        {
            var a = Match(o, mine);
            var b = Match(o, theirs);
            if (a == null || b == null) { Conflicts++; return theirs; }
            var result = new List<ProtoField>();
            int io = 0, im = 0, it = 0;
            while (true)
            {
                // Prochain élément d'origine resté intact des deux côtés.
                int next = io;
                while (next < o.Count && (a[next] < 0 || b[next] < 0)) next++;
                int em = next < o.Count ? a[next] : mine.Count, et = next < o.Count ? b[next] : theirs.Count;
                result.AddRange(Hunk(o.GetRange(io, next - io), mine.GetRange(im, em - im), theirs.GetRange(it, et - it), path));
                if (next >= o.Count) return result;
                result.Add(mine[em]);
                io = next + 1; im = em + 1; it = et + 1;
            }
        }

        private List<ProtoField> Hunk(List<ProtoField> o, List<ProtoField> mine, List<ProtoField> theirs, string path)
        {
            if (Same(o, theirs, true)) return mine;
            if (Same(o, mine, true) || Same(mine, theirs, true)) return theirs;
            if (o.Count == 0) return Both(mine, theirs);
            // Mêmes éléments modifiés, avec éventuellement des ajouts à la suite d'un côté ou des deux.
            if (mine.Count >= o.Count && theirs.Count >= o.Count)
            {
                var head = new List<ProtoField>();
                for (int i = 0; i < o.Count; i++) head.Add(Element(o[i], mine[i], theirs[i], path));
                head.AddRange(Both(mine.Skip(o.Count).ToList(), theirs.Skip(o.Count).ToList()));
                return head;
            }
            Conflicts++;
            return theirs;
        }

        /// <summary>Ajouts des deux mods : tous gardés, sauf doublons. Deux textes de même clé : le dernier l'emporte.</summary>
        private List<ProtoField> Both(List<ProtoField> mine, List<ProtoField> theirs)
        {
            var known = theirs.Select(Canon).ToHashSet();
            var names = theirs.Select(NameOf).Where(n => n != null).ToHashSet();
            var kept = new List<ProtoField>();
            foreach (var f in mine)
            {
                if (known.Contains(Canon(f))) continue;
                if (NameOf(f) is { } n && names.Contains(n)) { Conflicts++; continue; }
                kept.Add(f);
            }
            kept.AddRange(theirs);
            return kept;
        }

        private static string? NameOf(ProtoField f) =>
            Sub(f)?.Get(1) is { Wire: WireType.LengthDelimited } k && IsText(k.Bytes) ? k.String : null;

        /// <summary>Pour chaque élément d'origine, sa place dans l'autre liste (-1 = changé ou retiré) : plus longue suite commune.</summary>
        private static int[]? Match(List<ProtoField> o, List<ProtoField> x)
        {
            var a = o.Select(Canon).ToArray();
            var b = x.Select(Canon).ToArray();
            var map = new int[a.Length];
            Array.Fill(map, -1);
            int start = 0, endA = a.Length, endB = b.Length;
            while (start < endA && start < endB && a[start] == b[start]) { map[start] = start; start++; }
            while (endA > start && endB > start && a[endA - 1] == b[endB - 1]) { endA--; endB--; map[endA] = endB; }
            int n = endA - start, m = endB - start;
            if (n == 0 || m == 0) return map;
            if ((long)n * m > MaxTable) return null;
            var t = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    t[i, j] = a[start + i] == b[start + j] ? t[i + 1, j + 1] + 1 : Math.Max(t[i + 1, j], t[i, j + 1]);
            for (int i = 0, j = 0; i < n && j < m;)
            {
                if (a[start + i] == b[start + j]) { map[start + i] = start + j; i++; j++; }
                else if (t[i + 1, j] >= t[i, j + 1]) i++;
                else j++;
            }
            return map;
        }
    }
}
