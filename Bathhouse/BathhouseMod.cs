using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Network;
using Bathhouse.Records;
using Bathhouse.Staffing;
using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Data.Gameplay.Combat;
using Meitou.Modding;
using Meitou.Simulation;

namespace Bathhouse;

/// <summary>
/// The mod's entry, named by "entry" in meitou.json (docs/bathhouse.md): adds the records in the data phase, then registers the settings, the bath
/// and visit goals, the towel's use, the Soothed buff, the system, the panels and the debug rows.
/// </summary>
public sealed class BathhouseMod : IMod, IModDataPhase
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "bathhouse";

    /// <summary>
    /// The snapshot extra's name: the view every panel reads (docs/bathhouse.md "Multiplayer").
    /// </summary>
    public const string ViewName = "view";

    /// <summary>
    /// The system of the latest world on a game that runs it (the host's), for the combat moves and the debug rows.
    /// </summary>
    BathhouseSystem? _latest;

    /// <summary>
    /// The tea sit's COMBAT_TECHNIQUE (<see cref="AnimationRecords"/>); null when the data phase did not add it (customers then sit as the game
    /// rests).
    /// </summary>
    CombatTechnique? _teaSit;

    /// <summary>
    /// The tea sit clip's length, in seconds: it loops.
    /// </summary>
    const float TeaSitSeconds = 2.5f;

    /// <summary>
    /// The bath's kneel-in and wash COMBAT_TECHNIQUEs (<see cref="AnimationRecords"/>); null when the data phase did not add them (bathers then
    /// sit as the game rests).
    /// </summary>
    CombatTechnique? _bathEnter, _bathWash;

    /// <summary>
    /// The tub scrubber's floor scrub COMBAT_TECHNIQUE (<see cref="AnimationRecords"/>); null when the data phase did not add it (scrubbers then
    /// stand as the game idles).
    /// </summary>
    CombatTechnique? _floorScrub;

    /// <summary>
    /// Adds the mod's items, machines, furniture, research and bath goal to the merged game data.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        foreach (var record in BathhouseData.Records(context.Data)) context.Apply(record);
        int linked = AnimationRecords.LinkRaces(context);
        context.Log($"bathhouse: animations linked to {linked} races on the human skeletons");
    }

    /// <summary>
    /// Registers everything the mod runs.
    /// </summary>
    public void Initialize(ModContext context)
    {
        ModText.Register(context);
        var settings = context.AddSettings(BathhouseSettings.Current);
        context.AddGoalType(Soaks.Row, ModText.Mark("Bathhouse: taking a bath"));
        context.AddGoalType(Clientele.Row, ModText.Mark("Bathhouse: visiting the bathhouse"));
        foreach (var role in StaffRoles.All)
        {
            context.AddJobType(StaffRoles.TypeOf(role), StaffRoles.Name(role));
            context.AddJobOffer(StaffRoles.Offer(role));
        }
        context.AddStatusEffect(Soothing.Soothed);
        context.AddStatusEffect(Soothing.Massaged);
        context.AddPlacementRule(Cisterns.Placement);
        Decorations.Load(context.Data);

        var purpose = context.RngPurpose;
        context.AddItemUse(Ids.Towel, use => Towels.Use(use, purpose));
        _teaSit = context.Data.Find(Ids.TeaSitMove) is { } sit ? CombatTechnique.From(sit) : null;
        context.AddCombatMove(TeaSitMove);
        _bathEnter = context.Data.Find(Ids.BathEnterMove) is { } enter ? CombatTechnique.From(enter) : null;
        _bathWash = context.Data.Find(Ids.BathWashMove) is { } wash ? CombatTechnique.From(wash) : null;
        context.AddCombatMove(BathMove);
        _floorScrub = context.Data.Find(Ids.FloorScrubMove) is { } scrub ? CombatTechnique.From(scrub) : null;
        context.AddCombatMove(ScrubMove);
        context.AddSystem("bathhouse", build => _latest = new BathhouseSystem(purpose, build.Data), SystemAnchor.End);
        var feed = Network(context);
        context.Harmony.PatchAll(typeof(BathhouseMod).Assembly);
        if (FiefdomDraw.Patch(context.Harmony) is { } drawn) context.Log(drawn);
        context.AddUi(new BathhouseUi(feed, new CounterLedger(feed, context.Enqueue, () => context.Tick)));
        var whatsNew = WhatsNewWindow.Add(context, settings, () => feed.Running);
        ThanksWindow.Add(context, settings, whatsNew, () => feed.Running);
        context.AddUi(new WaitingStatus(() => feed.Current));
        context.AddDebugCommand("Bathhouse: tubs and bathers", _ => Told(context, _latest?.View ?? "no world yet"));
        context.AddDebugCommand("Bathhouse: send customers (kind)", debug => SendCustomers(debug, tea: false), hasField: true);
        context.AddDebugCommand("Bathhouse: send tea customers (kind)", debug => SendCustomers(debug, tea: true), hasField: true);
    }

    /// <summary>
    /// Registers the commands and the view that carry the bathhouse to joined players (docs/bathhouse.md "Multiplayer"); the feed the panels read.
    /// </summary>
    ViewFeed Network(ModContext context)
    {
        Commands.Register(context);
        context.RegisterSnapshotExtra(ViewName, new BathhouseViewCodec());
        context.AddSystem("bathhouse view", _ => new ViewSource(() => _latest), SystemAnchor.End);
        var feed = new ViewFeed();
        context.AddFrame(frame => feed.Take(frame.Snapshot));
        ConditionBars.View = () => feed.Current;
        return feed;
    }

    /// <summary>
    /// The tea sit, looping, for a customer sitting at a tea table (a mod combat move: read-only, from the last serial step's view).
    /// </summary>
    CombatMove? TeaSitMove(World world, CharacterId id, long tick)
    {
        if (_teaSit is null || _latest?.SitsAtTea(id) != true) return null;

        float seconds = tick * world.TickSeconds;
        return new CombatMove(_teaSit, seconds % TeaSitSeconds / TeaSitSeconds);
    }

    /// <summary>
    /// The bath clips for a bather in the water: kneeling in from the tick it sat down plus its own short hold
    /// (<see cref="AnimationRecords.BathDelay"/>), then washing on a loop (a mod combat move: read-only, from
    /// the last serial step's view).
    /// </summary>
    CombatMove? BathMove(World world, CharacterId id, long tick)
    {
        if (_bathEnter is null || _bathWash is null || _latest?.BathingSince(id) is not { } since) return null;

        float seconds = (tick - since) * world.TickSeconds - AnimationRecords.BathDelay(Rng.Key(id));
        var (enter, progress) = AnimationRecords.BathFrame(seconds);
        return new CombatMove(enter ? _bathEnter : _bathWash, progress);
    }

    /// <summary>
    /// The floor scrub, looping from the tick a tub scrubber started scrubbing (a mod combat move: read-only, from the last serial step's view).
    /// </summary>
    CombatMove? ScrubMove(World world, CharacterId id, long tick)
    {
        if (_floorScrub is null || _latest?.ScrubbingSince(id) is not { } since) return null;

        return new CombatMove(_floorScrub, AnimationRecords.ScrubFrame((tick - since) * world.TickSeconds));
    }

    /// <summary>
    /// The debug rows that send a group of the typed customer kind now (drifters, traders, hunters or shek): come as usual, or come only for tea
    /// (<paramref name="tea"/>).
    /// </summary>
    static string SendCustomers(DebugCommandContext debug, bool tea)
    {
        string kind = debug.Field.Trim().ToLowerInvariant();
        if (CustomerTypes.Find(kind) is not { Spawnable: true })
            return $"Kinds: {string.Join(", ", CustomerTypes.All.Where(k => k.Spawnable).Select(k => k.Key))}";

        debug.Enqueue(new SendCustomersCommand(kind, tea) { Tick = debug.Tick });
        return tea ? $"Sending {kind} for tea." : $"Sending {kind}.";
    }

    /// <summary>
    /// Logs a debug answer too (the status line shows only its start).
    /// </summary>
    static string Told(ModContext context, string answer)
    {
        context.Log(answer);
        return answer;
    }
}
