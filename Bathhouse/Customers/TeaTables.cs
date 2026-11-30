using System.Numerics;
using Bathhouse.Records;
using Meitou.Simulation.Construction;

namespace Bathhouse.Customers;

/// <summary>
/// A tea table's seats and sets (docs/bathhouse.md "Customers", Tea): a seat on each edge, and up to <see cref="Sets"/> tea sets on it, fresh or used.
/// </summary>
public static class TeaTables
{
    /// <summary>
    /// The seats at a table, one on each edge.
    /// </summary>
    public const int Seats = 4;

    /// <summary>
    /// The most tea sets a table holds, fresh and used together.
    /// </summary>
    public const int Sets = 4;

    /// <summary>
    /// A seat's place on the floor: the table's work spot (<see cref="WorkSpots"/>, its front edge) turned a quarter for each seat, so seat 0 is at
    /// the front and the others at the left, back and right edges. The model is square (1.2 m across both ways), so every edge's spot is as far out.
    /// </summary>
    public static Vector3 SeatAt(BuildSite table, int seat)
    {
        var edge = Quaternion.CreateFromAxisAngle(Vector3.UnitY, seat * MathF.PI / 2);
        var local = Vector3.Transform(WorkSpots.Local(table.Record), edge);
        return table.Position + Vector3.Transform(local, table.Rotation);
    }

    /// <summary>
    /// The first seat not in <paramref name="taken"/>; null when all are.
    /// </summary>
    public static int? FreeSeat(IEnumerable<int> taken)
    {
        var held = taken.ToHashSet();
        for (int seat = 0; seat < Seats; seat++)
        {
            if (!held.Contains(seat)) return seat;
        }

        return null;
    }

    /// <summary>
    /// Whether a table can take one more customer: a seat free and a fresh Tea Set for each customer it holds plus this one (each customer drinks
    /// from its own set).
    /// </summary>
    public static bool Takes(int holders, int teaSets) => holders < Seats && teaSets > holders;
}
