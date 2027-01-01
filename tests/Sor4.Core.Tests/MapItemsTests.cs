using Sor4.Core.Levels;
using Xunit;

namespace Sor4.Core.Tests;

/// <summary>Éditeur de carte : objets réglés un par un et zones de combat placées à la main.</summary>
public class MapItemsTests
{
    const string Vase = "objects/object_vase", Knife = "objects/pickup_knife", Apple = "objects/pickup_apple";

    static NewMapSpec Spec()
    {
        var s = new NewMapSpec { WidthPx = 20000, HeightPx = 1408, FloorBottomPx = 60, FloorTopPx = 420, Seed = 5 };
        foreach (var p in new[] { 0.1, 0.45, 0.8 }) s.Stops.Add(new MapStop { Position = p, Crates = 2, Enemies = { new StopEnemy { Character = "x", Count = 2 } } });
        return s;
    }

    static void Same((double X, double Y, string Object, string? Pickup) a, (double X, double Y, string Object, string? Pickup) b)
    { Assert.Equal(a.X, b.X, 2); Assert.Equal(a.Y, b.Y, 2); Assert.Equal(a.Object, b.Object); Assert.Equal(a.Pickup, b.Pickup); }

    [Fact]
    public void AjouterChangerRetirerNeToucheQuUnObjet()
    {
        var s = Spec(); var st = s.Stops[1]; var before = NewMapBuilder.CratePlaces(s, st);
        double x = NewMapBuilder.StopX(s, st) + 9;
        Assert.Null(MapItems.AddCrate(s, st, Vase, Knife, x, before[0].Y));
        var now = NewMapBuilder.CratePlaces(s, st);
        Assert.Equal(3, now.Count); Same(before[0], now[0]); Same(before[1], now[1]);
        Assert.Equal((Vase, Knife), (now[2].Object, now[2].Pickup)); Assert.Equal(x, now[2].X, 2);

        MapItems.Change(s, st, MapItemType.Crate, 0, null, "");
        Assert.Null(NewMapBuilder.CratePlaces(s, st)[0].Pickup);
        MapItems.Move(s, st, MapItemType.Crate, 2, x - 3, before[0].Y);
        Assert.Equal(Vase, NewMapBuilder.CratePlaces(s, st)[2].Object);
        MapItems.Remove(s, st, MapItemType.Crate, 0);
        var left = NewMapBuilder.CratePlaces(s, st);
        Assert.Equal(2, left.Count); Same(before[1], left[0]); Assert.Equal(Vase, left[1].Object);

        MapItems.FollowStop(st, kinds: true, contents: true);
        st.CrateChosen = true; st.CrateKind = "objects/object_armor";
        Assert.All(NewMapBuilder.CratePlaces(s, st), c => Assert.Equal("objects/object_armor", c.Object));
    }

    [Fact]
    public void DeplacerGardeLeTirageDeLEtape()
    {
        var s = Spec(); var st = s.Stops[0]; var c = NewMapBuilder.CratePlaces(s, st);
        MapItems.Move(s, st, MapItemType.Crate, 0, c[0].X + 2, c[0].Y);
        Assert.All(st.CrateSpots!, p => { Assert.Null(p.Kind); Assert.Null(p.Item); });
        Same(c[1], NewMapBuilder.CratePlaces(s, st)[1]);
    }

    [Fact]
    public void AuSolPiegesEvenementsEtRefus()
    {
        var s = Spec(); var st = s.Stops[0]; double x = NewMapBuilder.StopX(s, st) + 6, y = NewMapBuilder.Bottom + 2;
        st.GroundLoot = CrateLoot.Nothing;
        foreach (var it in new[] { Apple, Knife, Apple }) Assert.Null(MapItems.AddGround(s, st, it, x, y));
        Assert.Equal(new[] { Apple, Knife, Apple }, MapEffects.GroundPlaces(s, st).Select(g => g.Item));
        Assert.NotNull(MapItems.AddGround(s, st, Apple, x, y));

        Assert.Null(MapItems.AddTrap(s, st, TrapKind.Steam, x, y));
        Assert.Single(MapEffects.TrapPlaces(s, st));
        Assert.NotNull(MapItems.AddTrap(s, st, TrapKind.Lava, x, y));
        MapItems.Remove(s, st, MapItemType.Trap, 0);
        Assert.Equal(TrapKind.None, st.Trap);

        Assert.Null(MapItems.SetEvent(s, st, StopEvent.Gate, x, y));
        Assert.NotNull(MapItems.SetEvent(s, st, StopEvent.DoorBreak, x, y));
        while (st.Crates < NewMapBuilder.MaxCrates) Assert.Null(MapItems.AddCrate(s, st, Vase, null, x, y));
        Assert.NotNull(MapItems.AddCrate(s, st, Vase, null, x, y));

        s.Arena = "survival_dojo_0";
        Assert.NotNull(MapItems.AddCrate(s, s.Stops[1], Vase, null, x, y));
        Assert.NotNull(MapItems.AddTrap(s, s.Stops[1], TrapKind.Steam, x, y));
        Assert.NotNull(MapItems.SetEvent(s, s.Stops[1], StopEvent.Gate, x, y));
        Assert.Null(MapItems.AddTrap(s, s.Stops[1], TrapKind.Lava, x, y));
    }

    [Fact]
    public void ZonesPlaceesALaMainGardees()
    {
        var s = Spec(); s.StopsPlaced = true; (s.Stops[0], s.Stops[2]) = (s.Stops[2], s.Stops[0]);
        NewMapBuilder.Arrange(s);
        Assert.Equal(new[] { 0.1, 0.45, 0.8 }, s.Stops.Select(x => x.Position));
        var copy = System.Text.Json.JsonSerializer.Deserialize<NewMapSpec>(System.Text.Json.JsonSerializer.Serialize(s))!.Clone();
        Assert.Equal(0, NewMapBuilder.Densify(copy));
        Assert.Equal(new[] { 0.1, 0.45, 0.8 }, copy.Stops.Select(x => x.Position));

        s.Stops[1].Position = 0.12;   // ne tient plus : réparties régulièrement
        NewMapBuilder.Arrange(s);
        Assert.Equal(new[] { 0, 0.5, 1 }, s.Stops.Select(x => x.Position)); Assert.False(s.StopsPlaced);
        s.Stops[1].Position = 0.4;    // carte ordinaire : comme avant
        NewMapBuilder.Arrange(s);
        Assert.Equal(0.5, s.Stops[1].Position);
    }

    [Fact]
    public void ObjetInconnuRefuse()
    {
        var s = Spec(); NewMapBuilder.Validate(s, _ => true);
        s.Stops[0].CrateSpots = new() { new MapSpot { Kind = "objects/autre" } };
        Assert.Throws<InvalidDataException>(() => NewMapBuilder.Validate(s, _ => true));
        s.Stops[0].CrateSpots = new() { new MapSpot { Item = "characters/x" } };
        Assert.Throws<InvalidDataException>(() => NewMapBuilder.Validate(s, _ => true));
    }
}
