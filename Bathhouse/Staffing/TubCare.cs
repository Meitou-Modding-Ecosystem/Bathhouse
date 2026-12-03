using Bathhouse.Bathing;

namespace Bathhouse.Staffing;

/// <summary>
/// Tub cleanliness (docs/bathhouse.md "Staff"): a tub has one clean use per seat; each soak in it that ends uses one, and it is dirty once none is
/// left. A scrubber scrubs a used tub once nobody soaks in it, which gives back every use, so a scrub takes as long whatever the seats and a
/// four-seat tub is four times as quick to keep clean per bather as a one-seat tub; the blood bath takes longer to mop. A customer put in a
/// tub with no clean use left for it has a worse visit. Saved and hashed.
/// </summary>
public sealed class TubCare
{
    /// <summary>
    /// Game hours a scrub takes, for the whole tub.
    /// </summary>
    public const double ScrubHours = 0.75;

    /// <summary>
    /// Game hours mopping the blood bath takes.
    /// </summary>
    public const double MopHours = 2;

    /// <summary>
    /// The uses a tub read as dirty from a save before uses were counted (layout 8 and older) is given: more than any tub has seats.
    /// </summary>
    public const int FullyUsed = 100;

    /// <summary>
    /// The used tubs' site ids, each with the soaks in it that ended since it was last scrubbed.
    /// </summary>
    readonly SortedDictionary<string, int> _uses = new(StringComparer.Ordinal);

    /// <summary>
    /// The used tubs and their uses, for saving, hashing and the views.
    /// </summary>
    public IReadOnlyDictionary<string, int> Uses => _uses;

    /// <summary>
    /// The soaks in the tub that ended since it was last scrubbed.
    /// </summary>
    public int UsesOf(string tub) => _uses.GetValueOrDefault(tub);

    /// <summary>
    /// The clean uses the tub has left: one per seat, less its uses.
    /// </summary>
    public int Left(Tub tub) => Math.Max(0, tub.Seats - UsesOf(tub.Site.Id));

    /// <summary>
    /// Whether the tub has no clean use left.
    /// </summary>
    public bool IsDirty(Tub tub) => Left(tub) == 0;

    /// <summary>
    /// Whether a bather getting into the tub beside the <paramref name="soaking"/> already in it finds it dirty: each of those will use one of
    /// its clean uses, so the newcomer has one only when more are left than they.
    /// </summary>
    public bool DirtyFor(Tub tub, int soaking) => Left(tub) <= soaking;

    /// <summary>
    /// Whether the tub was used since it was last scrubbed, so a scrubber has work at it.
    /// </summary>
    public bool NeedsScrub(string tub) => UsesOf(tub) > 0;

    /// <summary>
    /// A soak in the tub ended.
    /// </summary>
    public void Used(string tub) => _uses[tub] = Math.Min(FullyUsed, UsesOf(tub) + 1);

    /// <summary>
    /// A scrubber finished the tub.
    /// </summary>
    public void Scrubbed(string tub) => _uses.Remove(tub);

    /// <summary>
    /// Puts back the used tubs read from a save.
    /// </summary>
    public void Restore(IEnumerable<KeyValuePair<string, int>> tubs)
    {
        _uses.Clear();
        foreach (var (tub, uses) in tubs)
        {
            if (uses > 0) _uses[tub] = Math.Min(FullyUsed, uses);
        }
    }

    /// <summary>
    /// How long scrubbing a kind of tub takes.
    /// </summary>
    public static double HoursFor(TubKind kind) => kind == TubKind.Blood ? MopHours : ScrubHours;
}
