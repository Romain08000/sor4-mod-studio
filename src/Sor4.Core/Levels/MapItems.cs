namespace Sor4.Core.Levels;

/// <summary>Ce que l'éditeur de carte pose un par un dans une zone de combat.</summary>
public enum MapItemType { Crate, Ground, Trap }

/// <summary>
/// Objets d'une zone de combat réglés un par un (1.6.0) : ajout à un endroit précis, type, contenu, retrait.
/// Ajouter ou retirer un objet ne change ni la place, ni le type, ni le contenu des autres.
/// Chaque ajout renvoie la raison du refus, ou null quand c'est fait.
/// </summary>
public static class MapItems
{
    /// <summary>Places actuelles des objets de l'étape, avec leur type et leur contenu du moment.</summary>
    public static List<MapSpot> Pinned(NewMapSpec s, MapStop stop, MapItemType type)
    {
        var (spots, now) = type switch
        {
            MapItemType.Crate => (stop.CrateSpots, NewMapBuilder.CratePlaces(s, stop).Select(c => (c.X, c.Y, Kind: (string?)c.Object, Item: (string?)(c.Pickup ?? ""))).ToList()),
            MapItemType.Ground => (stop.GroundSpots, MapEffects.GroundPlaces(s, stop).Select(g => (g.X, g.Y, Kind: (string?)null, Item: (string?)g.Item)).ToList()),
            _ => (stop.TrapSpots, MapEffects.TrapPlaces(s, stop).Select(t => (t.X, t.Y, Kind: (string?)null, Item: (string?)null)).ToList()),
        };
        return now.Select((p, i) =>
        {
            var spot = spots != null && i < spots.Count && spots[i] != null ? spots[i].Clone() : MapSpot.FromGame(s, stop, p.X, p.Y);
            spot.Kind = p.Kind; spot.Item = p.Item;
            return spot;
        }).ToList();
    }

    static void Store(MapStop stop, MapItemType type, List<MapSpot> spots)
    {
        switch (type)
        {
            case MapItemType.Crate: stop.CrateSpots = spots; stop.Crates = spots.Count; break;
            case MapItemType.Ground: stop.GroundSpots = spots; stop.GroundItems = spots.Count; break;
            default: stop.TrapSpots = spots; if (spots.Count == 0) stop.Trap = TrapKind.None; else stop.Traps = spots.Count; break;
        }
    }

    public static string? AddCrate(NewMapSpec s, MapStop stop, string kind, string? item, double x, double y)
    {
        if (s.Arena != null) return "Dans une arène, les objets cassables sont apportés par la Survie du jeu : on ne peut pas en ajouter.";
        if (stop.Crates >= NewMapBuilder.MaxCrates) return $"Au plus {NewMapBuilder.MaxCrates} objets cassables par zone de combat.";
        return Add(s, stop, MapItemType.Crate, kind, item ?? "", x, y);
    }

    public static string? AddGround(NewMapSpec s, MapStop stop, string item, double x, double y) =>
        MapEffects.GroundPlaces(s, stop).Count >= MapEffects.MaxGroundItems
            ? $"Au plus {MapEffects.MaxGroundItems} objets posés au sol par zone de combat." : Add(s, stop, MapItemType.Ground, null, item, x, y);

    public static string? AddTrap(NewMapSpec s, MapStop stop, TrapKind kind, double x, double y)
    {
        if (s.Arena != null && !NewMapBuilder.TrapWorksInArena(kind)) return "Ce piège ne s'affiche pas en Survie : choisissez les jets de lave.";
        if (stop.Trap != TrapKind.None && stop.Trap != kind) return "Une zone de combat n'a qu'une sorte de piège : retirez d'abord ceux qui y sont.";
        if (stop.Trap != TrapKind.None && Math.Clamp(stop.Traps, 1, MapEffects.MaxTraps) >= MapEffects.MaxTraps) return $"Au plus {MapEffects.MaxTraps} pièges par zone de combat.";
        var spots = Pinned(s, stop, MapItemType.Trap);
        stop.Trap = kind; spots.Add(MapSpot.FromGame(s, stop, x, y));
        Store(stop, MapItemType.Trap, spots);
        return null;
    }

    /// <summary>Événement de l'étape : la grille et la porte se posent le long du mur, les lance-flammes en profondeur.</summary>
    public static string? SetEvent(NewMapSpec s, MapStop stop, StopEvent e, double x, double y)
    {
        if (s.Arena != null) return "Une arène n'a pas d'événement : la Survie apporte les siens.";
        if (stop.Event != StopEvent.None && stop.Event != e) return "Une étape n'a qu'un événement : retirez d'abord celui qui y est (clic droit).";
        var at = MapSpot.FromGame(s, stop, x, y);
        stop.Event = e; stop.EventSpot = e == StopEvent.FlameThrowers ? new MapSpot { Depth = at.Depth } : new MapSpot { X = at.X };
        return null;
    }

    static string? Add(NewMapSpec s, MapStop stop, MapItemType type, string? kind, string? item, double x, double y)
    {
        var spots = Pinned(s, stop, type);
        var spot = MapSpot.FromGame(s, stop, x, y); spot.Kind = kind; spot.Item = item;
        spots.Add(spot);
        Store(stop, type, spots);
        return null;
    }

    /// <summary>Copie un élément dans une autre zone, à la même place relative (un peu à côté s'il reste dans la sienne). Renvoie la raison du refus, ou null.</summary>
    public static string? Copy(NewMapSpec s, MapStop from, MapItemType type, int index, MapStop to)
    {
        var spots = Pinned(s, from, type); if (index < 0 || index >= spots.Count) return "Cet élément n'existe plus.";
        var spot = Beside(spots[index], from == to); var (x, y) = spot.ToGame(s, to);
        return type switch
        {
            MapItemType.Crate => AddCrate(s, to, spot.Kind!, spot.Item, x, y),
            MapItemType.Ground => AddGround(s, to, spot.Item!, x, y),
            _ => AddTrap(s, to, from.Trap, x, y),
        };
    }

    public static string? CopyProp(MapStop from, int index, MapStop to)
    {
        if (index < 0 || index >= from.Props.Count) return "Cet élément n'existe plus.";
        if (to.Props.Count >= MapProps.MaxPerStop) return $"Au plus {MapProps.MaxPerStop} éléments du jeu par zone de combat.";
        var p = from.Props[index].Clone(); p.Spot = Beside(p.Spot, from == to); to.Props.Add(p); return null;
    }

    public static string? CopyEvent(MapStop from, MapStop to)
    {
        if (from.Event == StopEvent.None) return "Cet élément n'existe plus.";
        if (to.Event != StopEvent.None) return "Cette zone a déjà un événement : retirez-le d'abord.";
        to.Event = from.Event; to.EventSpot = from.EventSpot?.Clone(); return null;
    }

    private static MapSpot Beside(MapSpot p, bool same)
    {
        p = p.Clone(); if (same) p.X += p.X > .5 ? -.08 : .08; return p;
    }

    public static void Remove(NewMapSpec s, MapStop stop, MapItemType type, int index)
    {
        var spots = Pinned(s, stop, type);
        if (index < 0 || index >= spots.Count) return;
        spots.RemoveAt(index);
        Store(stop, type, spots);
    }

    /// <summary>Change le type ou le contenu d'un seul objet.</summary>
    public static void Change(NewMapSpec s, MapStop stop, MapItemType type, int index, string? kind, string? item)
    {
        var spots = Pinned(s, stop, type);
        if (index < 0 || index >= spots.Count) return;
        if (kind != null) spots[index].Kind = kind;
        if (item != null) spots[index].Item = item;
        Store(stop, type, spots);
    }

    /// <summary>Déplace un seul objet ; les autres gardent leur place actuelle, et tous leur tirage.</summary>
    public static void Move(NewMapSpec s, MapStop stop, MapItemType type, int index, double x, double y)
    {
        var old = type switch { MapItemType.Crate => stop.CrateSpots, MapItemType.Ground => stop.GroundSpots, _ => stop.TrapSpots };
        var spots = Pinned(s, stop, type);
        if (index < 0 || index >= spots.Count) return;
        for (int i = 0; i < spots.Count; i++)
        {
            var o = old != null && i < old.Count ? old[i] : null;
            if (i == index) spots[i] = MapSpot.FromGame(s, stop, x, y);
            spots[i].Kind = o?.Kind; spots[i].Item = o?.Item;
        }
        switch (type) { case MapItemType.Crate: stop.CrateSpots = spots; break; case MapItemType.Ground: stop.GroundSpots = spots; break; default: stop.TrapSpots = spots; break; }
    }

    /// <summary>Réglage commun changé dans la carte « Étapes » : il reprend la main sur les choix faits objet par objet, sans toucher aux places.</summary>
    public static void FollowStop(MapStop stop, bool kinds = false, bool contents = false, bool ground = false)
    {
        foreach (var p in stop.CrateSpots ?? new()) { if (p == null) continue; if (kinds) p.Kind = null; if (contents) p.Item = null; }
        if (ground) foreach (var p in stop.GroundSpots ?? new()) if (p != null) p.Item = null;
    }

    internal static void Check(NewMapSpec s)
    {
        foreach (var st in s.Stops)
        {
            if ((st.CrateSpots ?? new()).FirstOrDefault(p => p?.Kind != null && NewMapBuilder.CrateKinds.All(k => k.Path != p.Kind)) is { } bad)
                throw new InvalidDataException("Objet cassable inconnu : " + bad.Kind);
            if ((st.CrateSpots ?? new()).Concat(st.GroundSpots ?? new()).FirstOrDefault(p => !string.IsNullOrEmpty(p?.Item) && !p.Item.StartsWith("objects/pickup_", StringComparison.Ordinal)) is { } no)
                throw new InvalidDataException("Objet à ramasser inconnu : " + no.Item);
        }
    }
}
