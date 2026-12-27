using System.IO.Compression;
using System.Text;
using Sor4.Core.Formats;
using Sor4.Core.Game;
using Sor4.Core.Mods;

namespace Sor4.Core.Tests;

public class BigfileMergerTests
{
    private static ProtoField T(int n, string s) => ProtoField.CreateBytes(n, Encoding.UTF8.GetBytes(s));
    private static ProtoField V(int n, ulong v) => ProtoField.CreateVarint(n, v);
    private static ProtoField M(int n, params ProtoField[] f) => ProtoField.CreateMessage(n, Msg(f));
    private static ProtoMessage Msg(params ProtoField[] f) { var m = new ProtoMessage(); m.Fields.AddRange(f); return m; }

    private static Bigfile Bf(params (string Name, ProtoMessage M)[] e)
    {
        var bf = new Bigfile();
        foreach (var (n, m) in e) bf.Entries.Add(new BigfileEntry("X", n, m.ToBytes()));
        return bf;
    }

    private static (ProtoMessage M, MergeReport R) Merge(ProtoMessage o, ProtoMessage a, ProtoMessage b)
    {
        var (bf, r) = BigfileMerger.Merge(Bf(("e", o)), new[] { ("A", Bf(("e", a))), ("B", Bf(("e", b))) });
        return (ProtoMessage.Parse(bf.Entries[0].Payload), r);
    }

    [Fact]
    public void Different_fields_of_the_same_entry_are_both_kept()
    {
        var (m, r) = Merge(Msg(V(1, 10), M(2, V(1, 5), V(2, 6))), Msg(V(1, 99), M(2, V(1, 5), V(2, 6))), Msg(V(1, 10), M(2, V(1, 5), V(2, 77))));
        Assert.Equal(99ul, m.Get(1)!.Varint);
        Assert.Equal(77ul, m.GetPath("2.2")!.Varint);
        Assert.Empty(r.Conflicts);
        Assert.Equal(1, r.MergedCleanly);
    }

    [Fact]
    public void Same_value_changed_twice_last_mod_wins_and_is_reported()
    {
        var (m, r) = Merge(Msg(V(1, 10)), Msg(V(1, 20)), Msg(V(1, 30)));
        Assert.Equal(30ul, m.Get(1)!.Varint);
        var c = Assert.Single(r.Conflicts);
        Assert.Equal(("B", 1), (c.Winner, c.Values));
    }

    [Fact]
    public void Dropped_empty_values_and_reordered_fields_are_not_changes()
    {
        // B réécrit le fichier sans les valeurs vides et dans un autre ordre : le changement de A doit rester.
        var (m, r) = Merge(Msg(V(1, 0), T(2, ""), M(3, V(1, 0)), V(4, 7)), Msg(V(1, 5), T(2, "nom"), M(3, V(1, 0)), V(4, 7)), Msg(V(4, 7)));
        Assert.Equal(5ul, m.Get(1)!.Varint);
        Assert.Equal("nom", m.Get(2)!.String);
        Assert.Equal(0, r.Mods[1].Changed);
        // Remettre à zéro une vraie valeur, en revanche, est un changement.
        var (z, _) = Merge(Msg(V(1, 8), V(4, 7)), Msg(V(1, 8), V(4, 9)), Msg(V(4, 7)));
        Assert.Null(z.Get(1));
        Assert.Equal(9ul, z.Get(4)!.Varint);
    }

    [Fact]
    public void Lists_keep_additions_removals_and_edits_from_both()
    {
        ProtoField E(string k, ulong v) => M(6, T(1, k), V(2, v));
        var o = Msg(E("a", 1), E("b", 2), E("c", 3), E("d", 4));
        var a = Msg(E("neuf", 9), E("a", 1), E("b", 2), E("c", 3), E("d", 40), E("fin A", 5));
        var b = Msg(E("a", 1), E("c", 3), E("d", 4), E("fin B", 6));
        var (m, r) = Merge(o, a, b);
        Assert.Equal(new[] { "neuf", "a", "c", "d", "fin A", "fin B" }, m.GetAll(6).Select(f => f.AsMessage()!.Get(1)!.String));
        Assert.Equal(40ul, m.GetAll(6).ElementAt(3).AsMessage()!.Get(2)!.Varint);
        Assert.Empty(r.Conflicts);
        // Même clé ajoutée des deux côtés : une seule reste, celle du dernier.
        var (d, r2) = Merge(o, Msg(o.Fields.Append(E("x", 1)).ToArray()), Msg(o.Fields.Append(E("x", 2)).ToArray()));
        Assert.Equal(2ul, Assert.Single(d.GetAll(6), f => f.AsMessage()!.Get(1)!.String == "x").AsMessage()!.Get(2)!.Varint);
        Assert.Single(r2.Conflicts);
    }

    [Fact]
    public void Added_entries_are_kept_duplicates_survive_and_old_version_is_refused()
    {
        var one = Msg(V(1, 1)); var two = Msg(V(1, 2));
        var o = Bf(("e", one), ("e", two));
        var (bf, r) = BigfileMerger.Merge(o, new[] { ("A", Bf(("e", one), ("e", two), ("neuf", one))), ("B", Bf(("e", one), ("e", Msg(V(1, 3))))) });
        Assert.Equal(new[] { "e", "e", "neuf" }, bf.Entries.Select(e => e.Name));
        Assert.Equal(1ul, ProtoMessage.Parse(bf.Entries[0].Payload).Get(1)!.Varint);
        Assert.Equal(3ul, ProtoMessage.Parse(bf.Entries[1].Payload).Get(1)!.Varint);
        Assert.Equal(1, r.Mods[0].Added);
        Assert.Throws<InvalidOperationException>(() => BigfileMerger.Merge(o, new[] { ("Vieux", Bf(("e", one))) }));
    }

    [SampleFact]
    public void Real_game_merged_with_itself_is_unchanged()
    {
        var bf = Samples.Vanilla();
        var (m, r) = BigfileMerger.Merge(bf, new[] { ("A", Samples.Vanilla()), ("B", Samples.Vanilla()) });
        Assert.Equal(Samples.VanillaRaw(), m.ToRaw());
        Assert.Empty(r.Conflicts);
    }

    [SampleFact]
    public void Already_modified_game_uses_the_genuine_copy_left_in_data()
    {
        using var tmp = new TempDir();
        var modified = Samples.Vanilla();
        modified.Entries[0].Payload = modified.Entries[0].Payload.Concat(new byte[] { 0xF8, 0x7F, 1 }).ToArray();
        var fake = new FakeGame(tmp, "10813006", modified.ToCompressed());
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        var mod = studio.Mods.ImportZip(Zip(tmp, "a", Samples.Vanilla()), "Mod A");
        Assert.Contains("copie du jeu d'origine", studio.CombineRefusal(mod.Id));   // aucune copie sûre : refus expliqué
        string copy = Path.Combine(fake.Root, "data", "bigfile_rep8_backup");
        File.Copy(Samples.Require("bigfile.vanilla"), copy);
        Assert.Null(studio.CombineRefusal(mod.Id));
        File.Delete(copy);
        Assert.Null(studio.CombineRefusal(mod.Id));   // notre double suffit ensuite
    }

    private static string Zip(TempDir tmp, string name, Bigfile bf)
    {
        string zip = Path.Combine(tmp.Path, name + ".zip");
        using var z = ZipFile.Open(zip, ZipArchiveMode.Create);
        using var e = z.CreateEntry("data/bigfile").Open();
        e.Write(bf.ToCompressed());
        return zip;
    }

    [Fact]
    public void Studio_combines_mods_changes_priority_and_comes_back()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        string original = FileHash.Sha256File(fake.Bigfile);
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        const string axel = "characters/sor4_playables/chrsor4axel", roo = "characters/sor3_playables/chrsor3roo";
        Bigfile With(params (string Name, int Hp)[] hp)
        {
            var bf = FakeGame.MakeBigfile();
            foreach (var (n, h) in hp)
            {
                var e = bf.Find("CharacterData", n)!;
                var m = ProtoMessage.Parse(e.Payload);
                ScaledInt.Write(m.GetOrAddMessage(9), h);
                e.Payload = m.ToBytes();
            }
            return bf;
        }
        int Hp(string n) => (int)ScaledInt.ReadField(ProtoMessage.Parse(Bigfile.Load(fake.Bigfile).Find("CharacterData", n)!.Payload), 9)!.Value;

        var a = studio.Mods.ImportZip(Zip(tmp, "a", With((axel, 150))), "Mod A");
        var b = studio.Mods.ImportZip(Zip(tmp, "b", With((axel, 180), (roo, 170))), "Mod B");
        studio.ActivateMod(a.Id);
        Assert.Null(studio.CombineRefusal(b.Id));
        studio.ActivateMod(b.Id);
        Assert.True(studio.IsActive(a.Id) && studio.IsActive(b.Id));
        Assert.Equal((180, 170), (Hp(axel), Hp(roo)));
        Assert.Equal(axel, Assert.Single(studio.MergeReport()!.Conflicts).Name);

        studio.MakePriority(a.Id);
        Assert.Equal((150, 170), (Hp(axel), Hp(roo)));
        // Retirer un des deux mods : l'autre reste seul, avec toutes ses valeurs.
        studio.DeactivateMod(a.Id);
        Assert.Equal((180, 170), (Hp(axel), Hp(roo)));
        Assert.Null(studio.MergeReport());
        studio.ActivateMod(a.Id);
        // Remplacer au lieu de combiner.
        studio.ActivateMod(b.Id, combine: false);
        Assert.False(studio.IsActive(a.Id));
        Assert.Null(studio.MergeReport());

        // Mod d'une autre version : refusé avant de toucher au jeu.
        var old = With((roo, 111)); old.Entries.RemoveAt(old.Entries.Count - 1);
        var c = studio.Mods.ImportZip(Zip(tmp, "c", old), "Vieux");
        string before = FileHash.Sha256File(fake.Bigfile);
        Assert.NotNull(studio.CombineRefusal(c.Id));
        Assert.Throws<InvalidOperationException>(() => studio.ActivateMod(c.Id));
        Assert.Equal(before, FileHash.Sha256File(fake.Bigfile));
        Assert.True(studio.IsActive(b.Id) && !studio.IsActive(c.Id));

        studio.RestoreOriginal();
        Assert.Equal(original, FileHash.Sha256File(fake.Bigfile));
    }
}
