using GutenStructure.Localisation;
using Meitou.Data.Fcs;

namespace Bathhouse.Records;

/// <summary>
/// The research tree (docs/bathhouse.md "Research"): Bathhouse Basics, then Hot Baths, Massage, Tea Service and the Oil Bath after it, and the
/// Blood Bath after Hot Baths.
/// </summary>
static class ResearchRecords
{
    /// <summary>
    /// One project: its id, name, research bench level, hours, the projects it needs, what it unlocks, the armour it unlocks, its text, and the
    /// crafts it enables (<c>enable item</c>): a bench lists and makes only the crafts a finished research has enabled, so without it the washing
    /// machine and the tea bench show no recipe.
    /// </summary>
    sealed record Spec(
        string Id, string Name, int Level, int Hours, string[] Needs, string[] Buildings, string[] Armour, string Text, string[]? Crafts = null);

    /// <summary>
    /// The research list the projects show in (the game's lists are Core, Crafting, Defence, Electrics, Farming, Industry, Smithing, Training).
    /// </summary>
    const string Category = "Crafting";

    /// <summary>
    /// The projects, in id order.
    /// </summary>
    static readonly Spec[] Specs =
    [
        new(Ids.BasicsResearch, ModText.Mark("Bathhouse Basics"), 1, 6, [],
            [
                Ids.TowelLoom, Ids.SoapPress, Ids.WashingMachine, Ids.Boiler, Ids.WaterTank, Ids.SmallTub, Ids.Counter, Ids.Lockers, Ids.Hamper,
                Ids.TowelRack, Ids.RobeHamper, Ids.SoapShelf, Ids.Cistern, Ids.RobeRack
            ],
            [Ids.Robe], ModText.Mark("Hot water, clean towels and a place to soak. Unlocks the towel loom, soap press, washing machine, steam boiler, water tank,"
            + " water cistern, small tub,"
            + " check-in counter, lockers, towel hamper, towel rack, robe rack, robe hamper, soap shelf and the bathhouse robe."),
            [Ids.Towel, Ids.Robe]),
        new(Ids.HotBathsResearch, ModText.Mark("Hot Baths"), 2, 8, [Ids.BasicsResearch],
            [Ids.MediumTub, Ids.LargeTub, Ids.ReviewBoard, Ids.ZenGarden, Ids.WallArt, Ids.Tapestry, Ids.Statue, Ids.TowelHanger,
                Ids.MonkeyWallArt, Ids.OkranDiorama, Ids.BonedogStatue,
                Ids.GorilloStatue], [],
            ModText.Mark("Bigger baths and a place worth relaxing in. Unlocks the medium tub, large bath, review board and decorations.")),
        new(Ids.MassageResearch, ModText.Mark("Massage"), 2, 8, [Ids.BasicsResearch], [Ids.MassageBed, Ids.MassageStation], [],
            ModText.Mark("Skilled hands for tired bodies. Unlocks the massage bed and massage station.")),
        new(Ids.TeaResearch, ModText.Mark("Tea Service"), 2, 8, [Ids.BasicsResearch],
            [Ids.TeaDryer, Ids.Kiln, Ids.TeaBench, Ids.TeaTable, Ids.TeaShelf, Ids.TeawareShelf, Ids.TeaSetCabinet, Ids.UsedTeaRack, Ids.TeaDisplay], [],
            ModText.Mark("Greenfruit tea for bathers. Unlocks the tea dryer, pottery kiln, tea bench, tea table, tea shelf, teaware shelf, tea set cabinet,"
            + " used tea rack and tea set display."),
            [Ids.TeaSet]),
        new(Ids.OilBathResearch, ModText.Mark("Oil Baths"), 2, 8, [Ids.BasicsResearch], [Ids.OilBath], [],
            ModText.Mark("A warm soak in machine oil, for skeleton guests. Unlocks the oil bath.")),
        new(Ids.BloodBathResearch, ModText.Mark("Blood Baths"), 3, 12, [Ids.HotBathsResearch], [Ids.BloodBath], [],
            ModText.Mark("For guests with darker tastes. Unlocks the blood bath, built with raw meat. Other bathers shun a building that has one.")),
    ];

    /// <summary>
    /// Every project.
    /// </summary>
    public static IEnumerable<FcsRecord> Build() => Specs.Select(Project);

    /// <summary>
    /// One project: no blueprint, no cost, never repeated.
    /// </summary>
    static FcsRecord Project(Spec spec)
    {
        var record = RecordKit.New(spec.Id, FcsRecordType.Research, spec.Name);
        record.Ints["level"] = spec.Level;
        record.Ints["time"] = spec.Hours;
        record.Ints["money"] = 0;
        record.Ints["repeats"] = 0;
        record.Ints["power capacity increase"] = 0;
        record.Ints["power increase"] = 0;
        record.Floats["production mult"] = 1;
        record.Floats["repeat mult"] = 1;
        record.Bools["blueprint only"] = false;
        record.Bools["is level upgrade"] = false;
        record.Strings["category"] = Category;
        record.Strings["description"] = ModText.Get(spec.Text);

        RecordKit.Links(record, "requirements", [.. spec.Needs.Select(n => (n, 0, 100))]);
        RecordKit.Links(record, "enable buildings", [.. spec.Buildings.Select(b => (b, 0, 0))]);
        if (spec.Armour.Length > 0) RecordKit.Links(record, "enable armour", [.. spec.Armour.Select(a => (a, 0, 0))]);
        if (spec.Crafts is { Length: > 0 } crafts) RecordKit.Links(record, "enable item", [.. crafts.Select(c => (c, 0, 0))]);
        return record;
    }
}
