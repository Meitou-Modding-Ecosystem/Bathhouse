using System.Numerics;
using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;

namespace Bathhouse.Customers;

/// <summary>
/// Spawning customer groups (docs/bathhouse.md "Customers"): which counter is open, which kinds may come, and the held platoon sent toward the
/// counter.
/// </summary>
public static class Spawner
{
    /// <summary>
    /// How far in front of a counter (its local +Z) customers stand to check in.
    /// </summary>
    public const float Front = 20;

    /// <summary>
    /// The ring around the counter a group spawns in.
    /// </summary>
    public const float MinRadius = 800, MaxRadius = 1500;

    /// <summary>
    /// The game hours customers set out in: from 6 in the morning to 10 at night.
    /// </summary>
    public const int OpenFrom = 6, OpenUntil = 22;

    /// <summary>
    /// The roll's counter salt.
    /// </summary>
    const ulong Salt = 0xC057_0E25;

    /// <summary>
    /// The pool roll's counter salt (<see cref="PoolOf"/>).
    /// </summary>
    const ulong PoolSalt = 0x9001_7A4C;

    /// <summary>
    /// Where customers stand to check in at a counter.
    /// </summary>
    public static Vector3 FrontOf(BuildSite counter) => counter.Position + Vector3.Transform(new Vector3(0, 0, Front), counter.Rotation);

    /// <summary>
    /// The first finished counter of <paramref name="faction"/>'s switched open in a building with a warm tub; null for none.
    /// </summary>
    public static BuildSite? OpenCounter(World world, int faction, Func<string?, bool> warm, Func<string, bool> open) =>
        world.Buildings.All.FirstOrDefault(s => IsCounter(s) && s.Owner == faction && open(s.Id) && s.Parent is not null && warm(s.Parent));

    /// <summary>
    /// Whether a site is a finished check-in counter.
    /// </summary>
    public static bool IsCounter(BuildSite site) => site.Record == Ids.Counter && site.Complete && !site.Destroyed && !site.Dismantling;

    /// <summary>
    /// Whether customers set out at this game hour.
    /// </summary>
    public static bool Daytime(double gameHours) => gameHours % 24 is >= OpenFrom and < OpenUntil;

    /// <summary>
    /// The chance a group comes from the higher kinds the rank has unlocked rather than the everyday ones (rank 1), when both can come.
    /// </summary>
    public const float HigherChance = 0.3f;

    /// <summary>
    /// A kind that may come to <paramref name="owner"/>'s bathhouse now, picked by the world's random numbers among the spawnable kinds whose
    /// faction is not hostile to the owner's either way: with <see cref="HigherChance"/> one of the kinds above rank 1 that <paramref name="rank"/> has unlocked, else an everyday one
    /// (rank 1); the other pool when one is empty; null for none.
    /// </summary>
    public static CustomerType? Pick(World world, PopulationData data, int serial, RngPurpose purpose, int rank, int owner)
    {
        var welcome = CustomerTypes.All.Where(k => k.Reputation <= rank && Welcome(data, k, owner)).ToList();
        var everyday = welcome.Where(k => k.Reputation <= Standing.FirstRank).ToList();
        var higher = welcome.Where(k => k.Reputation > Standing.FirstRank).ToList();
        if (welcome.Count == 0) return null;

        float pool = Rng.Float(Rng.Hash(world.Seed, (ulong)serial, purpose, PoolSalt ^ (ulong)world.Tick));
        var kinds = PoolOf(everyday, higher, pool);
        float roll = Rng.Float(Rng.Hash(world.Seed, (ulong)serial, purpose, Salt ^ (ulong)world.Tick));
        return kinds[(int)(roll * kinds.Count) % kinds.Count];
    }

    /// <summary>
    /// The pool a group is picked from by its <paramref name="roll"/> (0 to 1): the higher kinds under <see cref="HigherChance"/>, else the
    /// everyday ones; the other pool when one is empty. At least one pool holds a kind.
    /// </summary>
    public static IReadOnlyList<CustomerType> PoolOf(IReadOnlyList<CustomerType> everyday, IReadOnlyList<CustomerType> higher, float roll)
    {
        if (higher.Count == 0) return everyday;
        if (everyday.Count == 0) return higher;

        return roll < HigherChance ? higher : everyday;
    }

    /// <summary>
    /// Whether a kind can be sent to <paramref name="player"/>'s bathhouse: it has a template, and its faction exists and is at peace with the
    /// player's faction.
    /// </summary>
    public static bool Welcome(PopulationData data, CustomerType kind, int player)
    {
        int faction = data.FactionIndex(kind.Faction);
        if (!kind.Spawnable || faction < 0 || player < 0) return false;

        return !data.Relations.IsHostile(faction, player) && !data.Relations.IsHostile(player, faction);
    }

    /// <summary>
    /// Spawns a held group of a kind and size (its bather template, <see cref="SquadRecords"/>) around the counter or tea table, homed at the
    /// nearest town, tagged and sent to <paramref name="goal"/>; false when the game refused.
    /// </summary>
    public static bool Spawn(World world, PopulationData data, CustomerType kind, int size, BuildSite counter, Vector3 goal, string tag)
    {
        var population = world.Systems.OfType<PopulationSystem>().FirstOrDefault();
        if (population is null || Home(data, counter.Position) is not { } home) return false;

        var around = Flat(counter.Position);
        string template = SquadRecords.Id(kind.Template, size) ?? kind.Template;
        int id = population.SpawnPlatoon(world, data.FactionIndex(kind.Faction), template, home, around, MinRadius, MaxRadius);
        if (id < 0 || world.Platoons.Find(id) is not { } platoon) return false;

        platoon.ModTag = tag;
        PopulationSystem.HoldPlatoon(world, id, true);
        PopulationSystem.SendPlatoon(world, id, Flat(goal));
        return true;
    }

    /// <summary>
    /// The town site nearest a point; null with no sites.
    /// </summary>
    static int? Home(PopulationData data, Vector3 at) =>
        data.Sites.Count == 0 ? null : data.Sites.MinBy(s => Vector3.DistanceSquared(s.Position, at))!.Index;

    /// <summary>
    /// A point on the ground plane.
    /// </summary>
    public static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
}
