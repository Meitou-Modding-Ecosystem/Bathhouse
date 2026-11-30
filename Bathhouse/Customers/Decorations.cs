using Bathhouse.Records;
using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// The decoration bonus (docs/bathhouse.md "Quality and payment"): each finished decoration in a soak's building adds 1% to the soak's quality, up
/// to 10%.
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
        building is null ? 0 : world.Buildings.All.Count(s => s.Parent == building && Pieces.Contains(s.Record) && s.Complete && !s.Destroyed);
}
