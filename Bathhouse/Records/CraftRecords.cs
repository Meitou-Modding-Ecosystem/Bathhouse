using Meitou.Data;
using Meitou.Data.Fcs;

namespace Bathhouse.Records;

/// <summary>
/// The Bathhouse Robe on the clothing bench (docs/bathhouse.md "Records"): a bench lists only the armour in its functionality's
/// <c>armour crafts</c> (MeitouClient <c>CraftBench.From</c>, the original's bench too), and Bathhouse Basics enables it (<c>enable armour</c>).
/// </summary>
static class CraftRecords
{
    /// <summary>
    /// The game's Clothing Bench building.
    /// </summary>
    const string ClothingBench = "2929-gamedata.base";

    /// <summary>
    /// The base game's clothing bench functionality (a mod such as Universal Wasteland Expansion gives the bench another and keeps this one on a
    /// copy of it).
    /// </summary>
    const string ClothingCrafting = "2931-gamedata.base";

    /// <summary>
    /// One change per clothing bench functionality the data has adding the robe to its <c>armour crafts</c>: the base game's and whatever the
    /// Clothing Bench uses in the merged data.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase game)
    {
        var bench = game.Find(ClothingBench)?.GetReferences("functionality").Select(f => f.TargetStringId) ?? [];
        var functions = bench.Append(ClothingCrafting)
            .Distinct(StringComparer.Ordinal)
            .Select(game.Find)
            .OfType<GameRecord>()
            .Where(f => f.Type == FcsRecordType.BuildingFunctionality)
            .OrderBy(f => f.StringId, StringComparer.Ordinal);
        foreach (var function in functions) yield return Listing(function);
    }

    /// <summary>
    /// A change of <paramref name="function"/> adding the robe to its <c>armour crafts</c> (a data file's change: the record's id with flag 1).
    /// </summary>
    static FcsRecord Listing(GameRecord function)
    {
        var change = new FcsRecord { StringId = function.StringId, RecordType = function.Type, Name = function.Name, Flags = 1 };
        RecordKit.Links(change, "armour crafts", (Ids.Robe, 0, 0));
        return change;
    }
}
