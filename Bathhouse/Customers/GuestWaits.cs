using GutenStructure.Localisation;
using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// What a waiting guest waits on and the game hours it keeps waiting before it gives up.
/// </summary>
public readonly record struct GuestWait(string What, double HoursLeft)
{
    /// <summary>
    /// The status box's label.
    /// </summary>
    public string Label => ModText.Format("Waiting: {1}", ModText.Get(What));

    /// <summary>
    /// The status box's value.
    /// </summary>
    public string Value => ModText.Format("{1} h left", Math.Max(0, HoursLeft).ToString("0.0"));

    /// <summary>
    /// The status box's tooltip.
    /// </summary>
    public string Tooltip =>
        ModText.Format("This guest is waiting for {1} and gives up after {2} more hours.", ModText.Get(What), Math.Max(0, HoursLeft).ToString("0.0"));
}

/// <summary>
/// The guests waiting at the bathhouse (docs/bathhouse.md "Waiting status"), by character, for the character panel's status box: at the counter for
/// check-in, at the tea house door for a seat, at a massage bed for it to come free, or lying on one for the attendant. Built in the system's serial
/// step for the host thread to read.
/// </summary>
public static class GuestWaits
{
    /// <summary>
    /// Each waiting guest's wait, by character.
    /// </summary>
    public static Dictionary<CharacterId, GuestWait> Of(World world, Clientele clientele)
    {
        var waits = new Dictionary<CharacterId, GuestWait>();
        foreach (var visit in clientele.Visits)
        {
            if (Wait(visit) is not { } wait) continue;

            var who = world.LastingIds.Find(visit.Customer);
            if (!who.IsNone) waits[who] = wait;
        }

        return waits;
    }

    /// <summary>
    /// What <paramref name="visit"/> is waiting on now, or null when it is not waiting.
    /// </summary>
    public static GuestWait? Wait(Visit visit) => visit.Phase switch
    {
        VisitPhase.Arriving when !double.IsNaN(visit.ArrivedAt) => new GuestWait(ModText.Mark("check-in"), Clientele.MostWait - visit.Waited),
        VisitPhase.TeaWaiting when visit.TeaWait > 0 => new GuestWait(ModText.Mark("a seat at the tea table"), Clientele.MostWait - visit.TeaWait),
        VisitPhase.Massage => MassageWait(visit),
        _ => null,
    };

    /// <summary>
    /// A massage guest's wait: for its bed to come free, or lying on it for the attendant to start.
    /// </summary>
    static GuestWait? MassageWait(Visit visit)
    {
        if (visit.BedWait <= 0) return null;

        double left = Massage.MostWait - visit.BedWait;
        if (!visit.Lying) return new GuestWait(ModText.Mark("a massage bed"), left);

        return visit.Massaged == 0 ? new GuestWait(ModText.Mark("the attendant"), left) : null;
    }
}
