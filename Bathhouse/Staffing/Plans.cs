using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;

namespace Bathhouse.Staffing;

/// <summary>
/// What each staff job does next (docs/bathhouse.md "Staff"), as an errand of stops; null when its job has nothing to do. A plan only reads the
/// world: the stops' ends move the goods, checking again that they are still there. <paramref name="expects"/>: whether a guest is on the way to a
/// counter or waits at it (<see cref="Clientele.Expects"/>).
/// </summary>
public sealed class Plans(Soaks soaks, TubCare care, Func<string, bool> expects)
{
    #region State

    /// <summary>
    /// Game hours a clerk stands at the counter before its job is asked again.
    /// </summary>
    public const double ClerkShift = 1;

    /// <summary>
    /// Game hours taking or putting goods takes at a stop.
    /// </summary>
    public const double Handling = 0.05;

    /// <summary>
    /// The most units staff carry at once.
    /// </summary>
    public const int Armful = 10;

    /// <summary>
    /// The soap a laundry runner keeps in the washing machine.
    /// </summary>
    public const int SoapKept = 3;

    /// <summary>
    /// Game hours a massage attendant works before it checks again whether a bed is taken.
    /// </summary>
    public const double AttendSpell = 0.1;

    /// <summary>
    /// The errand of a role's job at its piece, for the character at <paramref name="slot"/>; null for nothing to do.
    /// </summary>
    public Queue<Leg>? Plan(World world, int slot, StaffRole role, string? site)
    {
        if (site is null || world.Buildings.Find(site) is not { Complete: true, Destroyed: false } piece) return null;

        var legs = role switch
        {
            StaffRole.Clerk => Clerk(world, slot, piece),
            StaffRole.Scrubber => Scrub(world, piece),
            StaffRole.Laundry => Laundry(world, slot, piece),
            StaffRole.Tea => Tea(world, slot, piece.Parent),
            StaffRole.Massage => Attend(world, piece),
            _ => Water(world, slot, piece),
        };
        return legs is null ? null : new Queue<Leg>(legs);
    }

    #endregion

    #region Clerk

    /// <summary>
    /// The towels and the soap a clerk keeps in its counter: an armful of each.
    /// </summary>
    public const int CounterStock = Armful;

    /// <summary>
    /// Whether a guest is on the way to a counter or waits at it.
    /// </summary>
    public bool Expects(string counter) => expects(counter);

    /// <summary>
    /// The clerk stands at the use node behind its counter for a shift, facing it; between guests it stocks the shelves first.
    /// </summary>
    Leg[] Clerk(World world, int slot, BuildSite counter)
    {
        var stock = expects(counter.Id) ? null : Restock(world, slot, counter);
        return stock ?? [new Leg(WorkSpots.Behind(counter), ClerkShift, (_, _) => true, Face: counter.Position)];
    }

    /// <summary>
    /// The clerk's next stocking trip, to the first of its shelves that runs short: put what it carries there, else fetch it from a store. With none
    /// short, it takes what it still carries back to its rack. Null for nothing to do.
    /// </summary>
    static Leg[]? Restock(World world, int slot, BuildSite counter)
    {
        if (counter.Parent is not { } building || Goods.Carried(world, slot) is not { } bag) return null;

        foreach (var (shelf, item, full) in Shelves(world, building, counter))
        {
            int need = HasRoom(world, Goods.StoreOf(world, shelf), item) ? full - Goods.Count(Goods.StoreOf(world, shelf), item) : 0;
            if (need <= 0) continue;

            var put = new Leg(WorkSpots.Front(shelf), Handling, (w, s) => Put(w, s, shelf, item, need));
            if (Goods.Count(bag, item) > 0) return [put];

            // The washing machine takes soap only from the stores, so the clerk leaves it what a laundry runner loads.
            int kept = item == Ids.Soap ? SoapKept : 0;
            if (!HasRoom(world, bag, item) || StoreWith(world, building, item, kept) is not { } store) continue;

            return [Pick(store, item, Math.Min(need, Goods.Count(Goods.StoreOf(world, store), item) - kept)), put];
        }

        return Return(world, bag, building, Ids.Towel, Ids.TowelRack) ?? Return(world, bag, building, Ids.Soap, Ids.SoapShelf);
    }

    /// <summary>
    /// What a clerk keeps full, in order: the building's massage stations with towels, then its counter with towels and soap.
    /// </summary>
    static IEnumerable<(BuildSite Shelf, string Item, int Full)> Shelves(World world, string building, BuildSite counter)
    {
        foreach (var station in Goods.PiecesIn(world, building, Ids.MassageStation))
            yield return (station, Ids.Towel, FurnitureRecords.CapacityOf(Ids.MassageStation));

        yield return (counter, Ids.Towel, CounterStock);
        yield return (counter, Ids.Soap, CounterStock);
    }

    /// <summary>
    /// Takes a carried item back to a rack of its own with room; null when it carries none or no rack takes it.
    /// </summary>
    static Leg[]? Return(World world, Inventory bag, string building, string item, string rackRecord)
    {
        if (Goods.Count(bag, item) == 0 || WithRoom(world, building, rackRecord, item) is not { } rack) return null;

        return [new Leg(WorkSpots.Front(rack), Handling, (w, s) => Put(w, s, rack, item))];
    }

    #endregion

    #region Attendant and scrubber

    /// <summary>
    /// The massage attendant stands at its station's work spot for a spell while someone lies on a paired bed and the station holds a towel.
    /// </summary>
    static Leg[]? Attend(World world, BuildSite station) =>
        Massage.Busy(world, station) ? [new Leg(WorkSpots.Front(station), AttendSpell, (_, _) => true)] : null;

    /// <summary>
    /// The scrubber scrubs the tub its job is at once it was used and nobody soaks in it, which gives back every clean use. It walks to the tub's
    /// front, steps in and scrubs inside the tub, then steps back out.
    /// </summary>
    Leg[]? Scrub(World world, BuildSite piece)
    {
        var tub = Tubs.All(world).FirstOrDefault(t => t.Site.Id == piece.Id);
        if (tub is null || !care.NeedsScrub(tub.Site.Id) || !Empty(tub)) return null;

        string id = tub.Site.Id;
        double hours = AnimationRecords.WholeScrubs(TubCare.HoursFor(tub.Kind));
        string bar = tub.Kind == TubKind.Blood ? WorkBars.Mopping : WorkBars.Scrubbing;
        return [new Leg(Tubs.ApproachOf(tub), hours, (_, _) => Scrubbed(id), Tubs.ScrubAt(tub), bar)];
    }

    /// <summary>
    /// Marks a tub scrubbed.
    /// </summary>
    bool Scrubbed(string tub)
    {
        care.Scrubbed(tub);
        return true;
    }

    /// <summary>
    /// Whether no soak holds a seat in the tub.
    /// </summary>
    bool Empty(Tub tub) => !soaks.All.Any(s => s.Tub == tub.Site.Id);

    #endregion

    #region Water carrier

    /// <summary>
    /// How far (world units, flat) a well may stand from the cistern for its carrier to draw from it.
    /// </summary>
    public const float WellReach = 3000;

    /// <summary>
    /// The water carrier's next errand while the cistern has room: pour carried Water in, else draw an armful from the nearest well and pour it in.
    /// </summary>
    static Leg[]? Water(World world, int slot, BuildSite cistern)
    {
        if (Cisterns.Room(world, cistern) is not (> 0 and var room)) return null;

        var pour = new Leg(WorkSpots.Front(cistern), Handling, (w, s) => Pour(w, s, cistern));
        if (Goods.Count(Goods.Carried(world, slot), FurnitureRecords.Water) > 0) return [pour];
        if (Cisterns.Well(world, cistern, WellReach) is not { } well) return null;

        int most = Math.Min(Armful, room);
        return [new Leg(well.Position, Handling, (w, s) => Draw(w, s, well, most)), pour];
    }

    /// <summary>
    /// Takes up to <paramref name="most"/> Water out of a well's output into the carrier's inventory.
    /// </summary>
    static bool Draw(World world, int slot, BuildSite well, int most)
    {
        if (world.Machines.Find(well.Id)?.Output is not { } output || Goods.Carried(world, slot) is not { } carried) return false;

        int taken = 0;
        while (taken < most && output.Count > 0 && Goods.Make(world, FurnitureRecords.Water) is { } unit && carried.Add(unit))
        {
            output.Count--;
            taken++;
        }

        if (taken > 0) world.Machines.Touch();
        return taken > 0;
    }

    /// <summary>
    /// Pours the carried Water into the cistern's output, as much as it holds.
    /// </summary>
    static bool Pour(World world, int slot, BuildSite cistern)
    {
        if (world.Machines.Find(cistern.Id)?.Output is not { } held || Goods.Carried(world, slot) is not { } carried) return false;

        while (!held.Full && Goods.Take(carried, FurnitureRecords.Water)) held.Count++;
        world.Machines.Touch();
        return true;
    }

    #endregion

    #region Laundry

    /// <summary>
    /// The washer's crafts: each clean item, the dirty one it is washed from, the hamper that holds those and where the clean ones go.
    /// </summary>
    static readonly (string Clean, string Dirty, string Hamper)[] Washes =
    [
        (Ids.Towel, Ids.DirtyTowel, Ids.Hamper),
        (Ids.Robe, Ids.DirtyRobe, Ids.RobeHamper),
    ];

    /// <summary>
    /// The laundry runner's next errand, in order: load what the washer's current craft takes, put away carried clean goods, take dirty goods the
    /// washer does not take now back to their hamper, unload the washer's finished goods, fetch dirty goods for the queued crafts, top up the soap.
    /// </summary>
    static Leg[]? Laundry(World world, int slot, BuildSite washer)
    {
        if (world.Machines.Find(washer.Id) is not { Craft: { } state } machine || washer.Parent is not { } building) return null;

        var carried = Goods.Carried(world, slot);
        if (Washes.Any(w => Goods.Count(carried, w.Dirty) > 0 && Room(machine, w.Dirty) > 0) || Goods.Count(carried, Ids.Soap) > 0 && Room(machine, Ids.Soap) > 0)
            return [new Leg(WorkSpots.Front(washer), Handling, (w, s) => Load(w, s, washer))];

        return PutAway(world, carried, building) ?? Unload(world, washer, state, building) ?? Fetch(world, washer, machine, state, building);
    }

    /// <summary>
    /// Takes carried clean goods to where they go, else carried dirty goods back to a hamper with room.
    /// </summary>
    static Leg[]? PutAway(World world, Inventory? carried, string building)
    {
        foreach (var (clean, dirty, hamper) in Washes)
        {
            if (Goods.Count(carried, clean) > 0 && CleanTarget(world, building, clean) is { } shelf)
                return [new Leg(WorkSpots.Front(shelf), Handling, (w, s) => Put(w, s, shelf, clean))];
            if (Goods.Count(carried, dirty) > 0 && WithRoom(world, building, hamper, dirty) is { } back)
                return [new Leg(WorkSpots.Front(back), Handling, (w, s) => Put(w, s, back, dirty))];
        }

        return null;
    }

    /// <summary>
    /// Takes the washer's first finished goods that have somewhere to go there.
    /// </summary>
    static Leg[]? Unload(World world, BuildSite washer, CraftState state, string building)
    {
        foreach (var (clean, _, _) in Washes)
        {
            if (!state.Done.Any(d => d.Record == clean) || CleanTarget(world, building, clean) is not { } shelf) continue;

            return
            [
                new Leg(WorkSpots.Front(washer), Handling, (w, s) => TakeClean(w, s, washer, clean)),
                new Leg(WorkSpots.Front(shelf), Handling, (w, s) => Put(w, s, shelf, clean)),
            ];
        }

        return null;
    }

    /// <summary>
    /// Fetches the dirty goods the queued crafts of the current kind still need from a hamper, else soap from a store. Only as many as those crafts
    /// use: the washer drops what is left in its sections when the next craft takes another item.
    /// </summary>
    static Leg[]? Fetch(World world, BuildSite washer, Machine machine, CraftState state, string building)
    {
        if (state.Queue.Count == 0) return null;

        var current = state.Queue[0].Option;
        if (Washes.FirstOrDefault(w => w.Clean == current.Item) is { Dirty: { } dirty, Hamper: { } hamperRecord })
        {
            int run = state.Queue.TakeWhile(j => j.Option.Key == current.Key).Count();
            int most = Math.Min(Armful, Math.Min(Room(machine, dirty), run - InputCount(machine, dirty)));
            var hamper = Goods.PiecesIn(world, building, hamperRecord).FirstOrDefault(h => Goods.Count(Goods.StoreOf(world, h), dirty) > 0);
            if (most > 0 && hamper is not null) return [Pick(hamper, dirty, most), new Leg(WorkSpots.Front(washer), Handling, (w, s) => Load(w, s, washer))];
        }

        var store = StoreWith(world, building, Ids.Soap);
        if (store is null || InputCount(machine, Ids.Soap) >= SoapKept || Room(machine, Ids.Soap) == 0) return null;

        return [Pick(store, Ids.Soap, SoapKept), new Leg(WorkSpots.Front(washer), Handling, (w, s) => Load(w, s, washer))];
    }

    /// <summary>
    /// Where clean goods go: towels to the first rack, else counter, robes to the first robe rack, in the building with room for one.
    /// </summary>
    static BuildSite? CleanTarget(World world, string building, string clean) =>
        clean == Ids.Robe
            ? WithRoom(world, building, Ids.RobeRack, Ids.Robe)
            : WithRoom(world, building, Ids.TowelRack, Ids.Towel) ?? WithRoom(world, building, Ids.Counter, Ids.Towel);

    /// <summary>
    /// The first piece of a record in the building with room for one of an item; null for none.
    /// </summary>
    static BuildSite? WithRoom(World world, string building, string piece, string item) =>
        Goods.PiecesIn(world, building, piece)
            .FirstOrDefault(s => HasRoom(world, Goods.StoreOf(world, s), item));

    /// <summary>
    /// Puts the carried goods the washer's sections take (dirty goods of the current craft, soap) into them, as many as fit.
    /// </summary>
    static bool Load(World world, int slot, BuildSite washer)
    {
        if (world.Machines.Find(washer.Id) is not { } machine || Goods.Carried(world, slot) is not { } carried) return false;

        foreach (var input in machine.Inputs.Where(i => !i.Idle && (i.Item == Ids.Soap || Washes.Any(w => w.Dirty == i.Item))))
        {
            while (input.Count < input.Recipe.Capacity && Goods.Take(carried, input.Item)) input.Count++;
        }

        world.Machines.Touch();
        return true;
    }

    /// <summary>
    /// Takes up to an armful of a clean record out of the washer's finished goods into the runner's inventory.
    /// </summary>
    static bool TakeClean(World world, int slot, BuildSite washer, string clean)
    {
        if (world.Machines.Find(washer.Id)?.Craft is not { } state || Goods.Carried(world, slot) is not { } carried) return false;

        int taken = 0;
        while (taken < Armful && state.Done.Find(d => d.Record == clean) is { } done && Goods.Make(world, clean) is { } unit && carried.Add(unit))
        {
            if (--done.Quantity <= 0) state.Done.Remove(done);
            taken++;
        }

        if (taken > 0) world.Machines.Touch();
        return taken > 0;
    }

    /// <summary>
    /// Free places in a machine's input for a record (0 without such an input).
    /// </summary>
    static int Room(Machine machine, string record) =>
        machine.Inputs.Where(i => i.Takes(record)).Sum(i => Math.Max(0, i.Recipe.Capacity - i.Count));

    /// <summary>
    /// The units of a record in a machine's inputs.
    /// </summary>
    static int InputCount(Machine machine, string record) =>
        machine.Inputs.Where(i => i.Item == record).Sum(i => i.Count);

    #endregion

    #region Tea

    /// <summary>
    /// The tea server's next errand: put carried Used Tea Sets in a used tea rack, deliver carried Tea Sets to a table with room, take a table's
    /// Used Tea Sets to a rack, or bring Tea Sets from a store to a table with room (up to <see cref="TeaTables.Sets"/> on it).
    /// </summary>
    static Leg[]? Tea(World world, int slot, string? building)
    {
        if (building is null) return null;

        var bag = Goods.Carried(world, slot);
        if (Goods.Count(bag, Ids.UsedTeaSet) > 0 && TeaStore(world, building, Ids.UsedTeaSet, room: true) is { } rack)
            return [new Leg(WorkSpots.Front(rack), Handling, (w, s) => Put(w, s, rack, Ids.UsedTeaSet))];

        var tables = Goods.PiecesIn(world, building, Ids.TeaTable).ToList();
        var open = tables.FirstOrDefault(t => TableRoom(world, t) > 0);
        if (Goods.Count(bag, Ids.TeaSet) > 0 && open is not null)
        {
            int room = TableRoom(world, open);
            return [new Leg(WorkSpots.Front(open), Handling, (w, s) => Put(w, s, open, Ids.TeaSet, room))];
        }

        var used = tables.FirstOrDefault(t => Goods.Count(Goods.StoreOf(world, t), Ids.UsedTeaSet) > 0);
        if (used is not null && RackWithRoom(world, building) is { } bin)
            return [Pick(used, Ids.UsedTeaSet, TeaTables.Sets), new Leg(WorkSpots.Front(bin), Handling, (w, s) => LoadRack(w, s, bin))];

        if (open is null || TeaStore(world, building, Ids.TeaSet, room: false) is not { } stock) return null;

        int most = TableRoom(world, open);
        return [Pick(stock, Ids.TeaSet, most), new Leg(WorkSpots.Front(open), Handling, (w, s) => Put(w, s, open, Ids.TeaSet, most))];
    }

    /// <summary>
    /// The building's first used tea rack with room in its input for a Used Tea Set; null for none.
    /// </summary>
    static BuildSite? RackWithRoom(World world, string building) =>
        Goods.PiecesIn(world, building, Ids.UsedTeaRack).FirstOrDefault(r => world.Machines.Find(r.Id) is { } m && Room(m, Ids.UsedTeaSet) > 0);

    /// <summary>
    /// Puts the carried Used Tea Sets into a rack's input, as many as fit.
    /// </summary>
    static bool LoadRack(World world, int slot, BuildSite rack)
    {
        if (world.Machines.Find(rack.Id) is not { } machine || Goods.Carried(world, slot) is not { } carried) return false;

        bool any = false;
        foreach (var input in machine.Inputs.Where(i => i.Item == Ids.UsedTeaSet))
        {
            while (input.Count < input.Recipe.Capacity && Goods.Take(carried, Ids.UsedTeaSet))
            {
                input.Count++;
                any = true;
            }
        }

        if (any) world.Machines.Touch();
        return any;
    }

    /// <summary>
    /// How many more Tea Sets a tea table takes: <see cref="TeaTables.Sets"/> less the sets on it, fresh and used.
    /// </summary>
    static int TableRoom(World world, BuildSite table)
    {
        var store = Goods.StoreOf(world, table);
        return Math.Max(0, TeaTables.Sets - Goods.Count(store, Ids.TeaSet) - Goods.Count(store, Ids.UsedTeaSet));
    }

    /// <summary>
    /// The first store in the building that takes a record and is not a tea table or counter, the record's own store first (a tea set
    /// cabinet): with room for it, or holding one.
    /// </summary>
    static BuildSite? TeaStore(World world, string building, string record, bool room) =>
        world.Buildings.All
            .OrderBy(s => s.Record != OwnStore(record))
            .FirstOrDefault(s => IsTeaStore(world, s, building, record, room));

    /// <summary>
    /// The piece made to hold a tea record (null for another record).
    /// </summary>
    static string? OwnStore(string record) => record switch
    {
        Ids.TeaSet => Ids.TeaSetCabinet,
        _ => null,
    };

    /// <summary>
    /// Whether a site is a finished store in the building, not a tea table or counter, that takes a record: with room for it, or holding one.
    /// </summary>
    static bool IsTeaStore(World world, BuildSite site, string building, string record, bool room)
    {
        if (site.Parent != building || !site.Complete || site.Destroyed || site.Record is Ids.TeaTable or Ids.Counter) return false;
        if (world.Machines.Find(site.Id) is not { Data.IsStorage: true, Storage: { } store } machine) return false;
        if (!machine.Data.Accepts(record, Meitou.Data.Fcs.FcsRecordType.Item)) return false;

        return room ? Goods.Make(world, record) is { } unit && store.HasRoomFor(unit) : Goods.Count(store, record) > 0;
    }

    #endregion

    #region Moving goods

    /// <summary>
    /// The first storage piece in the building (not a hamper, a counter or a massage station) holding more than <paramref name="kept"/> of an item;
    /// null for none.
    /// </summary>
    static BuildSite? StoreWith(World world, string building, string item, int kept = 0) =>
        world.Buildings.All.FirstOrDefault(s => s.Parent == building && s.Complete && !s.Destroyed
            && s.Record is not (Ids.Hamper or Ids.RobeHamper or Ids.Counter or Ids.MassageStation)
            && world.Machines.Find(s.Id) is { Data.IsStorage: true, Storage: { } store } && Goods.Count(store, item) > kept);

    /// <summary>
    /// Whether an inventory has room for one more of an item; false for no inventory.
    /// </summary>
    static bool HasRoom(World world, Inventory? inventory, string item) =>
        inventory is not null && Goods.Make(world, item) is { } unit && inventory.HasRoomFor(unit);

    /// <summary>
    /// A stop that takes up to <paramref name="most"/> of a record from a piece's storage into the staff member's inventory.
    /// </summary>
    static Leg Pick(BuildSite from, string record, int most) => new(WorkSpots.Front(from), Handling, (w, s) => Take(w, s, from, record, most));

    /// <summary>
    /// Takes up to <paramref name="most"/> of a record from a piece's storage into the staff member's inventory.
    /// </summary>
    static bool Take(World world, int slot, BuildSite from, string record, int most)
    {
        if (Goods.StoreOf(world, from) is not { } store || Goods.Carried(world, slot) is not { } bag) return false;

        return Goods.Move(world, store, bag, record, most) > 0;
    }

    /// <summary>
    /// Puts up to <paramref name="most"/> of a carried record into a piece's storage.
    /// </summary>
    static bool Put(World world, int slot, BuildSite to, string record, int most = int.MaxValue)
    {
        if (Goods.StoreOf(world, to) is not { } store || Goods.Carried(world, slot) is not { } bag) return false;

        return Goods.Move(world, bag, store, record, most) > 0;
    }

    #endregion
}
