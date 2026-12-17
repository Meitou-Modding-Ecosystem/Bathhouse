using System.Globalization;
using Bathhouse.Customers;
using GutenStructure.Localisation;

namespace Bathhouse.Bathing;

/// <summary>
/// The ledger's Guests and Reviews pages (docs/bathhouse.md "Guest book"), laid from the system's published views.
/// </summary>
public static class GuestPages
{
    /// <summary>
    /// The most guests the Guests page lists.
    /// </summary>
    public const int MostGuests = 14;

    /// <summary>
    /// The table rows the Reviews page lists at once: 16 reviews, fewer when a long Why wraps onto more rows.
    /// </summary>
    public const int ReviewsShown = 16;

    /// <summary>
    /// The guest table's columns in a window <paramref name="inner"/> pixels wide inside its margins: name, kind, what it does, time left, quality
    /// so far, issues (the rest of the width).
    /// </summary>
    static float[] GuestColumns(float inner) => [170, 120, 220, 80, 70, inner - 660];

    /// <summary>
    /// The review table's columns in a window <paramref name="inner"/> pixels wide inside its margins: when, guest, kind, outcome, quality, why
    /// (the rest of the width).
    /// </summary>
    static float[] ReviewColumns(float inner) => [110, 160, 110, 130, 70, inner - 580];

    #region Guests

    /// <summary>
    /// The groups on their way, then a line per guest whose visit runs.
    /// </summary>
    public static void Guests(LedgerRows rows, GuestsNow now)
    {
        rows.Head(ModText.Mark("On the way"));
        if (now.OnTheWay.Length == 0) rows.Hint(ModText.Mark("No groups on their way."));
        foreach (string line in now.OnTheWay) rows.Text(line);

        rows.Head(ModText.Mark("Guests"));
        if (now.Guests.Length == 0)
        {
            rows.Hint(ModText.Mark("No guests in the bathhouse."));
            return;
        }

        rows.Hint(Demands(now.Guests));
        var columns = GuestColumns(rows.Inner);
        rows.Cells([ModText.Mark("Guest"), ModText.Mark("Kind"), ModText.Mark("Doing"), ModText.Mark("Time left"), ModText.Mark("Quality"), ModText.Mark("Costing quality")], columns, header: true);
        foreach (var guest in now.Guests.Take(MostGuests))
            rows.Cells([guest.Name, guest.Kind, guest.Status, guest.Left, Percent(guest.Quality), guest.Issues], columns);

        if (now.Guests.Length > MostGuests) rows.Hint(ModText.Format("and {1} more.", now.Guests.Length - MostGuests));
    }

    /// <summary>
    /// What the guests' kinds demand: full pay from 80% quality, and each kind's complaint threshold.
    /// </summary>
    static string Demands(GuestView[] guests)
    {
        var kinds = guests.Select(g => g.Kind).Distinct().Select(k => CustomerTypes.All.FirstOrDefault(t => t.Name == k)).OfType<CustomerType>();
        string complain = string.Join(", ", kinds.Select(k => ModText.Format("{1} under {2}", ModText.Get(k.Name), k.Demand.ToString("P0"))));
        return ModText.Format("Guests pay in full from {1} quality, less below it, and complain: {2}.", Quality.FullPay.ToString("P0"), complain);
    }

    #endregion

    #region Reviews

    /// <summary>
    /// The last three days' totals, then the reviews from <paramref name="from"/> with Newer and Older buttons (<paramref name="page"/>).
    /// </summary>
    public static void Reviews(LedgerRows rows, ReviewsNow now, int from, string page)
    {
        var sum = now.Summary;
        if (now.Rank.Length > 0)
        {
            rows.Head(ModText.Mark("Rank"));
            rows.Text(now.Rank);
            rows.Hint(ModText.Mark("A soak scoring 100% or more (bonuses included) earns a point; a complaint loses one. Each rank lets better guests and "
                + "bigger groups come."));
        }

        rows.Head(ModText.Mark("Last three days"));
        rows.Text(ModText.Format(
            "{1} guests soaked ({2} a day), {3} since the bathhouse opened. {4} cats taken.",
            sum.Recent,
            sum.PerDay.ToString("0.0"),
            sum.Total,
            sum.Earned));
        rows.Text(ModText.Format("{1} failed to arrive or get a soak, {2} refused the price.", sum.Failed, sum.Refused));

        rows.Head(ModText.Mark("Reviews"));
        if (now.Records.Length == 0)
        {
            rows.Hint(ModText.Mark("No guests in the last three days."));
            return;
        }

        int start = Math.Min(from, Math.Max(0, now.Records.Length - 1));
        var columns = ReviewColumns(rows.Inner);
        rows.Cells([ModText.Mark("When"), ModText.Mark("Guest"), ModText.Mark("Kind"), ModText.Mark("Outcome"), ModText.Mark("Quality"), ModText.Mark("Why")], columns, header: true);
        int shown = Shown(now.Records, start, columns[^1] - 8);
        foreach (var record in now.Records.Skip(start).Take(shown)) rows.Cells(Cells(record), columns);

        PageButtons(rows, now.Records.Length, start, shown, page);
    }

    /// <summary>
    /// How many reviews from <paramref name="start"/> fit <see cref="ReviewsShown"/> table rows, their Whys wrapped to <paramref name="why"/>
    /// pixels (at least one).
    /// </summary>
    static int Shown(GuestRecord[] records, int start, float why)
    {
        int rowsUsed = 0;
        int shown = 0;
        foreach (var record in records.Skip(start))
        {
            rowsUsed += LedgerRows.Wrap(record.Reason, why).Count;
            if (shown > 0 && rowsUsed > ReviewsShown) break;
            shown++;
        }

        return shown;
    }

    /// <summary>
    /// A review's cells.
    /// </summary>
    static string[] Cells(GuestRecord record) =>
        [When(record.Hour), record.Name, record.Kind, Outcome(record), Percent(record.Quality), record.Reason];

    /// <summary>
    /// The Newer and Older buttons and which reviews show (<paramref name="shown"/> from <paramref name="start"/>).
    /// </summary>
    static void PageButtons(LedgerRows rows, int count, int start, int shown, string page)
    {
        int end = Math.Min(count, start + shown);
        string newer = Math.Max(0, start - ReviewsShown).ToString(CultureInfo.InvariantCulture);
        string older = end.ToString(CultureInfo.InvariantCulture);
        rows.Buttons(
            [(ModText.Mark("Newer"), page, newer, start > 0), (ModText.Mark("Older"), page, older, end < count)],
            ModText.Format("Showing {1} to {2} of {3}, newest first.", start + 1, end, count));
    }

    /// <summary>
    /// How a visit ended, in a few words.
    /// </summary>
    static string Outcome(GuestRecord record) => record.Outcome switch
    {
        GuestOutcome.Paid => ModText.Format("paid {1} cats", record.Paid),
        GuestOutcome.Complained => ModText.Get("complained"),
        GuestOutcome.TurnedAway => ModText.Get("refused the price"),
        _ => ModText.Get("failed to arrive"),
    };

    /// <summary>
    /// A game hour as a day and a time of day.
    /// </summary>
    public static string When(double hour)
    {
        int day = (int)Math.Floor(hour / 24);
        double inDay = hour - day * 24;
        return ModText.Format("Day {1} {2}", day, $"{(int)inDay:00}:{(int)(inDay % 1 * 60):00}");
    }

    #endregion

    /// <summary>
    /// A quality as a percent; a dash for none.
    /// </summary>
    static string Percent(float quality) => float.IsNaN(quality) ? "-" : quality.ToString("P0", CultureInfo.InvariantCulture);
}
