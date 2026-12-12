using Bathhouse.Records;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// The decoration bonus (docs/bathhouse.md "Quality and payment"): each finished decoration in a soak's building adds 1% to the soak's quality, up
/// to 10%. The bathhouse's own pieces count, and so does every building another mod's decorating research unlocks (<see cref="ResearchName"/>,
/// Universal Wasteland Expansion's), read from the loaded data.
/// </summary>
public static class Decorations
{
    /// <summary>
    /// What each decoration adds.
    /// </summary>
    public const float PerPiece = 0.01f;

    /// <summary>
    /// The most decorations that count.
    /// </summary>
    public const int MostCounted = 10;

    /// <summary>
    /// The decorations: every piece whose build-menu text starts "Decoration:".
    /// </summary>
    public static readonly IReadOnlySet<string> Pieces = new HashSet<string>
    {
        Ids.ReviewBoard, Ids.ZenGarden, Ids.WallArt, Ids.Tapestry, Ids.Statue, Ids.TowelHanger, Ids.TeaDisplay, Ids.MonkeyWallArt,
        Ids.OkranDiorama, Ids.BonedogStatue, Ids.GorilloStatue,
    };

    /// <summary>
    /// The research whose unlocked buildings count as decorations (Universal Wasteland Expansion's houseplants and furnishings), matched by name,
    /// trimmed and ignoring case, so no mod's ids are written here.
    /// </summary>
    public const string ResearchName = "Interior Decorating Items and Houseplants";

    /// <summary>
    /// The buildings the loaded data's decorating research unlocks (<see cref="Unlocks"/>); empty without that research.
    /// </summary>
    public static IReadOnlySet<string> Unlocked { get; private set; } = new HashSet<string>();

    /// <summary>
    /// Reads the decorating research's buildings from <paramref name="data"/> into <see cref="Unlocked"/>.
    /// </summary>
    public static void Load(GameDatabase data) => Unlocked = Unlocks(data);

    /// <summary>
    /// Every building any research named <see cref="ResearchName"/> in <paramref name="data"/> lists under <c>enable buildings</c>.
    /// </summary>
    public static HashSet<string> Unlocks(GameDatabase data)
    {
        var unlocked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var research in data.OfType(FcsRecordType.Research).Where(IsDecorating))
        {
            foreach (var building in research.GetReferences("enable buildings"))
                if (data.Find(building.TargetStringId) is { Type: FcsRecordType.Building }) unlocked.Add(building.TargetStringId);
        }

        return unlocked;
    }

    /// <summary>
    /// Whether <paramref name="record"/> is a piece that counts as a decoration.
    /// </summary>
    public static bool Counts(string record) => Pieces.Contains(record) || Unlocked.Contains(record);

    /// <summary>
    /// Whether <paramref name="research"/> is the decorating research.
    /// </summary>
    static bool IsDecorating(GameRecord research) => string.Equals(research.Name.Trim(), ResearchName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The bonus <paramref name="count"/> decorations give.
    /// </summary>
    public static float Bonus(int count) => Math.Min(Math.Max(0, count), MostCounted) * PerPiece;

    /// <summary>
    /// The bonus the finished decorations standing in <paramref name="building"/> give; 0 outside a building.
    /// </summary>
    public static float BonusIn(World world, string? building) => Bonus(CountIn(world, building));

    /// <summary>
    /// The finished decorations standing in <paramref name="building"/>.
    /// </summary>
    public static int CountIn(World world, string? building) =>
        building is null ? 0 : world.Buildings.All.Count(s => s.Parent == building && Counts(s.Record) && s.Complete && !s.Destroyed);
}
