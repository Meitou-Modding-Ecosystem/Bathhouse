namespace Bathhouse.Customers;

/// <summary>
/// One faction's bathhouse business (docs/bathhouse.md "Multiplayer"): whether it takes customers, its prices, when its next group may set out,
/// its latest payments and complaints, its review board's book and its rank. Each faction a human plays runs its own; saved and hashed with the
/// customers.
/// </summary>
public sealed class Business
{
    /// <summary>
    /// The key a save older than layout 13 reads its one business into, until the first step hands it to the host's faction.
    /// </summary>
    public const int Unclaimed = -1;

    /// <summary>
    /// The most entries <see cref="Recent"/> keeps.
    /// </summary>
    public const int RecentKept = 6;

    /// <summary>
    /// The latest payments and complaints, newest first, for the counter's ledger (not saved).
    /// </summary>
    readonly List<string> _recent = [];

    /// <summary>
    /// Whether the faction's counters take customers (the ledger's switch). Saved and hashed.
    /// </summary>
    public bool Open { get; set; } = true;

    /// <summary>
    /// The price list. Saved and hashed.
    /// </summary>
    public Pricing Prices { get; } = new();

    /// <summary>
    /// The game hour the faction's next group may set out. Saved and hashed.
    /// </summary>
    public double NextGroupAt { get; set; }

    /// <summary>
    /// The latest payment or complaint, for the counter's tooltip (not saved).
    /// </summary>
    public string Latest { get; private set; } = "No customers yet.";

    /// <summary>
    /// The latest payments and complaints, newest first (at most <see cref="RecentKept"/>).
    /// </summary>
    public IReadOnlyList<string> Recent => _recent;

    /// <summary>
    /// The review board's record of finished visits. Saved, not hashed.
    /// </summary>
    public GuestBook Book { get; } = new();

    /// <summary>
    /// The faction's rank, points and group limit (<see cref="Customers.Standing"/>). Saved and hashed.
    /// </summary>
    public Standing Standing { get; } = new();

    /// <summary>
    /// A payment or complaint: the latest one, at the top of the recent ones.
    /// </summary>
    public void Note(string text)
    {
        Latest = text;
        _recent.Insert(0, text);
        if (_recent.Count > RecentKept) _recent.RemoveAt(RecentKept);
    }
}
