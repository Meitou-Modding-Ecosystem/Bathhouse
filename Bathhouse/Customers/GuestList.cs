using Bathhouse.Bathing;
using GutenStructure.Localisation;
using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// One guest on the ledger's guest list: name, kind, what it is doing, the time it has left there, its quality so far (NaN before it soaks or
/// waits) and what is costing it quality.
/// </summary>
public readonly record struct GuestView(string Name, string Kind, string Status, string Left, float Quality, string Issues);

/// <summary>
/// The ledger's guest list (docs/bathhouse.md "Guest book"): the groups still on their way, then every guest whose visit runs, with its quality so
/// far by the payment rule (<see cref="Quality.Of"/>). Built in the system's serial step for the host thread to read.
/// </summary>
public static class GuestList
{
    /// <summary>
    /// The groups on their way to <paramref name="owner"/>'s bathhouse, as lines.
    /// </summary>
    public static string[] OnTheWay(World world, Clientele clientele, int owner) =>
    [
        .. clientele.Groups.Where(g => !g.Enlisted && g.Owner == owner).Select(g =>
        {
            string kind = CustomerTypes.Find(g.Kind)?.Name ?? g.Kind;
            double gone = world.GameHours - g.SpawnedAt;
            return ModText.Format(
                "{1} on their way: set out {2} h ago, give up after {3} h more.",
                ModText.Get(kind),
                gone.ToString("0.0"),
                (Clientele.GroupHours - gone).ToString("0.0"));
        }),
    ];

    /// <summary>
    /// The guests whose visits run at <paramref name="owner"/>'s bathhouse, in lasting-id order.
    /// </summary>
    public static GuestView[] Of(World world, Clientele clientele, Soaks soaks, IReadOnlyList<Tub> tubs, Func<TubKind, double> length, int owner)
    {
        var views = new List<GuestView>();
        foreach (var visit in clientele.Visits.Where(v => v.Phase != VisitPhase.Done && clientele.OwnerOf(v) == owner))
        {
            var who = world.LastingIds.Find(visit.Customer);
            if (who.IsNone) continue;

            string name = world.Characters.NameOf(who);
            string kind = CustomerTypes.Find(visit.Kind)?.Name ?? visit.Kind;
            views.Add(visit.Phase switch
            {
                VisitPhase.Arriving => Arriving(name, kind, visit),
                VisitPhase.Soaking => Soaking(world, name, kind, visit, soaks.Of(who), tubs, length),
                VisitPhase.Tea => Drinking(name, kind, visit),
                VisitPhase.TeaWaiting => WaitingForTea(name, kind, visit),
                _ => Massaged(name, kind, visit),
            });
        }

        return [.. views];
    }

    /// <summary>
    /// A guest walking to the counter or waiting there.
    /// </summary>
    static GuestView Arriving(string name, string kind, Visit visit)
    {
        if (double.IsNaN(visit.ArrivedAt)) return new GuestView(name, kind, ModText.Get("walking to the counter"), "", float.NaN, "");

        var quality = Quality.Of(0, 0, visit.Waited, cold: false);
        string issues = quality.Wait > 0 ? ModText.Get("waiting") : "";
        return new GuestView(name, kind, ModText.Get("waiting at the counter"), Hours(Clientele.MostWait - visit.Waited), quality.Total, issues);
    }

    /// <summary>
    /// A guest checked in: walking to its tub or soaking.
    /// </summary>
    static GuestView Soaking(World world, string name, string kind, Visit visit, Soak? soak, IReadOnlyList<Tub> tubs,
        Func<TubKind, double> length)
    {
        if (soak is null) return new GuestView(name, kind, ModText.Get("going to the tub"), "", float.NaN, "");

        var tub = tubs.FirstOrDefault(t => t.Site.Id == soak.Tub);
        double hours = tub is null ? 0 : length(tub.Kind);
        float decor = Decorations.BonusIn(world, tub?.Site.Parent);
        var quality = Quality.Of(soak.Soaked, soak.Lukewarm, visit.Waited, false, visit.DirtyTub, visit.Towel, visit.Soap, soak.Robed != false,
            decor: decor, size: Quality.SizeBonus(tub?.Kind));
        string status = soak.Seated ? ModText.Format("soaking in the {1}", TubName(tub?.Kind)) : ModText.Get("going to the tub");
        return new GuestView(name, kind, status, Hours(hours - soak.Soaked), quality.Total, Issues(quality));
    }

    /// <summary>
    /// A guest going to a tea table or drinking at it.
    /// </summary>
    static GuestView Drinking(string name, string kind, Visit visit) =>
        new(name, kind, visit.Sitting ? ModText.Get("drinking tea") : ModText.Get("going to the tea table"), Hours(Clientele.TeaHours - visit.Drunk), visit.Quality, "");

    /// <summary>
    /// A guest come for tea, walking to the tea table's door or waiting there for a seat with a Tea Set.
    /// </summary>
    static GuestView WaitingForTea(string name, string kind, Visit visit) =>
        visit.TeaWait > 0
            ? new(name, kind, ModText.Get("waiting at the door for tea"), Hours(Clientele.MostWait - visit.TeaWait), float.NaN, "")
            : new(name, kind, ModText.Get("walking to the tea house"), "", float.NaN, "");

    /// <summary>
    /// A guest on a massage bed.
    /// </summary>
    static GuestView Massaged(string name, string kind, Visit visit)
    {
        string status = visit.Lying ? visit.BedWait > 0 && visit.Massaged == 0 ? ModText.Get("waiting for the attendant") : ModText.Get("having a massage") : ModText.Get("going to the bed");
        string issues = visit.BedWait > 0 ? ModText.Format("waited {1} h for the attendant", visit.BedWait.ToString("0.0")) : "";
        return new GuestView(name, kind, status, Hours(Massage.Hours - visit.Massaged), visit.Quality, issues);
    }

    /// <summary>
    /// What is costing a soak quality, in a few words each.
    /// </summary>
    static string Issues(Quality quality)
    {
        var issues = new List<string>();
        if (quality.Heat > 0) issues.Add(ModText.Get("lukewarm water"));
        if (quality.Wait > 0) issues.Add(ModText.Get("waited"));
        if (quality.Dirt > 0) issues.Add(ModText.Get("dirty tub"));
        if (quality.NoTowel > 0) issues.Add(ModText.Get("no towel"));
        if (quality.NoSoap > 0) issues.Add(ModText.Get("no soap"));
        if (quality.NoRobe > 0) issues.Add(ModText.Get("no robe"));
        return string.Join(", ", issues);
    }

    /// <summary>
    /// Game hours left, as the list shows them.
    /// </summary>
    static string TubName(TubKind? kind) => kind switch
    {
        null => ModText.Get("tub"),
        TubKind.Small => ModText.Get("small tub"),
        TubKind.Medium => ModText.Get("medium tub"),
        TubKind.Large => ModText.Get("large tub"),
        TubKind.Oil => ModText.Get("oil tub"),
        _ => ModText.Get("blood tub"),
    };

    static string Hours(double hours) => $"{Math.Max(0, hours):0.0} h";
}
