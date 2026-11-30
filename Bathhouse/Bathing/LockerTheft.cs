using System.Numerics;
using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Items;

namespace Bathhouse.Bathing;

/// <summary>
/// Theft from the lockers (docs/bathhouse.md "Missing clothes"): one of the player's people taking out a piece a bather took off (its mark,
/// <see cref="Robes.OwnerOf"/>) is a theft from that bather. At the next check each onlooker near the locker, nearest first, rolls the game's
/// container steal roll (<see cref="CrimeSystem.StealChance"/>) through <see cref="CrimeSystem.StealRoll"/> until one catches the thief, who
/// then has a Theft against the bather's faction. The takes waiting for their roll are hashed, not saved.
/// </summary>
public sealed class LockerTheft
{
    /// <summary>
    /// How many onlookers roll for one take, nearest first.
    /// </summary>
    public const int MostWatchers = 3;

    /// <summary>
    /// The takes heard since the last check: the thief, the bather robbed and the locker's site.
    /// </summary>
    readonly List<(CharacterId Thief, LastingId Bather, string Locker)> _takes = [];

    /// <summary>
    /// The takes waiting for their roll (for the hash).
    /// </summary>
    public int Waiting => _takes.Count;

    /// <summary>
    /// Notes a take out of a locker when the taker now holds a piece a bather took off of the taken record (the observer call: no world change).
    /// </summary>
    public void Heard(World world, in GoodsTaken take)
    {
        if (take.Caught || world.Buildings.Find(take.Site) is not { Record: Ids.Lockers }) return;
        if (!world.Characters.TryResolveNext(take.Taker, out int slot) || world.Characters.Cold(slot)?.Inventory is not { } inv) return;

        string record = take.Record;
        foreach (var item in inv.All().Where(i => i.Record == record))
        {
            if (Robes.OwnerOf(item) is not { } bather) continue;

            _takes.Add((take.Taker, bather, take.Site));
            return;
        }
    }

    /// <summary>
    /// Rolls each take heard since the last check against its onlookers (serial step).
    /// </summary>
    public void Step(World world)
    {
        if (_takes.Count == 0) return;

        var crimes = world.Systems.OfType<CrimeSystem>().FirstOrDefault();
        foreach (var (thief, bather, locker) in _takes)
        {
            if (crimes is not null) Roll(world, crimes, thief, bather, locker);
        }

        _takes.Clear();
    }

    /// <summary>
    /// The onlookers of one take roll until one catches the thief; the victim is the bather when it is still in the world.
    /// </summary>
    static void Roll(World world, CrimeSystem crimes, CharacterId thief, LastingId bather, string locker)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(thief, out int t) || table.Cold(t) is not { } taker) return;
        if (world.Buildings.Find(locker) is not { } site) return;

        var victim = world.LastingIds.Find(bather);
        if (!table.TryResolveNext(victim, out int v) || table.Cold(v) is not { } robbed || robbed.Faction == taker.Faction) return;

        float thievery = CrimeSystem.Thievery(taker);
        foreach (int w in Watchers(world, site.Position, taker.Faction))
        {
            float distance = Vector3.Distance(table.Next[w].Position, site.Position);
            bool otherBuilding = world.Sight.BuildingOf(w) != site.Parent;
            float chance = CrimeSystem.StealChance(thievery, distance, otherBuilding, otherFloor: false);
            if (crimes.StealRoll(world, thief, table.IdOf(w), chance, robbed.Faction, victim)) return;
        }
    }

    /// <summary>
    /// The characters within <see cref="CrimeSystem.WatchDistance"/> of the locker who can see a theft (alive, awake, not of the thief's
    /// faction), nearest first, at most <see cref="MostWatchers"/>.
    /// </summary>
    static IEnumerable<int> Watchers(World world, Vector3 at, int faction)
    {
        var table = world.Characters;
        var near = new List<(float Distance, int Slot)>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { } cold || cold.Faction == faction) continue;
            if (cold.Medical is not { Incapacitated: false }) continue;

            float distance = Vector3.Distance(table.Next[slot].Position, at);
            if (distance <= CrimeSystem.WatchDistance) near.Add((distance, slot));
        }

        return near.OrderBy(n => n.Distance).ThenBy(n => n.Slot).Take(MostWatchers).Select(n => n.Slot);
    }
}
