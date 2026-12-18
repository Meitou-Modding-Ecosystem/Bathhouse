using Bathhouse.Bathing;
using Bathhouse.Customers;
using Meitou.Simulation;
using Meitou.Simulation.Network;

namespace Bathhouse.Network;

/// <summary>
/// What one faction's business shows (docs/bathhouse.md "Multiplayer"): the ledger's counter page, its guest list and the review board.
/// </summary>
public sealed record BusinessView(CounterView Counter, GuestsNow Guests, ReviewsNow Reviews)
{
    /// <summary>
    /// What a faction with no business yet sees: open at the suggested prices, no guests, no reviews.
    /// </summary>
    public static BusinessView Empty { get; } = new(CounterView.Start, new GuestsNow([], []), new ReviewsNow(default, []));
}

/// <summary>
/// Everything the bathhouse's interface shows, published with each snapshot (docs/bathhouse.md "Multiplayer"): the same on the host and on a joined
/// player's game, where the mod's system does not run, so every panel line, bar, ledger page and status box reads it and never the system.
/// </summary>
public sealed record BathhouseView
{
    /// <summary>
    /// The view before a world runs.
    /// </summary>
    public static BathhouseView Empty { get; } = new();

    /// <summary>
    /// The host's faction: whose business a viewer without a faction of its own sees.
    /// </summary>
    public int Host { get; init; } = -1;

    /// <summary>
    /// Each tub's, boiler's and hot-water tea piece's view, by site id.
    /// </summary>
    public IReadOnlyDictionary<string, PieceView> Pieces { get; init; } = new Dictionary<string, PieceView>();

    /// <summary>
    /// The bars under each piece's Condition bar, by site id.
    /// </summary>
    public IReadOnlyDictionary<string, Bar[]> Bars { get; init; } = new Dictionary<string, Bar[]>();

    /// <summary>
    /// Each counter's check-in line, by site id.
    /// </summary>
    public IReadOnlyDictionary<string, CheckInView> CheckIns { get; init; } = new Dictionary<string, CheckInView>();

    /// <summary>
    /// The pieces switched closed, by site id.
    /// </summary>
    public IReadOnlySet<string> Closed { get; init; } = new HashSet<string>();

    /// <summary>
    /// The bad effects soaks leave alone.
    /// </summary>
    public IReadOnlySet<string> Kept { get; init; } = new HashSet<string>();

    /// <summary>
    /// The guests waiting at a bathhouse, by character.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, GuestWait> Waits { get; init; } = new Dictionary<CharacterId, GuestWait>();

    /// <summary>
    /// Each faction's business, by faction index.
    /// </summary>
    public IReadOnlyDictionary<int, BusinessView> Businesses { get; init; } = new Dictionary<int, BusinessView>();

    /// <summary>
    /// The view of a tub, boiler or tea piece; null for none.
    /// </summary>
    public PieceView? Piece(string? site) => site is not null && Pieces.TryGetValue(site, out var view) ? view : null;

    /// <summary>
    /// The bars under a piece's Condition bar; null for a site without any.
    /// </summary>
    public Bar[]? BarsOf(string site) => Bars.TryGetValue(site, out var bars) ? bars : null;

    /// <summary>
    /// A counter's check-in view; null for another site.
    /// </summary>
    public CheckInView? CheckIn(string? site) => site is not null && CheckIns.TryGetValue(site, out var view) ? view : null;

    /// <summary>
    /// The first counter of <paramref name="faction"/>'s, by site id; null for none.
    /// </summary>
    public string? FirstCounter(int faction) =>
        CheckIns.Where(c => c.Value.Owner == faction).Select(c => c.Key).Order(StringComparer.Ordinal).FirstOrDefault();

    /// <summary>
    /// Whether a counter, tea table or massage bed is switched open.
    /// </summary>
    public bool IsOpen(string site) => !Closed.Contains(site);

    /// <summary>
    /// Whether soaks leave the effect alone.
    /// </summary>
    public bool Keeps(string effect) => Kept.Contains(effect);

    /// <summary>
    /// What <paramref name="id"/> is waiting on at a bathhouse, or null when it is not a waiting guest.
    /// </summary>
    public GuestWait? WaitOf(CharacterId id) => Waits.TryGetValue(id, out var wait) ? wait : null;

    /// <summary>
    /// The business of <paramref name="faction"/> (a viewer without a faction: the host's); <see cref="BusinessView.Empty"/> for none yet.
    /// </summary>
    public BusinessView Business(int faction) => Businesses.TryGetValue(faction >= 0 ? faction : Host, out var view) ? view : BusinessView.Empty;
}

/// <summary>
/// How <see cref="BathhouseView"/> crosses from a server to a joined player's game. The system builds a new view once a game second, so a view
/// handed over again is written from the bytes of the last time.
/// </summary>
public sealed class BathhouseViewCodec : ISnapshotExtraCodec<BathhouseView>
{
    /// <summary>
    /// The view written last and its bytes.
    /// </summary>
    (BathhouseView View, byte[] Bytes)? _last;

    public void Write(BinaryWriter writer, BathhouseView view)
    {
        if (_last is not { } last || !ReferenceEquals(last.View, view)) _last = last = (view, Bytes(view));
        writer.Write(last.Bytes);
    }

    public BathhouseView Read(BinaryReader r) => new()
    {
        Host = r.ReadInt32(),
        Pieces = r.ReadMap(static r => r.ReadString(), ReadPiece, StringComparer.Ordinal),
        Bars = r.ReadMap(static r => r.ReadString(), static r => r.ReadList(ReadBar).ToArray(), StringComparer.Ordinal),
        CheckIns = r.ReadMap(static r => r.ReadString(), ReadCheckIn, StringComparer.Ordinal),
        Closed = r.ReadList(static r => r.ReadString()).ToHashSet(StringComparer.Ordinal),
        Kept = r.ReadList(static r => r.ReadString()).ToHashSet(StringComparer.Ordinal),
        Waits = r.ReadMap(static r => r.ReadId(), static r => new GuestWait(r.ReadString(), r.ReadDouble())),
        Businesses = r.ReadMap(static r => r.ReadInt32(), ReadBusiness),
    };

    /// <summary>
    /// The bytes of <paramref name="view"/>.
    /// </summary>
    static byte[] Bytes(BathhouseView view)
    {
        using var buffer = new MemoryStream();
        using (var w = new BinaryWriter(buffer)) WriteView(w, view);
        return buffer.ToArray();
    }

    /// <summary>
    /// Writes the view, each collection in its order (the system's are sorted).
    /// </summary>
    static void WriteView(BinaryWriter w, BathhouseView view)
    {
        w.Write(view.Host);
        w.WriteMap(view.Pieces, static (w, k) => w.Write(k), WritePiece);
        w.WriteMap(view.Bars, static (w, k) => w.Write(k), static (w, bars) => w.WriteList(bars, WriteBar));
        w.WriteMap(view.CheckIns, static (w, k) => w.Write(k), WriteCheckIn);
        w.WriteList(view.Closed, static (w, s) => w.Write(s));
        w.WriteList(view.Kept, static (w, s) => w.Write(s));
        w.WriteMap(view.Waits, static (w, id) => w.Write(id), static (w, wait) =>
        {
            w.Write(wait.What);
            w.Write(wait.HoursLeft);
        });
        w.WriteMap(view.Businesses, static (w, f) => w.Write(f), WriteBusiness);
    }

    #region Pieces

    static void WritePiece(BinaryWriter w, PieceView piece)
    {
        var heat = piece.Heat;
        int[] numbers = [(int)heat.Heat, heat.Boilers, heat.On, heat.Lit, heat.Seats, heat.Capacity, heat.Water, piece.Taken, piece.Seats, piece.Left];
        foreach (int number in numbers) w.Write(number);

        w.Write(piece.Tea);
    }

    static PieceView ReadPiece(BinaryReader r)
    {
        var heat = new BuildingHeat((Heat)r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        return new PieceView(heat, r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
    }

    static void WriteBar(BinaryWriter w, Bar bar)
    {
        w.Write(bar.Name);
        w.Write(bar.Fraction);
        w.Write(bar.Value);
        w.Write(bar.Tip);
    }

    static Bar ReadBar(BinaryReader r) => new(r.ReadString(), r.ReadSingle(), r.ReadString(), r.ReadString());

    static void WriteCheckIn(BinaryWriter w, CheckInView check)
    {
        w.Write(check.Need is { } need ? (int)need : -1);
        w.Write(check.Towel);
        w.Write(check.Soap);
        w.Write(check.Owner);
    }

    static CheckInView ReadCheckIn(BinaryReader r)
    {
        int need = r.ReadInt32();
        return new CheckInView(need < 0 ? null : (CheckInNeed)need, r.ReadBoolean(), r.ReadBoolean(), r.ReadInt32());
    }

    #endregion

    #region Business

    static void WriteBusiness(BinaryWriter w, BusinessView business)
    {
        WriteCounter(w, business.Counter);
        w.WriteList(business.Guests.OnTheWay, static (w, s) => w.Write(s));
        w.WriteList(business.Guests.Guests, WriteGuest);
        WriteReviews(w, business.Reviews);
    }

    static BusinessView ReadBusiness(BinaryReader r)
    {
        var counter = ReadCounter(r);
        var guests = new GuestsNow([.. r.ReadList(static r => r.ReadString())], [.. r.ReadList(ReadGuest)]);
        return new BusinessView(counter, guests, ReadReviews(r));
    }

    static void WriteCounter(BinaryWriter w, CounterView counter)
    {
        w.Write(counter.Open);
        w.WriteList(counter.Percents, static (w, p) => w.Write(p));
        w.Write(counter.VisitPrice);
        w.Write(counter.Groups);
        w.Write(counter.Visits);
        w.Write(counter.Latest);
        w.WriteList(counter.Recent, static (w, s) => w.Write(s));
    }

    static CounterView ReadCounter(BinaryReader r) =>
        new(r.ReadBoolean(), [.. r.ReadList(static r => r.ReadInt32())], r.ReadInt64(), r.ReadInt32(), r.ReadInt32(), r.ReadString(),
            [.. r.ReadList(static r => r.ReadString())]);

    static void WriteGuest(BinaryWriter w, GuestView guest)
    {
        w.Write(guest.Name);
        w.Write(guest.Kind);
        w.Write(guest.Status);
        w.Write(guest.Left);
        w.Write(guest.Quality);
        w.Write(guest.Issues);
    }

    static GuestView ReadGuest(BinaryReader r) => new(r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadSingle(), r.ReadString());

    static void WriteReviews(BinaryWriter w, ReviewsNow reviews)
    {
        var s = reviews.Summary;
        w.Write(s.Total);
        w.Write(s.Recent);
        w.Write(s.PerDay);
        w.Write(s.Failed);
        w.Write(s.Refused);
        w.Write(s.Earned);
        w.WriteList(reviews.Records, WriteRecord);
        w.Write(reviews.Rank);
        w.Write(reviews.Unlocked);
        w.Write(reviews.Limit);
    }

    static ReviewsNow ReadReviews(BinaryReader r)
    {
        var summary = new GuestSummary(r.ReadInt32(), r.ReadInt32(), r.ReadDouble(), r.ReadInt32(), r.ReadInt32(), r.ReadInt64());
        return new ReviewsNow(summary, [.. r.ReadList(ReadRecord)], r.ReadString(), r.ReadInt32(), r.ReadInt32());
    }

    static void WriteRecord(BinaryWriter w, GuestRecord record)
    {
        w.Write(record.Hour);
        w.Write(record.Name);
        w.Write(record.Kind);
        w.Write((int)record.Outcome);
        w.Write(record.Paid);
        w.Write(record.Quality);
        w.Write(record.Reason);
    }

    static GuestRecord ReadRecord(BinaryReader r) =>
        new(r.ReadDouble(), r.ReadString(), r.ReadString(), (GuestOutcome)r.ReadInt32(), r.ReadInt64(), r.ReadSingle(), r.ReadString());

    #endregion
}
