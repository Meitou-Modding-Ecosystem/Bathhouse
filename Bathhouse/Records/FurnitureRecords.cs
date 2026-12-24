using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace Bathhouse.Records;

/// <summary>
/// The tubs, service furniture and decorations (docs/bathhouse.md "Furniture"). Each is a copy of a game building for its look until the
/// mod's own models land. Tubs are storages that take nothing (<see cref="Use.JobPost"/>), so no game or mod AI (a town bar's, Fiefdom's) sits in
/// them and haulers never fill them: bathing is the mod's code.
/// </summary>
static class FurnitureRecords
{
    /// <summary>
    /// What a piece does in the game's own rules.
    /// </summary>
    enum Use
    {
        /// <summary>
        /// Nothing: a tub, a decoration, the review board.
        /// </summary>
        None,

        /// <summary>
        /// A storage box (the game's General storage).
        /// </summary>
        Storage,

        /// <summary>
        /// A lockable storage box.
        /// </summary>
        LockedStorage,

        /// <summary>
        /// Storage for its own goods only (the game's Resource storage with a <c>limit inventory</c>, <see cref="Limits"/>), so haulers never fill
        /// it with other things.
        /// </summary>
        Limited,

        /// <summary>
        /// A lockable store haulers never fill: the lockers, which hold only what bathers take off (<see cref="SetPrivate"/>).
        /// </summary>
        LockedPrivate,

        /// <summary>
        /// Keeps the model's own functionality (the bed, the shop counter).
        /// </summary>
        Model,

        /// <summary>
        /// A storage that takes nothing (the game's Resource storage with an <c>itemtype limit</c> no item has): only so that a Shift + right click
        /// gives the selection a job there, which the mod turns into its own (a tub's Tub scrubber).
        /// </summary>
        JobPost,

        /// <summary>
        /// Storage for Water only (the game's Resource storage, limited as the Water Tower is): the boilers' supply.
        /// </summary>
        Water,
    }

    /// <summary>
    /// One piece: its id and name, the game building it copies (string id, then name), what it does and its text.
    /// </summary>
    sealed record Spec(string Id, string Name, string ModelId, string ModelName, Use Use, string Text);

    /// <summary>
    /// The game's General storage functionality: any item, worked by nobody.
    /// </summary>
    const string GeneralStorage = "2950-gamedata.base";

    /// <summary>
    /// The game's Resource storage functionality, which the Water Tower limits to Water.
    /// </summary>
    const string ResourceStorage = "1518-gamedata.base";

    /// <summary>
    /// The game's Water item.
    /// </summary>
    public const string Water = "1914-gamedata.base";

    /// <summary>
    /// The storage grid of the hamper, towel rack, soap shelf, tea table and lockers, in inventory cells.
    /// </summary>
    const int StorageWidth = 8, StorageHeight = 8;

    /// <summary>
    /// The check-in counter's storage grid, in inventory cells: room for its towels and soap. The game's Shop Counter's grid is a trader's, and its
    /// window ran off a 1920 x 1200 screen (Matthew's game).
    /// </summary>
    const int CounterWidth = 12, CounterHeight = 10;

    /// <summary>
    /// The only items each <see cref="Use.Limited"/> piece takes.
    /// </summary>
    static readonly Dictionary<string, string[]> Limits = new()
    {
        [Ids.Hamper] = [Ids.DirtyTowel],
        [Ids.Counter] = [Ids.Towel, Ids.Soap],
        [Ids.MassageStation] = [Ids.Towel],
        [Ids.RobeHamper] = [Ids.DirtyRobe],
        // Two listed so the grid is the rack's own (one listed item makes it that item's footprint, and a robe never stacks); the ARMOUR type
        // limit keeps the Dirty Robe (an ITEM) out of haulers' reach (SetRobeRack).
        [Ids.RobeRack] = [Ids.Robe, Ids.DirtyRobe],
        [Ids.TowelRack] = [Ids.Towel],
        [Ids.SoapShelf] = [Ids.Soap],
        // Two items in a grid of four tea sets' footprints: the table holds four sets, fresh or used.
        [Ids.TeaTable] = [Ids.TeaSet, Ids.UsedTeaSet],
        [Ids.TeaShelf] = [Ids.GreenfruitTea],
        [Ids.TeawareShelf] = [Ids.Teaware],
        [Ids.TeaSetCabinet] = [Ids.TeaSet],
    };

    /// <summary>
    /// How many units each piece limited to one item holds, its <c>stackable bonus mult</c>: the game makes such a storage one cell of the item's
    /// footprint, whose stack starts from 1 in a limited storage and is multiplied by the mult (engine <c>Inventory.LimitOf</c>), as the game's
    /// own stores (Storage: Hemp 250, Water Tank 100).
    /// </summary>
    static readonly Dictionary<string, int> Capacity = new()
    {
        [Ids.Hamper] = 50,
        [Ids.RobeHamper] = 20,
        [Ids.TowelRack] = 50,
        // Few, so the station does not hoard the clean towels.
        [Ids.MassageStation] = 5,
        [Ids.SoapShelf] = 100,
        [Ids.TeaShelf] = 50,
        [Ids.TeawareShelf] = 20,
        [Ids.TeaSetCabinet] = 20,
    };

    /// <summary>
    /// How many units a piece limited to one item holds (<see cref="Capacity"/>); 0 for any other piece.
    /// </summary>
    public static int CapacityOf(string record) => Capacity.GetValueOrDefault(record);

    /// <summary>
    /// What a wall hanging costs to build, in Building Materials (the Tea Set Display's).
    /// </summary>
    const int WallHangingMaterials = 2;

    /// <summary>
    /// The wall art and tapestry look like the game's faction banners, which are town signs: an exterior obstacle (<c>path mode</c> 2) costing 300
    /// Building Materials. A hanging is interior furniture that leaves the navmesh alone and costs <see cref="WallHangingMaterials"/>.
    /// </summary>
    static void SetWallHanging(FcsRecord record)
    {
        record.Ints["build materials"] = WallHangingMaterials;
        record.Ints["path mode"] = 0;
        record.Bools["is sign"] = false;
        record.Bools["is exterior furniture"] = false;
        record.Bools["is interior furniture"] = true;
    }

    /// <summary>
    /// The tea table's grid, in inventory cells: four tea sets' footprints (2 x 2 each), so it holds <see cref="Customers.TeaTables.Sets"/> sets.
    /// </summary>
    const int TeaTableCells = 4;

    /// <summary>
    /// The tea table's build cost (Matthew's): the game's Building Materials, Iron Plates and Fabrics.
    /// </summary>
    static readonly (string Item, int Count, int Unused)[] TeaTableCost = [("580-gamedata.base", 3, 0), ("42159-gamedata.base", 1, 0), ("584-gamedata.base", 4, 0)];

    /// <summary>
    /// The game's Raw Meat, the blood bath's extra build cost.
    /// </summary>
    const string RawMeat = "42243-rebirth.mod";

    /// <summary>
    /// How much raw meat the blood bath costs to build.
    /// </summary>
    const int BloodBathMeat = 10;

    /// <summary>
    /// How to use a tub, the end of every tub's description.
    /// </summary>
    static readonly string TubUse = ModText.Mark("Build it in a building with a steam boiler that is switched on, powered and has Water. Select your people and press"
        + " Take a bath on its panel, or let checked-in customers use it. It stays clean for one soak per seat; with none left it is dirty and makes"
        + " a worse soak, and customers pick a tub that is still clean first. A Tub scrubber (panel button) scrubs a used tub once nobody is in it.");

    /// <summary>
    /// Every piece, in id order.
    /// </summary>
    static readonly Spec[] Specs =
    [
        new(Ids.WaterTank, ModText.Mark("Bathhouse Water Tank"), "12839-nodes_otto.mod", "Small Water Tank", Use.Water,
            ModText.Mark("Holds only Water, which the steam boilers in the same building drink every day. Without Water the tubs stay cold.")),
        new(Ids.SmallTub, ModText.Mark("Small Tub"), "5351-furniture_otto.mod", "Wooden Barrel", Use.JobPost,
            ModText.Mark("A soaking tub for one.") + " " + TubUse),
        new(Ids.MediumTub, ModText.Mark("Medium Tub"), "896-gamedata.base", "Large Barrels", Use.JobPost,
            ModText.Mark("A soaking tub for two.") + " " + TubUse),
        new(Ids.LargeTub, ModText.Mark("Large Bath"), "895-gamedata.base", "Booze Barrels", Use.JobPost,
            ModText.Mark("A communal bath for four.") + " " + TubUse),
        new(Ids.OilBath, ModText.Mark("Oil Bath"), "49382-rebirth.mod", "Booze Barrel", Use.JobPost,
            ModText.Mark("A vat of warm machine oil for skeleton guests.") + " " + TubUse),
        new(Ids.BloodBath, ModText.Mark("Blood Bath"), "2642-Cannibals.mod", "Cannibal Butcher Table", Use.JobPost,
            ModText.Mark("A grim soak for grim guests. Other bathers refuse a building that has one, and the Holy Nation and United Cities disapprove.") + " " + TubUse),
        new(Ids.MassageBed, ModText.Mark("Massage Bed"), "3460-otto.mod", "Bed", Use.Model,
            ModText.Mark("Customers lie here for a massage. Build a massage station within 5 m in the same building: each bed pairs with the nearest one."
            + " Heals bandaged wounds four times as fast while its attendant works the station. Your own people only use it when ordered to.")),
        new(Ids.MassageStation, ModText.Mark("Massage Station"), "3471-otto.mod", "Small Table", Use.Limited,
            ModText.Mark("Holds up to 5 towels, which the Bathhouse clerk and haulers (Shift + right click the station) bring. Give one of your people"
            + " its Massage attendant job (panel button, or right click the station and pick Work as): they come over while someone lies on a"
            + " massage bed within 5 m of it. Each hour of massage pays by the attendant's Dexterity (up to 300 an hour at 100), which the work"
            + " trains a little, and a massage uses one towel. Set the massage price on its panel.")),
        new(Ids.Counter, ModText.Mark("Check-in Counter"), "3469-otto.mod", "Shop Counter", Use.Limited,
            ModText.Mark("The heart of the bathhouse: customers come to it from 6:00 to 22:00 while it stands in a building with a warm tub. Give one of"
            + " your people its Bathhouse clerk job (panel button, or right click the counter and pick Work as). The clerk stands at the green mark"
            + " behind it and, between guests, stocks it and the building's massage stations with towels and soap from the building's stores."
            + " Shift + right click the counter to have haulers stock it too. Set prices and open it on its panel.")),
        new(Ids.Lockers, ModText.Mark("Lockers"), "1532622-rebirth.mod", "Crossbow Locker", Use.LockedPrivate,
            ModText.Mark("Holds bathers' clothes, and locks; haulers leave it alone. Bathers in the same building take off their shirt, armour, trousers"
            + " and boots and keep them in their inventory, or here when it is full. Taking a bather's things out of here is theft to anyone"
            + " who sees it, and a bather who finds its things gone may blame bandits, accuse you or attack.")),
        new(Ids.Hamper, ModText.Mark("Towel Hamper"), "5355-furniture_otto.mod", "Small Barrel", Use.Limited,
            ModText.Mark("Holds only dirty towels. Used towels land here, and a Laundry runner takes them to the washing machine.")),
        new(Ids.TowelRack, ModText.Mark("Towel Rack"), "3470-otto.mod", "Shelf", Use.Limited,
            ModText.Mark("Holds only clean towels, up to 50. Check-ins and soaks take towels from it, and a Laundry runner refills it from the washing machine.")),
        new(Ids.TeaTable, ModText.Mark("Tea Table"), "3471-otto.mod", "Small Table", Use.Limited,
            ModText.Mark("Seats four, one on each edge, and holds up to four tea sets. Arriving customers have tea here before their bath, each drinking from"
            + " its own set and leaving it used on the table; one sits only where a tea set is ready. A Tea server (panel button) brings tea sets"
            + " from a tea set cabinet and takes the used ones to a used tea rack. Set the tea price on its panel.")),
        new(Ids.TeaShelf, ModText.Mark("Tea Shelf"), "3470-otto.mod", "Shelf", Use.Limited,
            ModText.Mark("Holds only greenfruit tea, up to 50. Haulers bring it from the tea dryer; the tea bench's worker takes it from here.")),
        new(Ids.RobeRack, ModText.Mark("Robe Rack"), "3470-otto.mod", "Shelf", Use.Limited,
            ModText.Mark("Holds only clean bathhouse robes, up to 10. Bathers in the same building put on a robe from here while they soak, and a Laundry"
            + " runner refills it from the washing machine.")),
        new(Ids.RobeHamper, ModText.Mark("Robe Hamper"), "5355-furniture_otto.mod", "Small Barrel", Use.Limited,
            ModText.Mark("Holds only dirty robes. Bathers drop their robe here after a soak (on the floor without one).")),
        new(Ids.ReviewBoard, ModText.Mark("Review Board"), "54552-Newwworld.mod", "banner_traders", Use.None,
            ModText.Mark("Decoration: a notice board for guests' reviews.")),
        new(Ids.ZenGarden, ModText.Mark("Zen Garden"), "50606-Newwworld.mod", "Carpet: Rusty Rug", Use.None, ModText.Mark("Decoration: raked gravel and three stones.")),
        new(Ids.WallArt, ModText.Mark("Wall Art"), "43324-changes_otto.mod", "banner_empire", Use.None, ModText.Mark("Decoration: an ink painting of the desert.")),
        new(Ids.Tapestry, ModText.Mark("Tapestry"), "43322-changes_otto.mod", "banner_holy", Use.None, ModText.Mark("Decoration: a woven hanging of cranes in flight.")),
        new(Ids.Statue, ModText.Mark("Statue"), "42325-changes_otto.mod", "Emperor Statue", Use.None, ModText.Mark("Decoration: a weathered stone figure, seated in thought.")),
        new(Ids.TowelHanger, ModText.Mark("Towel Hanger"), "5360-furniture_otto.mod", "Wall Shelf 1", Use.None, ModText.Mark("Decoration: a peg rail with towels.")),
        new(Ids.TeaDisplay, ModText.Mark("Tea Set Display"), "12618-nodes_otto.mod", "Wall Shelf 2", Use.None, ModText.Mark("Decoration: a shelf of teaware on show.")),
        new(Ids.SoapShelf, ModText.Mark("Soap Shelf"), "3470-otto.mod", "Shelf", Use.Limited,
            ModText.Mark("Holds only soap, up to 100 bars. Haulers bring it from the soap press; check-ins and the Laundry runner take soap from it.")),
        new(Ids.TeawareShelf, ModText.Mark("Teaware Shelf"), "3470-otto.mod", "Shelf", Use.Limited,
            ModText.Mark("Holds only clean teaware, up to 20. Haulers bring it from the pottery kiln and the used tea racks, and the tea"
            + " bench's worker takes it from here.")),
        new(Ids.TeaSetCabinet, ModText.Mark("Tea Set Cabinet"), "3470-otto.mod", "Shelf", Use.Limited,
            ModText.Mark("Holds only tea sets, up to 20. Haulers bring them from the tea bench; the Tea server takes them to the tea tables.")),
        new(Ids.MonkeyWallArt, ModText.Mark("Monkey Wall Art"), "43324-changes_otto.mod", "banner_empire", Use.None,
            ModText.Mark("Decoration: a rusted iron plaque of a monkey in samurai armour, sitting in meditation. Hangs on the wall.")),
        new(Ids.OkranDiorama, ModText.Mark("Okran Diorama"), "42325-changes_otto.mod", "Emperor Statue", Use.None,
            ModText.Mark("Decoration: a carved diorama of Okran striking down a skeleton samurai.")),
        new(Ids.BonedogStatue, ModText.Mark("Bonedog Statue"), "42325-changes_otto.mod", "Emperor Statue", Use.None,
            ModText.Mark("Decoration: an armoured bonedog on a plinth, a sword in its jaws.")),
        new(Ids.GorilloStatue, ModText.Mark("Gorillo Statue"), "42325-changes_otto.mod", "Emperor Statue", Use.None,
            ModText.Mark("Decoration: a squatting gorillo on a plinth, grinning down at the guests.")),
    ];

    /// <summary>
    /// A piece's description in the player's language: a tub's lead and its <see cref="TubUse"/> each translated.
    /// </summary>
    static string Text(string text)
    {
        if (!text.EndsWith(" " + TubUse, StringComparison.Ordinal)) return ModText.Get(text);

        string lead = text[..^(TubUse.Length + 1)];
        return ModText.Get(lead) + " " + ModText.Get(TubUse);
    }

    /// <summary>
    /// Every piece.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase game) => Specs.Select(s => Piece(game, s));

    /// <summary>
    /// One piece: the model's look and size, the functionality its use asks for, in the bathhouse build-menu list with its text.
    /// </summary>
    static FcsRecord Piece(GameDatabase game, Spec spec)
    {
        var standIn = RecordKit.Model(game, FcsRecordType.Building, spec.ModelId, spec.ModelName);
        var model = OwnLook(game, spec.Id) ?? standIn;
        string[] skip = spec.Use == Use.Model ? ["upgrades to", "produces"] : ["functionality", "upgrades to", "produces"];
        var record = RecordKit.Copy(model, spec.Id, spec.Name, skip);

        if (spec.Use == Use.Model && model != standIn) KeepWork(standIn, record);
        if (spec.Id == Ids.MassageBed && model != standIn) KeepUseNodes(standIn, record);
        if (model != standIn && WorkSpots.Measured(spec.Id)) AddWorkNodes(record, spec.Id);

        SetUse(record, spec);
        record.Strings["building category"] = RecordKit.BuildCategory;
        record.Strings["Description"] = Text(spec.Text);
        record.Bools["creates player town"] = true;

        if (spec.Id == Ids.BloodBath) AddMeat(record);
        EffectRecords.Attach(record, spec.Id);
        if (spec.Id == Ids.Counter) SetGrid(record, CounterWidth, CounterHeight);
        if (spec.Id == Ids.TeaTable) SetTeaTable(record);
        if (spec.Id == Ids.RobeRack) SetRobeRack(game, record);
        if (spec.Id is Ids.WallArt or Ids.Tapestry or Ids.MonkeyWallArt) SetWallHanging(record);
        return record;
    }

    /// <summary>
    /// The building the structure import made from the piece's own model (docs/structures.md), when the data has it; null to copy the game's
    /// stand-in (tests and tools that read the game without the deployed mod).
    /// </summary>
    internal static GameRecord? OwnLook(GameDatabase game, string piece) =>
        Ids.LookOf(piece) is { } look && game.Find(look) is { Type: FcsRecordType.Building } building ? building : null;


    /// <summary>
    /// A piece that works as its stand-in (the massage bed lies a customer down as the game's bed, the counter sells as the game's shop counter)
    /// keeps the stand-in's functionality, inventory and <c>output rate</c> (a bed's healing factor) on its own look. With no use node a sleeper lies
    /// at the piece's origin, facing its way.
    /// </summary>
    static void KeepWork(GameRecord standIn, FcsRecord record)
    {
        RecordKit.CopyLinks(standIn, record, "functionality");
        RecordKit.CopyLinks(standIn, record, "limit inventory");
        if (standIn.Floats.TryGetValue("output rate", out float rate)) record.Floats["output rate"] = rate;
        record.Bools["has inventory"] = standIn.Bools.GetValueOrDefault("has inventory");
        foreach (string size in (string[])["storage size width", "storage size height"])
        {
            if (standIn.Ints.TryGetValue(size, out int value)) record.Ints[size] = value;
            else record.Ints.Remove(size);
        }
    }

    /// <summary>
    /// The game's use node (NODE_USE, node type 4): where a sleeper lies in a bed and where a machine's operator stands.
    /// </summary>
    const string UseNodeRecord = "1183-gamedata.base";

    /// <summary>
    /// How far above the game Bed's node a massage bed's sleeper lies, in ground units (0.1 m): the model's mattress is higher than the Bed's, and
    /// at the Bed's height the customer lay sunk into it (**Observed**, Matthew's game).
    /// </summary>
    const float LieRaise = 5;

    /// <summary>
    /// Gives the massage bed on its own model one of the game Bed's use nodes, scaled as the Bed scales it. The Bed lies along local X with a node
    /// beside each long side (z +11.18 and -11.05, the second turned 180 degrees, so they face opposite ways), and the side a sleeper comes from
    /// decides where its head goes. The model lies along X (its .json <c>yaw</c> 0) with its head rest at -X and keeps only the -Z node, so every
    /// sleeper lies the same way (Forgotten Buildings' Bed with Pillow keeps the same one), raised by <see cref="LieRaise"/>.
    /// </summary>
    static void KeepUseNodes(GameRecord standIn, FcsRecord record)
    {
        float own = record.Floats.GetValueOrDefault("scale", 1);
        float scale = standIn.GetFloat("scale", 1) / own;
        var node = standIn.Instances.Values
            .Where(i => i.Target == UseNodeRecord)
            .OrderBy(i => i.Position.Z)
            .FirstOrDefault();
        if (node is null) return;

        var at = node.Position * scale + Raised(own);
        record.Instances.Add(new FcsInstance { Id = node.Id, Target = UseNodeRecord, Position = at, Rotation = node.Rotation });
    }

    /// <summary>
    /// <see cref="LieRaise"/> in the record's own units (the game multiplies node positions by the building's <c>scale</c>).
    /// </summary>
    static Vector3 Raised(float scale) => new(0, LieRaise / scale, 0);

    /// <summary>
    /// Adds the piece's use nodes (<see cref="WorkSpots.UseNodes"/>).
    /// </summary>
    internal static void AddWorkNodes(FcsRecord record, string piece)
    {
        foreach (var (at, yaw) in WorkSpots.UseNodes(piece)) AddUseNode(record, at, yaw);
    }

    /// <summary>
    /// Adds a use node at <paramref name="at"/> (building units), turned <paramref name="yaw"/> radians about Y.
    /// </summary>
    static void AddUseNode(FcsRecord record, Vector3 at, float yaw)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        record.Instances.Add(new FcsInstance { Id = $"usenode{record.Instances.Count + 1}", Target = UseNodeRecord, Position = at, Rotation = turn });
    }

    /// <summary>
    /// Sets the piece's storage grid to <paramref name="width"/> by <paramref name="height"/> cells.
    /// </summary>
    static void SetGrid(FcsRecord record, int width, int height)
    {
        record.Ints["storage size width"] = width;
        record.Ints["storage size height"] = height;
    }

    /// <summary>
    /// Gives the piece the functionality, inventory and lock its use asks for.
    /// </summary>
    static void SetUse(FcsRecord record, Spec spec)
    {
        var use = spec.Use;
        bool storage = use is Use.Storage or Use.LockedStorage;
        record.Bools["has inventory"] = storage || use == Use.Model && record.Bools.GetValueOrDefault("has inventory");
        record.Bools["has lock"] = use is Use.LockedStorage or Use.LockedPrivate;

        if (storage)
        {
            RecordKit.Links(record, "functionality", (GeneralStorage, 0, 0));
            record.Ints["storage size width"] = StorageWidth;
            record.Ints["storage size height"] = StorageHeight;
        }

        if (use == Use.Water) SetWater(record);
        if (use == Use.JobPost) SetJobPost(record);
        if (use == Use.Limited) SetLimited(record, Limits[spec.Id], Capacity.GetValueOrDefault(spec.Id, 1));
        if (use == Use.LockedPrivate) SetPrivate(record);
    }

    /// <summary>
    /// Makes the piece a store for its own goods only; one limited to a single item holds <paramref name="capacity"/> of it.
    /// </summary>
    static void SetLimited(FcsRecord record, string[] items, int capacity)
    {
        record.Bools["has inventory"] = true;
        RecordKit.Links(record, "functionality", (ResourceStorage, 0, 0));
        RecordKit.Links(record, "limit inventory", items.Select(i => (i, 0, 100)).ToArray());
        record.Ints["storage size width"] = StorageWidth;
        record.Ints["storage size height"] = StorageHeight;
        if (items.Length == 1) record.Floats["stackable bonus mult"] = capacity;
    }

    /// <summary>
    /// Makes the piece a store that takes nothing: a Resource storage whose <c>itemtype limit</c> is BUILDING, a type no item has, so the hauling AI
    /// finds nothing to put there (<c>MachineData.Accepts</c>). A one-cell grid.
    /// </summary>
    static void SetJobPost(FcsRecord record)
    {
        record.Bools["has inventory"] = true;
        RecordKit.Links(record, "functionality", (ResourceStorage, 0, 0));
        record.References.Remove("limit inventory");
        record.Ints["itemtype limit"] = (int)FcsRecordType.Building;
        SetGrid(record, 1, 1);
    }

    /// <summary>
    /// Makes the piece a store haulers never fill (a <see cref="SetJobPost"/> store, nothing has its type) with the storage grid: the player may
    /// still put anything in by hand (<c>MachineData.TakesByHand</c>).
    /// </summary>
    static void SetPrivate(FcsRecord record)
    {
        SetJobPost(record);
        SetGrid(record, StorageWidth, StorageHeight);
    }

    /// <summary>
    /// Makes the piece a Water store, as the game's Water Tower is.
    /// </summary>
    static void SetWater(FcsRecord record)
    {
        record.Bools["has inventory"] = true;
        RecordKit.Links(record, "functionality", (ResourceStorage, 0, 0));
        RecordKit.Links(record, "limit inventory", (Water, 0, 100));
        record.Ints["storage size width"] = StorageWidth;
        record.Ints["storage size height"] = StorageHeight;
    }

    /// <summary>
    /// The robe rack's robes: <see cref="RobeRackColumns"/> side by side, <see cref="RobeRackRows"/> rows of them.
    /// </summary>
    const int RobeRackColumns = 5, RobeRackRows = 2;

    /// <summary>
    /// The game's Monk Robe, which the bathhouse robe copies (its footprint too).
    /// </summary>
    const string MonkRobe = "2189-gamedata.base";

    /// <summary>
    /// The robe rack takes ARMOUR (<c>itemtype limit</c>), so of its two listed items haulers bring only robes (<c>MachineData.Accepts</c>), in a
    /// grid of <see cref="RobeRackColumns"/> x <see cref="RobeRackRows"/> robes' footprints (<see cref="RobeRackGrid"/>).
    /// </summary>
    static void SetRobeRack(GameDatabase game, FcsRecord record)
    {
        var robe = RecordKit.Model(game, FcsRecordType.Armour, MonkRobe, "Monk Robe");
        var (width, height) = RobeRackGrid(robe.GetInt("inventory footprint width", 1), robe.GetInt("inventory footprint height", 1));

        record.Ints["itemtype limit"] = (int)FcsRecordType.Armour;
        SetGrid(record, width, height);
    }

    /// <summary>
    /// The robe rack's grid in cells for a robe of the given footprint.
    /// </summary>
    static (int Width, int Height) RobeRackGrid(int robeWidth, int robeHeight) =>
        (Math.Max(1, robeWidth) * RobeRackColumns, Math.Max(1, robeHeight) * RobeRackRows);

    /// <summary>
    /// The tea table's grid (<see cref="TeaTableCells"/>) and build cost (<see cref="TeaTableCost"/>, in place of the model's).
    /// </summary>
    static void SetTeaTable(FcsRecord record)
    {
        SetGrid(record, TeaTableCells, TeaTableCells);
        RecordKit.Links(record, "construction", TeaTableCost);
    }

    /// <summary>
    /// Adds raw meat to the blood bath's build cost.
    /// </summary>
    static void AddMeat(FcsRecord record)
    {
        var cost = record.References.GetValueOrDefault("construction") ?? [];
        record.References["construction"] = [.. cost, new FcsReference(RawMeat, BloodBathMeat, 0, 0)];
    }
}
