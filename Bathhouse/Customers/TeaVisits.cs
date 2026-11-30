using System.Numerics;
using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace Bathhouse.Customers;

/// <summary>
/// Where guests come for tea (docs/bathhouse.md "Tea visits"): the tea tables, and the spot outside a tea table's building door where they wait
/// while no seat has a Tea Set.
/// </summary>
public static class TeaVisits
{
    /// <summary>
    /// How far outside the door (world units, along its way through) guests wait.
    /// </summary>
    public const float DoorStep = 60;

    /// <summary>
    /// Whether a site is a finished tea table.
    /// </summary>
    public static bool IsTable(BuildSite site) => site.Record == Ids.TeaTable && site.Complete && !site.Destroyed && !site.Dismantling;

    /// <summary>
    /// The finished tea tables, in site order.
    /// </summary>
    public static IEnumerable<BuildSite> Tables(World world) => world.Buildings.All.Where(IsTable);

    /// <summary>
    /// Where guests wait for a seat at a tea table: <see cref="DoorStep"/> outside the first door of its building, on the side away from the
    /// building's middle; in front of the table when it stands outside or the door's place is not known.
    /// </summary>
    public static Vector3 WaitSpot(World world, BuildSite table)
    {
        if (table.Parent is not { } building || world.Buildings.Find(building) is not { } house) return Spawner.FrontOf(table);

        foreach (var door in world.Fixtures.DoorsByBuilding[building])
        {
            if (world.Fixtures.DoorSpotOf(door) is { } spot) return Outside(spot.Centre with { Y = spot.Foot }, spot.Normal, house.Position);
        }

        return Spawner.FrontOf(table);
    }

    /// <summary>
    /// The point <see cref="DoorStep"/> from a door's centre along its way through, on the side farther from the building's middle.
    /// </summary>
    public static Vector3 Outside(Vector3 centre, Vector3 normal, Vector3 middle)
    {
        var one = centre + normal * DoorStep;
        var other = centre - normal * DoorStep;
        return Spawner.Flat(one - middle).LengthSquared() >= Spawner.Flat(other - middle).LengthSquared() ? one : other;
    }
}
