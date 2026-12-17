using GutenStructure.Localisation;

namespace Bathhouse.Customers;

/// <summary>
/// The bathhouse's rank on the review board (docs/bathhouse.md "Rank"): a visit whose score (its quality before the cap at 100%, bonuses included)
/// reaches 100% earns a point, a guest who complains of the service loses one, and <see cref="PointsPerRank"/> points raise the rank (points start
/// again from 0). Points never go below 0 and a rank is never lost. Saved (layout 12) and hashed, with the player's group limit.
/// </summary>
public sealed class Standing
{
    /// <summary>
    /// The first rank.
    /// </summary>
    public const int FirstRank = 1;

    /// <summary>
    /// The highest rank: the first and four more.
    /// </summary>
    public const int TopRank = 5;

    /// <summary>
    /// The points a rank takes.
    /// </summary>
    public const int PointsPerRank = 10;

    /// <summary>
    /// The score at or above which a visit earns a point.
    /// </summary>
    public const float Success = 1;

    /// <summary>
    /// The rank, <see cref="FirstRank"/> to <see cref="TopRank"/>.
    /// </summary>
    public int Rank { get; private set; } = FirstRank;

    /// <summary>
    /// The points toward the next rank, 0 to <see cref="PointsPerRank"/> - 1; 0 at the top rank.
    /// </summary>
    public int Points { get; private set; }

    /// <summary>
    /// The most bathers a group may bring that the player chose on the review board; 0 for all the rank unlocked
    /// (<see cref="GroupSize.Cap"/>).
    /// </summary>
    public int GroupLimit { get; set; }

    /// <summary>
    /// Whether the rank is the highest.
    /// </summary>
    public bool AtTop => Rank >= TopRank;

    /// <summary>
    /// Counts a finished soak that scored <paramref name="score"/> and whether its guest complained of it; true when it raised the rank.
    /// </summary>
    public bool Judge(float score, bool complained)
    {
        if (complained)
        {
            Points = Math.Max(0, Points - 1);
            return false;
        }

        if (score < Success || AtTop) return false;

        Points++;
        if (Points < PointsPerRank) return false;

        Rank++;
        Points = 0;
        return true;
    }

    /// <summary>
    /// Back to the first rank with no points (a new game, or a save from before ranks).
    /// </summary>
    public void Clear()
    {
        Set(FirstRank, 0);
        GroupLimit = 0;
    }

    /// <summary>
    /// Puts back a rank and points read from a save, each kept in its range.
    /// </summary>
    public void Set(int rank, int points)
    {
        Rank = Math.Clamp(rank, FirstRank, TopRank);
        Points = AtTop ? 0 : Math.Clamp(points, 0, PointsPerRank - 1);
    }

    /// <summary>
    /// The rank as the review board shows it.
    /// </summary>
    public string Describe() => AtTop
        ? ModText.Format("Rank {1} of {2}, the highest.", Rank, TopRank)
        : ModText.Format("Rank {1} of {2}: {3} of {4} points to rank {5}.", Rank, TopRank, Points, PointsPerRank, Rank + 1);
}
