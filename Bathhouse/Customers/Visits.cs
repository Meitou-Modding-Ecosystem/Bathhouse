using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// Where a customer's visit stands.
/// </summary>
public enum VisitPhase
{
    /// <summary>
    /// Walking to the check-in counter or waiting there.
    /// </summary>
    Arriving,

    /// <summary>
    /// Checked in and out to soak.
    /// </summary>
    Soaking,

    /// <summary>
    /// Paid, complained or turned away; leaves with its group.
    /// </summary>
    Done,

    /// <summary>
    /// Soaked and lying on a massage bed (after <see cref="Done"/> in number, as saves keep it).
    /// </summary>
    Massage,

    /// <summary>
    /// Going to a tea table, or sitting on the floor at it drinking (from layout 7).
    /// </summary>
    Tea,

    /// <summary>
    /// Come for tea: walking to the tea table's building door, or waiting there for a seat with a Tea Set (from layout 11).
    /// </summary>
    TeaWaiting,
}

/// <summary>
/// What a guest came for (docs/bathhouse.md "Tea visits"): tea and then a bath, a bath only, or tea only.
/// </summary>
public enum VisitPlan
{
    /// <summary>
    /// A bath only (first, so saves from before plans read as baths).
    /// </summary>
    Bath,

    /// <summary>
    /// Tea, then a bath.
    /// </summary>
    Both,

    /// <summary>
    /// Tea only.
    /// </summary>
    Tea,
}

/// <summary>
/// The roll of what a group comes for.
/// </summary>
public static class VisitPlans
{
    /// <summary>
    /// The chance a group comes for both tea and a bath when both are open; the rest split evenly between one or the other.
    /// </summary>
    public const float BothChance = 0.75f;

    /// <summary>
    /// What a group comes for, from a draw in [0, 1): with a bath and tea both open, <see cref="BothChance"/> both, else a bath or tea only, half
    /// each; with one open, that one.
    /// </summary>
    public static VisitPlan Roll(float draw, bool bath, bool tea)
    {
        if (!tea) return VisitPlan.Bath;
        if (!bath) return VisitPlan.Tea;
        if (draw < BothChance) return VisitPlan.Both;

        return draw < BothChance + (1 - BothChance) / 2 ? VisitPlan.Bath : VisitPlan.Tea;
    }

    /// <summary>
    /// Whether a plan takes tea.
    /// </summary>
    public static bool HasTea(this VisitPlan plan) => plan != VisitPlan.Bath;

    /// <summary>
    /// Whether a plan takes a bath.
    /// </summary>
    public static bool HasBath(this VisitPlan plan) => plan != VisitPlan.Tea;
}

/// <summary>
/// One customer's visit: who, its group and kind, where it stands, when it reached the counter, how long it waited and the price it agreed to.
/// </summary>
public sealed class Visit
{
    /// <summary>
    /// The customer's lasting id.
    /// </summary>
    public required LastingId Customer { get; init; }

    /// <summary>
    /// Its group's tag.
    /// </summary>
    public required string Group { get; init; }

    /// <summary>
    /// Its kind's key.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Where the visit stands.
    /// </summary>
    public VisitPhase Phase { get; set; }

    /// <summary>
    /// What it came for (its group's).
    /// </summary>
    public VisitPlan Plan { get; set; }

    /// <summary>
    /// The game hour it reached the counter; NaN before.
    /// </summary>
    public double ArrivedAt { get; set; } = double.NaN;

    /// <summary>
    /// Game hours it waited at the counter before checking in.
    /// </summary>
    public double Waited { get; set; }

    /// <summary>
    /// The price it agreed to at check-in, in cats.
    /// </summary>
    public long Price { get; set; }

    /// <summary>
    /// Whether it has said its line on getting into the tub (not saved).
    /// </summary>
    public bool InTub { get; set; }

    /// <summary>
    /// Whether its tub was dirty when it checked in.
    /// </summary>
    public bool DirtyTub { get; set; }

    /// <summary>
    /// Whether it got a towel at check-in.
    /// </summary>
    public bool Towel { get; set; } = true;

    /// <summary>
    /// Whether it got soap at check-in.
    /// </summary>
    public bool Soap { get; set; } = true;

    /// <summary>
    /// What it owes: for the tea, paid when it leaves the table; for the soak, paid when it leaves or its massage ends.
    /// </summary>
    public long Owed { get; set; }

    /// <summary>
    /// The massage bed's site id; null for none.
    /// </summary>
    public string? Bed { get; set; }

    /// <summary>
    /// Whether it lies on its massage bed (not saved: a loaded customer lies down again).
    /// </summary>
    public bool Lying { get; set; }

    /// <summary>
    /// Game hours massaged so far.
    /// </summary>
    public double Massaged { get; set; }

    /// <summary>
    /// The attendant who worked the massage at the last check; none while nobody did (not saved: set again by the next check).
    /// </summary>
    public CharacterId Attendant { get; set; } = CharacterId.None;

    /// <summary>
    /// Game hours lying on the bed with no attendant.
    /// </summary>
    public double BedWait { get; set; }

    /// <summary>
    /// What the massage has earned so far, in cats.
    /// </summary>
    public double MassagePay { get; set; }

    /// <summary>
    /// The soak's quality once it ended, for the review board; NaN before, and after a load (not saved).
    /// </summary>
    public float Quality { get; set; } = float.NaN;

    /// <summary>
    /// The tea table it drinks at while on <see cref="VisitPhase.Tea"/>.
    /// </summary>
    public string? Table { get; set; }

    /// <summary>
    /// Its seat at the tea table (<see cref="TeaTables.SeatAt"/>).
    /// </summary>
    public int Seat { get; set; }

    /// <summary>
    /// Whether it sits at its tea table.
    /// </summary>
    public bool Sitting { get; set; }

    /// <summary>
    /// Game hours it has sat drinking.
    /// </summary>
    public double Drunk { get; set; }

    /// <summary>
    /// Game hours it has spent getting to its tea table, or waiting at the door for a seat with a Tea Set.
    /// </summary>
    public double TeaWait { get; set; }

    /// <summary>
    /// Whether the visit has had its chance at tea before the bath (taken or not), so the counter checks it in next. Kept for saves; tea now comes
    /// from <see cref="Plan"/>.
    /// </summary>
    public bool TeaOffered { get; set; }

    /// <summary>
    /// Game hours the customer has sat at its tea table waiting for a Tea Set to be served.
    /// </summary>
    public double ServeWait { get; set; }

    /// <summary>
    /// Whether the customer waited longer than <see cref="Clientele.TeaServeWait"/> for its tea (posted once).
    /// </summary>
    public bool LateTea { get; set; }
}

/// <summary>
/// A group of customers the mod sent: its platoon's tag (<c>Platoon.ModTag</c>, saved by the game, how the group finds its platoon after a load),
/// its kind, what it came for, the counter or tea table it is sent to, when it was spawned and whether its members have been enlisted as visits.
/// </summary>
public sealed class CustomerGroup
{
    /// <summary>
    /// The platoon's tag.
    /// </summary>
    public required string Tag { get; init; }

    /// <summary>
    /// Its kind's key.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Where it goes: the counter's site id, or the tea table's for a group come for tea only.
    /// </summary>
    public required string Counter { get; init; }

    /// <summary>
    /// What it came for.
    /// </summary>
    public VisitPlan Plan { get; set; }

    /// <summary>
    /// The game hour it was spawned.
    /// </summary>
    public required double SpawnedAt { get; init; }

    /// <summary>
    /// Whether its members have visits.
    /// </summary>
    public bool Enlisted { get; set; }

    /// <summary>
    /// The faction whose bathhouse the group came to (<see cref="Business.Unclaimed"/> for one read from a save older than layout 13, until the
    /// first step gives it its counter's owner).
    /// </summary>
    public int Owner { get; set; } = Business.Unclaimed;
}

/// <summary>
/// How a guest's visit ended, as the review board lists it.
/// </summary>
public enum GuestOutcome
{
    /// <summary>
    /// Soaked and paid.
    /// </summary>
    Paid,

    /// <summary>
    /// Soaked and left without paying, complaining about the quality.
    /// </summary>
    Complained,

    /// <summary>
    /// Reached the counter and would not pay the price.
    /// </summary>
    TurnedAway,

    /// <summary>
    /// Set out for the bathhouse but never got a soak: gave up, was attacked on the way, found it closed or waited too long at the counter.
    /// </summary>
    Failed,
}

/// <summary>
/// One guest's finished visit on the review board: the game hour it ended, who (a group's kind for a group lost on the road) and of what kind, how
/// it ended, what it paid, its quality (NaN when it never soaked) and why.
/// </summary>
public sealed record GuestRecord(double Hour, string Name, string Kind, GuestOutcome Outcome, long Paid, float Quality, string Reason);
