using Bathhouse.Customers;
using Bathhouse.Network;
using Bathhouse.Records;
using Bathhouse.Staffing;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Bathhouse.Bathing;

/// <summary>
/// The bathhouse's panel lines (docs/bathhouse.md "Panels"): a tub shows its water and seats and the bath button, a boiler what it heats and the
/// switches for the bad effects soaks clear, a counter its check-in line and the button of its ledger window (<see cref="CounterLedger"/>), a tea
/// table and a massage station their price; a piece with
/// a staff job (<see cref="StaffRoles.OfferedBy"/>) adds the button that assigns it. The sources run on the host's thread and read only the
/// published view (<see cref="ViewFeed"/>), so they work on a joined player's game too; prices and the rank are the viewer's faction's.
/// </summary>
public sealed class BathhouseUi(ViewFeed feed, CounterLedger ledger) : IUiExtension
{
    /// <summary>
    /// The most debuff switches a boiler's panel shows (the panel holds about six lines).
    /// </summary>
    public const int MaxDebuffLines = 4;

    /// <summary>
    /// The tooltip of a counter without a clerk.
    /// </summary>
    static readonly string ClerkTip = ModText.Mark("Keep one of your people beside the counter: press Assign selected: Bathhouse clerk with them selected.");

    /// <summary>
    /// The tooltip of a counter without a warm tub.
    /// </summary>
    static readonly string WarmTip = ModText.Mark("No tub in this building is warm with a free seat: switch a powered steam boiler on and keep Water in a store here.");

    /// <summary>
    /// The tooltip of a counter whose warm tubs are all dirty and wait for their scrubber.
    /// </summary>
    static readonly string ScrubTip = ModText.Mark("The warm tubs here are dirty: their Tub scrubber cleans each once it is empty. The tub's Scrubber row says what they are doing.");

    /// <summary>
    /// The tooltip of a ready counter.
    /// </summary>
    static readonly string SuppliesTip = ModText.Mark("Customers bathe without a towel or soap the counter and this building's stores lack, for a lower quality and price.");

    public string Id => BathhouseMod.Id;

    public void Register(UiRegistration registration)
    {
        registration.AddBuildingActions(Lines);
        ConditionBars.Register(registration);
        ledger.Register(registration);
    }

    /// <summary>
    /// The lines of the selected piece: none for a piece that is not the bathhouse's or not the viewer's, or before a world runs.
    /// </summary>
    IEnumerable<UiBuildingAction> Lines(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || !feed.Running) return [];

        // The staff button first: the panel clips lines past its lower edge, and a storage piece's own lines push ours down.
        var lines = new List<UiBuildingAction>();
        if (StaffRoles.OfferedBy(building.Record) is { } role && building.SiteId is { } site) lines.Add(AssignLine(context, site, role));

        lines.AddRange(PieceLines(context, feed.Current, feed.Mine));
        return lines.Select(l => l.At(PanelOrder.Own));
    }

    /// <summary>
    /// The piece's own lines, after its staff button.
    /// </summary>
    IEnumerable<UiBuildingAction> PieceLines(UiBuildingContext context, BathhouseView bathhouse, BusinessView mine)
    {
        var building = context.Building;
        var counter = mine.Counter;
        if (building.Record == Ids.Counter && building.SiteId is { } site)
            return [CheckInLine(bathhouse.CheckIn(site)), OpenLine(context, bathhouse, site, ModText.Mark("check-in")), LedgerLine(site)];

        if (building.Record == Ids.ReviewBoard) return ReviewLines(context, mine.Reviews);
        if (building.Record == Ids.TeaTable && building.SiteId is { } table)
            return [OpenLine(context, bathhouse, table, ModText.Mark("tea")), PriceLine(context, Service.Tea, counter.Percent(Service.Tea), Tooltip(Service.Tea))];

        if (building.Record == Ids.MassageBed && building.SiteId is { } bed) return [OpenLine(context, bathhouse, bed, ModText.Mark("massage"))];
        if (building.Record == Ids.MassageStation)
            return [PriceLine(context, Service.Massage, counter.Percent(Service.Massage), Tooltip(Service.Massage))];
        if (bathhouse.Piece(building.SiteId) is not { } view) return [];

        if (building.Record == Ids.Boiler) return [BoilerLine(view), .. DebuffLines(context, bathhouse)];
        return view.Tea ? [] : [BatheLine(context)];
    }

    /// <summary>
    /// A piece's open switch: an open counter checks customers in, an open tea table or massage bed is offered to them. Pressing it flips it.
    /// </summary>
    static UiBuildingAction OpenLine(UiBuildingContext context, BathhouseView bathhouse, string site, string service)
    {
        bool open = bathhouse.IsOpen(site);
        var flip = new OpenPieceCommand(site, !open) { Tick = 0 };
        string caption = open
            ? ModText.Format("Open for {1} (press to close)", ModText.Get(service))
            : ModText.Format("Closed for {1} (press to open)", ModText.Get(service));
        string tooltip = open
            ? ModText.Get("Customers use this. Close it when you run out of what it needs.")
            : ModText.Get("Customers skip this until you open it again.");
        return new UiBuildingAction(caption, tooltip, Send(context, flip));
    }

    /// <summary>
    /// A staff button: gives the selected characters the piece's job.
    /// </summary>
    static UiBuildingAction AssignLine(UiBuildingContext context, string site, StaffRole role)
    {
        var assign = new AssignStaffCommand(site, role) { Tick = 0 };
        string tooltip = ModText.Get("Adds this job to the selected characters' jobs (remove it in their jobs panel).");
        return new UiBuildingAction(ModText.Format("Assign selected: {1}", ModText.Get(StaffRoles.Name(role))), tooltip, Send(context, assign));
    }

    /// <summary>
    /// The tooltip of the tea or massage price line.
    /// </summary>
    static string Tooltip(Service service)
    {
        long price = (long)Math.Round(Pricing.Suggested(service, TubKind.Small));
        string what = service == Service.Tea
            ? ModText.Get("a Tea Set before the soak")
            : ModText.Get("an hour of massage: a tenth at the attendant's Dexterity 0, all of it at 100");
        return ModText.Format("Suggested {1} cats for {2}. Press for the next step.", price, what);
    }

    /// <summary>
    /// A tub's button: sends the selected characters to bathe in it.
    /// </summary>
    static UiBuildingAction BatheLine(UiBuildingContext context)
    {
        string tub = context.Building.SiteId!;
        return new UiBuildingAction(ModText.Get("Take a bath"), ModText.Get("Sends the selected characters to soak in this tub."), Bathe(context, tub));
    }

    /// <summary>
    /// The press of a tub's button: queues the command that sends the selection.
    /// </summary>
    static Action Bathe(UiBuildingContext context, string tub) => () => context.Enqueue(new BatheCommand(tub) { Tick = context.Tick });

    /// <summary>
    /// A boiler's line: its building's heat and how many seats the lit boilers heat.
    /// </summary>
    static UiBuildingAction BoilerLine(PieceView view)
    {
        var heat = view.Heat;
        string caption = ModText.Format("Tubs: {1}", BathhouseSystem.Describe(heat.Heat));
        string tooltip = ModText.Format(
            "{1} of {2} boilers lit, heating {3} seats for {4} in tubs. {5} Water in store.",
            heat.Lit,
            heat.Boilers,
            heat.Capacity,
            heat.Seats,
            heat.Water);
        return new UiBuildingAction(caption, tooltip, Nothing);
    }

    /// <summary>
    /// One switch per bad effect of any mod (the first <see cref="MaxDebuffLines"/>): whether a soak clears it.
    /// </summary>
    static IEnumerable<UiBuildingAction> DebuffLines(UiBuildingContext context, BathhouseView bathhouse)
    {
        foreach (var effect in Soothing.Debuffs.Take(MaxDebuffLines))
        {
            bool kept = bathhouse.Keeps(effect.Id);
            string caption = kept ? ModText.Format("Soaks clear {1}: off", effect.Name) : ModText.Format("Soaks clear {1}: on", effect.Name);
            yield return new UiBuildingAction(caption, effect.Description, Switch(context, effect.Id, !kept));
        }
    }

    /// <summary>
    /// The press of a debuff switch: queues the command that keeps the effect, or clears it again.
    /// </summary>
    static Action Switch(UiBuildingContext context, string effect, bool keep) =>
        () => context.Enqueue(new KeepDebuffCommand(effect, keep) { Tick = context.Tick });

    /// <summary>
    /// The counter's check-in line: ready with the towel and soap a customer gets, or what it waits for, with what to do about it as the tooltip.
    /// </summary>
    static UiBuildingAction CheckInLine(CheckInView? view)
    {
        if (view is not { } now) return new UiBuildingAction(ModText.Get("Check-in: starting"), null, Nothing);

        return now.Need switch
        {
            CheckInNeed.Clerk => new UiBuildingAction(ModText.Get("Check-in needs: a clerk"), ModText.Get(ClerkTip), Nothing),
            CheckInNeed.WarmTub => new UiBuildingAction(ModText.Get("Check-in needs: a warm tub"), ModText.Get(WarmTip), Nothing),
            CheckInNeed.Scrub => new UiBuildingAction(ModText.Get("Check-in needs: a tub scrubbed"), ModText.Get(ScrubTip), Nothing),
            _ => new UiBuildingAction(ModText.Format("Check-in: ready, {1}", Supplies(now)), ModText.Get(SuppliesTip), Nothing),
        };
    }

    /// <summary>
    /// The towel and soap a customer would get, as the ready line names them.
    /// </summary>
    static string Supplies(CheckInView view) => (view.Towel, view.Soap) switch
    {
        (true, true) => ModText.Get("towel and soap"),
        (true, false) => ModText.Get("towel, no soap"),
        (false, true) => ModText.Get("soap, no towel"),
        _ => ModText.Get("no towel or soap"),
    };

    /// <summary>
    /// The counter's ledger button: opens its window, or closes it.
    /// </summary>
    UiBuildingAction LedgerLine(string counter)
    {
        string caption = ledger.Shows(LedgerPage.Counter) ? ModText.Get("Close the bathhouse ledger") : ModText.Get("Open the bathhouse ledger");
        string tooltip = ModText.Get("Check-in, opening, prices, the guests now and the last three days' reviews, in a window of their own.");
        return new UiBuildingAction(caption, tooltip, () => ledger.Toggle(LedgerPage.Counter, counter));
    }

    /// <summary>
    /// The review board's lines: the rank, the last three days' guests and failed arrivals, the most bathers per group (a press steps it), and the
    /// button that opens the reviews.
    /// </summary>
    UiBuildingAction[] ReviewLines(UiBuildingContext context, ReviewsNow now)
    {
        string rankTip = ModText.Get("A soak scoring 100% or more (bonuses included) earns a point, a complaint loses one. 10 points raise the rank.");
        var summary = now.Summary;
        string guests = ModText.Format("Guests: {1} in 3 days ({2} a day), {3} in all", summary.Recent, summary.PerDay.ToString("0.0"), summary.Total);
        string failed = ModText.Format("Failed to arrive: {1} in 3 days", summary.Failed);
        string read = ledger.Shows(LedgerPage.Reviews) ? ModText.Get("Close the reviews") : ModText.Get("Read the reviews");
        return
        [
            new UiBuildingAction(now.Rank, rankTip, Nothing),
            new UiBuildingAction(guests, ModText.Get("Guests who soaked, paid or not."), Nothing),
            new UiBuildingAction(failed, ModText.Get("Gave up on the way, attacked on the road, found it closed or waited too long at the counter."), Nothing),
            GroupLimitLine(context, now),
            new UiBuildingAction(read, ModText.Get("Every guest of the last three game days, with how their visit went."), () => ledger.Toggle(LedgerPage.Reviews)),
        ];
    }

    /// <summary>
    /// The review board's group size line: the most bathers a group may bring of those the rank unlocked; a press steps it on, back to 1 after
    /// the most.
    /// </summary>
    static UiBuildingAction GroupLimitLine(UiBuildingContext context, ReviewsNow now)
    {
        int most = now.Limit <= 0 || now.Limit > now.Unlocked ? now.Unlocked : now.Limit;
        var next = new GroupLimitCommand(GroupSize.NextLimit(now.Limit, now.Unlocked)) { Tick = 0 };
        string tooltip = ModText.Get("The most bathers a group brings, never more than the tub seats in the building plus 2. Each rank unlocks 2 more. "
            + "Press for the next step.");
        return new UiBuildingAction(ModText.Format("Most bathers per group: {1} of {2} unlocked", most, now.Unlocked), tooltip, Send(context, next));
    }

    /// <summary>
    /// A service's price line: its percent of the suggested price; a press steps it on.
    /// </summary>
    static UiBuildingAction PriceLine(UiBuildingContext context, Service service, int percent, string tooltip)
    {
        var next = new PriceCommand(service, Pricing.Next(percent)) { Tick = 0 };
        return new UiBuildingAction(ModText.Format("{1} price: {2}% of suggested", Pricing.Shown(service), percent), tooltip, Send(context, next));
    }

    /// <summary>
    /// A press that queues a command, stamped with the tick it is pressed at (its own tick is a placeholder).
    /// </summary>
    static Action Send(UiBuildingContext context, SimCommand command) => () => context.Enqueue(command with { Tick = context.Tick });

    /// <summary>
    /// A press that does nothing: a line that only tells.
    /// </summary>
    static void Nothing()
    {
    }
}
