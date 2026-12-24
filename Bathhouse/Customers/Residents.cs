using System.Numerics;
using Bathhouse.Bathing;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;

namespace Bathhouse.Customers;

/// <summary>
/// The Fiefdom mod's townspeople as bathhouse patrons (docs/bathhouse.md "Fiefdom"): a resident is a player-faction character whose squad Fiefdom
/// tags <c>home:</c> and gives its own purse. Off duty in the evening, with the price in the purse, one comes to an open, staffed counter with a
/// warm free tub, pays from the purse and never complains to its own faction. Not saved: after a load a resident may come again the same day.
/// </summary>
public sealed class Residents
{
    /// <summary>
    /// Fiefdom's manifest id, its key in a squad's mod tags.
    /// </summary>
    public const string ModId = "fiefdom";

    /// <summary>
    /// The start of Fiefdom's tag on a household squad.
    /// </summary>
    public const string HomeTag = "home:";

    /// <summary>
    /// The residents' customer kind (<see cref="CustomerTypes"/>).
    /// </summary>
    public const string Kind = "residents";

    /// <summary>
    /// The evening hours a resident comes in: from Fiefdom's night shift start (19:00, when the day shift ends) to 23:00.
    /// </summary>
    public const int From = 19, Until = 23;

    /// <summary>
    /// How near (ground plane) to the counter a resident must be to come: the town around the bathhouse.
    /// </summary>
    public const float InviteReach = 3000;

    /// <summary>
    /// Game hours before a resident comes again.
    /// </summary>
    public const double RestHours = 24;

    /// <summary>
    /// When each resident last came in.
    /// </summary>
    readonly Dictionary<CharacterId, double> _cameAt = [];

    /// <summary>
    /// Whether the hour is a resident's evening off.
    /// </summary>
    public static bool Evening(double gameHours) => gameHours % 24 is >= From and < Until;

    /// <summary>
    /// Whether a squad is a Fiefdom household with its own purse.
    /// </summary>
    public static bool IsHousehold(Squad? squad) =>
        squad is { OwnPurse: true } && squad.ModTags.TryGetValue(ModId, out var tag) && tag.StartsWith(HomeTag, StringComparison.Ordinal);

    /// <summary>
    /// Whether Fiefdom runs a squad (a household, guards or a shop).
    /// </summary>
    public static bool IsFiefdoms(Squad? squad) => squad is not null && squad.ModTags.ContainsKey(ModId);

    /// <summary>
    /// The character's squad; null for none.
    /// </summary>
    public static Squad? SquadOf(World world, int slot) => world.Characters.Cold(slot) is { } cold ? world.Squads.Find(cold.SquadId) : null;

    /// <summary>
    /// The first resident (by slot) of <paramref name="faction"/>, the counter owner's, free to come to the counter for <paramref name="price"/>:
    /// alive and up, holding no job (off shift), near, with the price in its purse, not <paramref name="busy"/> and not in since
    /// <see cref="RestHours"/>. Null for none.
    /// </summary>
    public int? Pick(World world, Vector3 counter, long price, int faction, Func<CharacterId, bool> busy)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true, Animal: null, Medical.Incapacitated: false } cold) continue;
            if (cold.Faction != faction) continue;
            if (cold.Jobs.Count > 0 || SquadOf(world, slot) is not { } squad || !IsHousehold(squad) || squad.Money < price) continue;
            if (Soaks.Flat(table.Next[slot].Position, counter) > InviteReach) continue;

            var id = table.IdOf(slot);
            if (busy(id) || Rested(world, id)) continue;

            return slot;
        }

        return null;
    }

    /// <summary>
    /// Notes that a resident came in now.
    /// </summary>
    public void Came(World world, CharacterId id) => _cameAt[id] = world.GameHours;

    /// <summary>
    /// Takes what a resident owes from its household's purse, as much as is in it; what was paid.
    /// </summary>
    public static long Take(World world, int slot, long owed)
    {
        if (SquadOf(world, slot) is not { } squad) return 0;

        long paid = Math.Clamp(owed, 0, Math.Max(0, squad.Money));
        squad.Money -= paid;
        return paid;
    }

    /// <summary>
    /// Whether a visitor of <paramref name="kind"/> can take on a bill of <paramref name="owed"/>: anyone but a resident, and a resident whose
    /// household purse holds it, so a resident takes tea, a bath or a massage only when it can pay for all of it.
    /// </summary>
    public static bool Covers(World world, int slot, string kind, long owed) =>
        kind != Kind || SquadOf(world, slot) is { } squad && squad.Money >= owed;

    /// <summary>
    /// A resident sent to soak by order pays the tub's visit price from its household's purse (as much as is in it) into the tub owner's money; what
    /// was paid, 0 for anyone else or a piece that is no tub.
    /// </summary>
    public static long ChargeSoak(World world, int slot, BuildSite tub, Pricing prices)
    {
        if (!IsHousehold(SquadOf(world, slot)) || Tubs.KindOf(tub.Record) is not { } kind) return 0;

        long paid = Take(world, slot, prices.Visit(kind).Price);
        Played.Pay(world, tub.Owner, paid);
        return paid;
    }

    /// <summary>
    /// Forgets every resident's last visit (before a save is read).
    /// </summary>
    public void Clear() => _cameAt.Clear();

    /// <summary>
    /// Whether a resident came in less than <see cref="RestHours"/> ago.
    /// </summary>
    bool Rested(World world, CharacterId id) => _cameAt.TryGetValue(id, out double at) && world.GameHours - at < RestHours;
}
