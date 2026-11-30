using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using Meitou.Simulation.Saving;

namespace Bathhouse.Bathing;

/// <summary>
/// Changing for the bath (docs/bathhouse.md "Robes"): a bather sitting down in a tub takes off its shirt, body armour, trousers and boots (never
/// its backpack, headgear, belt or weapons), puts each in its own main grid or bag, else in a locker of the tub's building, and changes into a
/// bathhouse robe from a robe rack there when one has a robe. After the soak it drops the robe, now a Dirty Robe, in a robe hamper there (on the
/// floor without one) and dresses again. One already wearing a robe (staff) keeps it. Each piece taken off carries a mark
/// (<see cref="ItemInstance.ModTag"/>, saved by the game) naming the bather, so it is found again wherever it lies, and one found nowhere is missing
/// (<see cref="TakeOff"/>).
/// </summary>
public static class Robes
{
    #region Changing

    /// <summary>
    /// The equipment sections a bather takes off: shirt, body armour, trousers and boots.
    /// </summary>
    public static readonly IReadOnlyList<string> Undressed = ["shirt", "armour", "legs", "boots"];

    /// <summary>
    /// The start of <see cref="Soak.Stowed"/> for a bather changed by marks, then the count of pieces it took off; any other value is a save from
    /// before them (one stowed record, or none).
    /// </summary>
    const string Marked = "*";

    /// <summary>
    /// The start of the mark on a piece a bather took off: then the bather's lasting id, a bar, and the piece's own mark from before.
    /// </summary>
    const string StowedMark = "bathhouse.stowed|";

    /// <summary>
    /// The mark on a robe a bather took from the lockers: then the bather's lasting id.
    /// </summary>
    const string RobeMark = "bathhouse.robe|";

    /// <summary>
    /// The bather undresses and changes into a robe from the building's lockers: true when it wears a robe now. <see cref="Soak.Changed"/> says
    /// whether there is anything to undo after the soak.
    /// </summary>
    public static bool PutOn(World world, int slot, string? building, Soak soak, PopulationData? data)
    {
        if (world.Characters.Cold(slot) is not { Inventory: { } root } cold) return false;

        string bather = BatherOf(soak);
        int stripped = Strip(root, Lockers(world, building), bather);
        bool own = Worn(root) is not null;
        bool robed = own || TakeRobe(world, root, cold, building, bather);

        soak.Changed = stripped > 0 || robed && !own;
        soak.Stowed = Marked + stripped.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (soak.Changed) Redress(cold, data);
        return robed;
    }

    /// <summary>
    /// The bather takes off the robe it took from the rack, drops it dirty in a robe hamper of the building and dresses again: the count of pieces
    /// it took off and found nowhere (taken from the locker or its pack).
    /// </summary>
    public static int TakeOff(World world, int slot, string? building, Soak soak, PopulationData? data)
    {
        if (!soak.Changed || world.Characters.Cold(slot) is not { Inventory: { } root } cold) return 0;

        int missing = 0;
        if (soak.Stowed.StartsWith(Marked, StringComparison.Ordinal))
        {
            string bather = BatherOf(soak);
            bool robe = DropRobe(root, item => item.ModTag == RobeMark + bather);
            int found = Dress(root, Lockers(world, building), bather, cold, item => Drop(world, slot, item));
            missing = Math.Max(0, StrippedOf(soak) - found);
            if (robe && Create(world, Ids.DirtyRobe) is { } dirty) Discard(world, slot, building, dirty);
        }
        else TakeOffOld(world, slot, building, soak, root, cold);

        soak.Changed = false;
        Redress(cold, data);
        return missing;
    }

    /// <summary>
    /// The bather a piece was taken off by (its mark's lasting id); null for a piece no bather took off.
    /// </summary>
    public static LastingId? OwnerOf(ItemInstance item)
    {
        if (!item.ModTag.StartsWith(StowedMark, StringComparison.Ordinal)) return null;

        var rest = item.ModTag.AsSpan(StowedMark.Length);
        int bar = rest.IndexOf('|');
        if (bar < 0) return null;

        var style = System.Globalization.NumberStyles.None;
        return ulong.TryParse(rest[..bar], style, System.Globalization.CultureInfo.InvariantCulture, out ulong id) ? new LastingId(id) : null;
    }

    /// <summary>
    /// Takes off the worn pieces in <see cref="Undressed"/> (not a robe, not one locked on), each into <paramref name="root"/>'s main grid or bag,
    /// else the first of <paramref name="lockers"/> with room, marked for <paramref name="bather"/>; a piece with room nowhere stays on. The count
    /// taken off.
    /// </summary>
    public static int Strip(Inventory root, IReadOnlyList<Inventory> lockers, string bather)
    {
        var worn = root.Items.Where(i => Undressed.Contains(i.Section) && i.Record != Ids.Robe && !i.LockedOn).ToList();
        return worn.Count(item => Stow(root, lockers, item, StowedMark + bather + "|" + item.ModTag));
    }

    /// <summary>
    /// Puts back on every piece marked for <paramref name="bather"/>, from <paramref name="root"/>'s grids or <paramref name="lockers"/>, with its
    /// own mark again; one no slot takes goes into the grid, and one with no room there to <paramref name="drop"/>. The count found.
    /// </summary>
    public static int Dress(Inventory root, IReadOnlyList<Inventory> lockers, string bather, CharacterCold? cold, Action<ItemInstance> drop)
    {
        string mark = StowedMark + bather + "|";
        int found = 0;
        foreach (var store in lockers.Prepend(root))
        {
            foreach (var item in store.All().Where(i => i.ModTag.StartsWith(mark, StringComparison.Ordinal) && IsGrid(i.Section)).ToList())
            {
                store.Remove(item);
                item.ModTag = item.ModTag[mark.Length..];
                if (!InventoryCommands.TryEquip(root, item, cold) && !root.Add(item)) drop(item);
                found++;
            }
        }

        return found;
    }

    #endregion

    #region Robe

    /// <summary>
    /// Where bathers find robes, in order: the robe racks, then the lockers (robes kept there before the racks).
    /// </summary>
    static readonly string[] RobeStores = [Ids.RobeRack, Ids.Lockers];

    /// <summary>
    /// The bather puts on a robe from the building's robe racks, marked as taken for <paramref name="bather"/>: false when no rack has one or the
    /// robe's slot does not take it.
    /// </summary>
    static bool TakeRobe(World world, Inventory root, CharacterCold cold, string? building, string bather)
    {
        if (StoreWithRobe(world, building) is not { } locker || Create(world, Ids.Robe) is not { } robe) return false;

        robe.ModTag = RobeMark + bather;
        if (!InventoryCommands.TryEquip(root, robe, cold)) return false;

        locker.Inventory.RemoveOne(locker.Robe);
        return true;
    }

    /// <summary>
    /// Takes off the worn robe <paramref name="taken"/> picks; false for none.
    /// </summary>
    static bool DropRobe(Inventory root, Func<ItemInstance, bool> taken)
    {
        if (Worn(root) is not { } robe || !taken(robe)) return false;

        root.Items.Remove(robe);
        return true;
    }

    /// <summary>
    /// A save from before the marks: the bather drops the robe it wears and puts back on the one piece it stowed, by record.
    /// </summary>
    static void TakeOffOld(World world, int slot, string? building, Soak soak, Inventory root, CharacterCold cold)
    {
        if (!DropRobe(root, _ => true)) return;

        var stowed = soak.Stowed.Length == 0 ? null : root.All().FirstOrDefault(i => i.Record == soak.Stowed && IsGrid(i.Section));
        if (stowed is not null) Unstow(root, stowed, cold);
        if (Create(world, Ids.DirtyRobe) is { } dirty) Discard(world, slot, building, dirty);
    }

    #endregion

    #region Steps

    /// <summary>
    /// The robe the character wears; null for none.
    /// </summary>
    static ItemInstance? Worn(Inventory root) => root.Items.Find(i => i.Record == Ids.Robe && InventoryCommands.IsEquipmentSection(i.Section));

    /// <summary>
    /// Whether a section is the main grid or the bag's.
    /// </summary>
    static bool IsGrid(string section) => section is "main" or "backpack_content";

    /// <summary>
    /// The first finished robe rack of the building holding a robe, else the first locker (robes kept there before the racks), with that robe; null
    /// for none.
    /// </summary>
    static (Inventory Inventory, ItemInstance Robe)? StoreWithRobe(World world, string? building)
    {
        if (building is null) return null;

        foreach (string piece in RobeStores)
        {
            foreach (var site in world.Buildings.All)
            {
                if (site.Record != piece || site.Parent != building || !site.Complete) continue;
                if (world.Machines.Find(site.Id)?.Storage is not { } store) continue;
                if (store.Items.Find(i => i.Record == Ids.Robe) is { } robe) return (store, robe);
            }
        }

        return null;
    }

    /// <summary>
    /// The building's finished lockers' stores.
    /// </summary>
    static IReadOnlyList<Inventory> Lockers(World world, string? building)
    {
        if (building is null) return [];

        return
        [
            .. world.Buildings.All
                .Where(s => s.Record == Ids.Lockers && s.Parent == building && s.Complete)
                .Select(s => world.Machines.Find(s.Id)?.Storage)
                .OfType<Inventory>(),
        ];
    }

    /// <summary>
    /// The count of pieces the bather took off (<see cref="Soak.Stowed"/> after <see cref="Marked"/>); 0 for a save from before the count.
    /// </summary>
    static int StrippedOf(Soak soak) =>
        int.TryParse(soak.Stowed.AsSpan(Marked.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
            out int count)
            ? count
            : 0;

    /// <summary>
    /// The mark naming the bather on what it takes off: its lasting id.
    /// </summary>
    static string BatherOf(Soak soak) => soak.Bather.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Moves a worn piece, marked <paramref name="mark"/>, into the main grid, else the bag, else the first locker with room; false (still worn,
    /// its own mark back) with room nowhere.
    /// </summary>
    static bool Stow(Inventory root, IReadOnlyList<Inventory> lockers, ItemInstance worn, string mark)
    {
        var (section, x, y, own) = (worn.Section, worn.X, worn.Y, worn.ModTag);
        root.Items.Remove(worn);
        worn.ModTag = mark;
        if (root.Add(worn) || lockers.Any(locker => locker.Add(worn))) return true;

        worn.ModTag = own;
        worn.Section = section;
        worn.X = x;
        worn.Y = y;
        root.Items.Add(worn);
        return false;
    }

    /// <summary>
    /// Puts a stowed piece back on; one that no longer fits its slot goes back into the grid.
    /// </summary>
    static void Unstow(Inventory root, ItemInstance item, CharacterCold cold)
    {
        root.Remove(item);
        if (!InventoryCommands.TryEquip(root, item, cold)) root.Add(item);
    }

    /// <summary>
    /// A new item of a record; null when the world has no item factory.
    /// </summary>
    static ItemInstance? Create(World world, string record) => world.Systems.OfType<ProductionSystem>().FirstOrDefault()?.Items.Create(record);

    /// <summary>
    /// Puts a dirty robe in the first robe hamper of the building with room, else on the floor at the bather's feet.
    /// </summary>
    static void Discard(World world, int slot, string? building, ItemInstance dirty)
    {
        foreach (var site in world.Buildings.All)
        {
            if (site.Record != Ids.RobeHamper || site.Parent != building || building is null || !site.Complete) continue;

            if (world.Machines.Find(site.Id)?.Storage is { } hamper && hamper.Add(dirty)) return;
        }

        Drop(world, slot, dirty);
    }

    /// <summary>
    /// Drops an item on the floor at the character's feet.
    /// </summary>
    static void Drop(World world, int slot, ItemInstance item)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        world.GroundItems.Drop(item, hot.Position, hot.Yaw);
    }

    /// <summary>
    /// Builds the character's look again from what it wears now, as the game does when its kit changes: the look's body and seed with the worn
    /// items and limbs. The engine has no public call for it yet; its fighter (armour cover) catches up at the engine's next refresh.
    /// </summary>
    static void Redress(CharacterCold cold, PopulationData? data)
    {
        if (data?.Appearances is not { } source || cold.Inventory is not { } root || cold.Appearance is not { Animal: null } look) return;
        if ((look.Loadout?.Appearance.Record ?? look.Body?.Record) is not { } body) return;

        var faction = (uint)cold.Faction < (uint)data.Factions.Count ? data.Db.Find(data.Factions[cold.Faction].Id) : null;
        if (SavedKit.LoadoutOf(body, SavedKit.FromInventory(root), data.Db, look.Loadout?.Seed ?? 0, faction) is not { } kit) return;

        SavedKit.SetLimbs(kit, cold.Medical, data.Db);
        if (source.Create(cold.RecordId, kit, cold.Shaved) is { } updated) cold.Appearance = updated;
    }

    #endregion
}
