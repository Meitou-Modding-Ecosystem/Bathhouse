using System.Collections.Frozen;
using System.Numerics;
using System.Text;
using Bathhouse.Bathing;
using Bathhouse.Records;
using Bathhouse.Staffing;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

namespace Bathhouse.Customers;

/// <summary>
/// What a counter's check-in still lacks (<see cref="Clientele.Waiting"/>).
/// </summary>
public enum CheckInNeed
{
    /// <summary>
    /// One of the player's people within <see cref="Clientele.StaffReach"/> of the counter.
    /// </summary>
    Clerk,

    /// <summary>
    /// A warm tub with a free seat in the counter's building.
    /// </summary>
    WarmTub,

    /// <summary>
    /// Every warm tub with a free seat is dirty and waits for the scrubber who holds the job at it.
    /// </summary>
    Scrub,
}

/// <summary>
/// The bathhouse's customers (docs/bathhouse.md "Customers"): groups sent on a schedule while a counter is open, their members' visits (the visit
/// goal walks each to the counter, where it checks in, takes a towel and soap, agrees to the price and is sent to soak), and the payment or
/// complaint after the soak. Steps in the system's serial check; the goal's desire reads only what that step wrote.
/// </summary>
public sealed class Clientele(Heating heating, Soaks soaks, TubCare care, PopulationData data, RngPurpose purpose) : IModGoal
{
    #region State

    /// <summary>
    /// The visit goal's desire for an arriving customer: urgent tier, under the bath goal's.
    /// </summary>
    public const float Want = 0.7f;

    /// <summary>
    /// How near (ground plane) to the counter's front counts as there.
    /// </summary>
    public const float Reach = 30;

    /// <summary>
    /// How near a player's character must stand to a counter to staff it.
    /// </summary>
    public const float StaffReach = 80;

    /// <summary>
    /// The most groups on their way or visiting at once.
    /// </summary>
    public const int MostGroups = 2;

    /// <summary>
    /// Game hours a customer waits at the counter before leaving with a complaint.
    /// </summary>
    public const double MostWait = 2;

    /// <summary>
    /// Game hours after which a group is let go whatever its visits say.
    /// </summary>
    public const double GroupHours = 24;

    /// <summary>
    /// The visit goal's type and its walk's row.
    /// </summary>
    public static readonly TaskType Row = (TaskType)Ids.VisitGoalType;

    /// <summary>
    /// How near (ground plane) to a massage bed counts as there.
    /// </summary>
    public const float BedReach = 60;

    /// <summary>
    /// The roll's counter salt for the price.
    /// </summary>
    const ulong PriceSalt = 0x9_21CE;

    /// <summary>
    /// The roll's counter salt for the tea.
    /// </summary>
    const ulong TeaSalt = 0x7EA;

    /// <summary>
    /// The roll's counter salt for the massage.
    /// </summary>
    const ulong MassageSalt = 0x3A55;

    /// <summary>
    /// The roll's counter salt for what a group comes for.
    /// </summary>
    const ulong PlanSalt = 0x91A4;

    /// <summary>
    /// Groups by tag. Saved and hashed.
    /// </summary>
    readonly SortedDictionary<string, CustomerGroup> _groups = new(StringComparer.Ordinal);

    /// <summary>
    /// Visits by the customer's lasting id. Saved and hashed.
    /// </summary>
    readonly SortedDictionary<ulong, Visit> _visits = [];

    /// <summary>
    /// The visits of customers in the world now, by character id: what <see cref="IModGoal.Desire"/> reads. Rebuilt in the serial step.
    /// </summary>
    Dictionary<CharacterId, Visit> _present = [];

    /// <summary>
    /// The customers sitting at a tea table, published after each serial step for <see cref="SitsAtTea"/> (read from the animation's parallel step).
    /// </summary>
    volatile FrozenSet<CharacterId> _teaSitters = FrozenSet<CharacterId>.Empty;

    /// <summary>
    /// Fiefdom's residents who come in after work.
    /// </summary>
    public Residents Residents { get; } = new();

    /// <summary>
    /// The complaints' relation tally. Saved and hashed.
    /// </summary>
    public Complaints Complaints { get; } = new(data.Relations);

    /// <summary>
    /// The pieces switched closed (counters, tea tables, massage beds), by site id: a closed counter takes no check-ins, a closed table or bed is
    /// not offered. Saved and hashed.
    /// </summary>
    public SortedSet<string> Closed { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Whether a piece is switched open.
    /// </summary>
    public bool IsOpen(string piece) => !Closed.Contains(piece);

    /// <summary>
    /// The number of the next group's tag. Saved and hashed.
    /// </summary>
    public int Serial { get; set; }

    /// <summary>
    /// Each played faction's business by faction index (docs/bathhouse.md "Multiplayer"). Saved and hashed.
    /// </summary>
    readonly SortedDictionary<int, Business> _businesses = [];

    /// <summary>
    /// Each faction's business by faction index, for saving, hashing and the views.
    /// </summary>
    public IReadOnlyDictionary<int, Business> Businesses => _businesses;

    /// <summary>
    /// The business of <paramref name="faction"/>, started on first use.
    /// </summary>
    public Business Of(int faction)
    {
        if (!_businesses.TryGetValue(faction, out var business)) _businesses[faction] = business = new Business();
        return business;
    }

    /// <summary>
    /// Puts back a business read from a save.
    /// </summary>
    public void Restore(int faction, Business business) => _businesses[faction] = business;

    /// <summary>
    /// The groups, for saving, hashing and the views.
    /// </summary>
    public IReadOnlyCollection<CustomerGroup> Groups => _groups.Values;

    /// <summary>
    /// The visits, for saving, hashing and the views.
    /// </summary>
    public IReadOnlyCollection<Visit> Visits => _visits.Values;

    /// <summary>
    /// The work bars of the massages under way (<see cref="WorkBars"/>): each attendant's, filled with its customer's massage so far.
    /// </summary>
    public IEnumerable<(CharacterId Who, TaskBar Bar)> MassageBars() =>
        _visits.Values
            .Where(v => v.Phase == VisitPhase.Massage && v.Lying && !v.Attendant.IsNone)
            .Select(v => (v.Attendant, WorkBars.Bar(WorkBars.Massaging, v.Massaged / Massage.Hours)));

    /// <summary>
    /// Puts back a group read from a save.
    /// </summary>
    public void Restore(CustomerGroup group) => _groups[group.Tag] = group;

    /// <summary>
    /// Puts back a visit read from a save.
    /// </summary>
    public void Restore(Visit visit) => _visits[visit.Customer.Value] = visit;

    /// <summary>
    /// Forgets every group and visit (before a save is read).
    /// </summary>
    public void Clear()
    {
        _groups.Clear();
        _visits.Clear();
        _present.Clear();
        Closed.Clear();
        Residents.Clear();
        _businesses.Clear();
    }

    /// <summary>
    /// The faction a visit's group came to, else <see cref="Business.Unclaimed"/>.
    /// </summary>
    public int OwnerOf(Visit visit) => _groups.GetValueOrDefault(visit.Group)?.Owner ?? Business.Unclaimed;

    /// <summary>
    /// The business a visit's group came to.
    /// </summary>
    Business BusinessOf(Visit visit) => Of(OwnerOf(visit));

    /// <summary>
    /// Hands what a save older than layout 13 kept for the one bathhouse to the host's faction, and gives each group read from it the owner of
    /// its counter (else the host's faction).
    /// </summary>
    void Claim(World world)
    {
        int host = world.Player.Faction;
        if (_businesses.Remove(Business.Unclaimed, out var old) && host >= 0) _businesses.TryAdd(host, old);

        foreach (var group in _groups.Values.Where(g => g.Owner == Business.Unclaimed))
            group.Owner = world.Buildings.Find(group.Counter) is { } site && Played.Faction(world, site.Owner) ? site.Owner : host;
    }

    #endregion

    #region Stepping

    /// <summary>
    /// The serial step: a group sent when one is due, the groups kept on course or let go, and each present customer's visit stepped
    /// (<paramref name="hours"/>: game hours since the last step).
    /// </summary>
    public void Step(World world, IReadOnlyList<Tub> tubs, BathhouseSettings settings, double hours)
    {
        Claim(world);
        foreach (var business in _businesses.Values) business.Book.Prune(world.GameHours);
        foreach (int faction in Played.All(world))
        {
            Schedule(world, tubs, settings, faction);
            Invite(world, tubs, faction);
        }

        StepGroups(world);
        Find(world);
        foreach (var (who, visit) in _present.ToList())
        {
            if (!world.Characters.TryResolveNext(who, out int slot)) continue;
            if (visit.Phase is VisitPhase.Arriving or VisitPhase.TeaWaiting && Hurt(world, slot))
            {
                Fail(world, slot, visit, ModText.Mark("was hurt on the way in"));
                continue;
            }

            StepVisit(world, slot, visit, tubs, hours);
        }

        _teaSitters = _present
            .Where(p => p.Value.Phase == VisitPhase.Tea && p.Value.Sitting)
            .Select(p => p.Key)
            .ToFrozenSet();
    }

    /// <summary>
    /// Whether a customer sits at a tea table (as of the last serial step): it then plays the tea sit (<see cref="AnimationRecords.TeaSitClip"/>).
    /// </summary>
    public bool SitsAtTea(CharacterId id) => _teaSitters.Contains(id);

    /// <summary>
    /// Sends a group of a kind to <paramref name="faction"/>'s open counter or tea table now, whatever the schedule and reputation say (the debug
    /// row); false when it could not.
    /// </summary>
    public bool SendNow(World world, IReadOnlyList<Tub> tubs, CustomerType kind, int faction)
    {
        var counter = Spawner.OpenCounter(world, faction, b => Warm(tubs, b), IsOpen);
        var table = OpenTable(world, faction, counter);
        if (counter is null && table is null || !kind.Spawnable) return false;

        return SpawnGroup(world, kind, faction, counter, table, tubs, BathhouseSettings.Current);
    }

    /// <summary>
    /// Sends a group of a kind come only for tea to <paramref name="faction"/>'s open tea table now (the tea debug row); false when it could not.
    /// </summary>
    public bool SendForTea(World world, IReadOnlyList<Tub> tubs, CustomerType kind, int faction)
    {
        var counter = Spawner.OpenCounter(world, faction, b => Warm(tubs, b), IsOpen);
        var table = OpenTable(world, faction, counter) ?? OpenTable(world, faction, null);
        if (table is null || !kind.Spawnable) return false;

        return SpawnGroup(world, kind, faction, null, table, tubs, BathhouseSettings.Current);
    }

    /// <summary>
    /// Sends a group to <paramref name="faction"/>'s bathhouse when one is due: daytime, room for another of its groups, an open counter (its
    /// business open) or an open tea table of its own, and a kind at peace with it that may come.
    /// </summary>
    void Schedule(World world, IReadOnlyList<Tub> tubs, BathhouseSettings settings, int faction)
    {
        var business = Of(faction);
        if (settings.HoursBetweenGroups <= 0 || SentGroups(faction) >= MostGroups || world.GameHours < business.NextGroupAt) return;
        if (!Spawner.Daytime(world.GameHours)) return;

        var counter = business.Open ? Spawner.OpenCounter(world, faction, b => Warm(tubs, b), IsOpen) : null;
        var table = OpenTable(world, faction, counter);
        if (counter is null && table is null) return;

        business.NextGroupAt = world.GameHours + settings.HoursBetweenGroups;
        if (Spawner.Pick(world, data, Serial, purpose, business.Standing.Rank, faction) is not { } kind) return;

        SpawnGroup(world, kind, faction, counter, table, tubs, settings);
    }

    /// <summary>
    /// Spawns a group come for what <see cref="VisitPlans.Roll"/> picks of the open counter and tea table, as many as <see cref="GroupSize"/> rolls
    /// for the seats there (the counter building's tubs, else the tea tables'), sent to the tea table's door when it came for tea, else to the
    /// counter; false when the game refused the spawn. The group is <paramref name="owner"/>'s customers.
    /// </summary>
    bool SpawnGroup(World world, CustomerType kind, int owner, BuildSite? counter, BuildSite? table, IReadOnlyList<Tub> tubs,
        BathhouseSettings settings)
    {
        float draw = Rng.Float(Rng.Hash(world.Seed, (ulong)Serial, purpose, PlanSalt ^ (ulong)world.Tick));
        var plan = VisitPlans.Roll(draw, counter is not null, table is not null);
        var anchor = plan == VisitPlan.Tea ? table! : counter!;
        var goal = plan.HasTea() ? TeaVisits.WaitSpot(world, table!) : Spawner.FrontOf(counter!);

        string tag = $"bathhouse.customers.{Serial}";
        var standing = Of(owner).Standing;
        int cap = GroupSize.Cap(standing.Rank, Seats(world, anchor, tubs), settings.StartGroupSize, standing.GroupLimit);
        int size = GroupSize.Roll(world, Serial, purpose, cap);
        if (!Spawner.Spawn(world, data, kind, size, anchor, goal, tag)) return false;

        Serial++;
        _groups[tag] = new CustomerGroup { Tag = tag, Kind = kind.Key, Counter = anchor.Id, SpawnedAt = world.GameHours, Plan = plan, Owner = owner };
        Played.Post(world, owner, plan == VisitPlan.Tea
            ? ModText.Format("{1} are on their way for tea.", ModText.Get(kind.Name))
            : ModText.Format("{1} are on their way to the bathhouse.", ModText.Get(kind.Name)));
        return true;
    }

    /// <summary>
    /// The seats a group may fill: the tubs' in the counter's building, or the tea tables' in the tea table's building.
    /// </summary>
    static int Seats(World world, BuildSite anchor, IReadOnlyList<Tub> tubs) =>
        Spawner.IsCounter(anchor)
            ? tubs.Where(t => t.Building == anchor.Parent).Sum(t => t.Seats)
            : TeaVisits.Tables(world).Count(t => t.Parent == anchor.Parent) * TeaTables.Seats;

    /// <summary>
    /// The open tea table of <paramref name="faction"/>'s a group comes to: the nearest to the counter within <see cref="TeaReach"/> when there is
    /// one, else the first; null for none.
    /// </summary>
    BuildSite? OpenTable(World world, int faction, BuildSite? counter)
    {
        var open = TeaVisits.Tables(world).Where(t => t.Owner == faction && IsOpen(t.Id));
        if (counter is null) return open.FirstOrDefault();

        return open
            .Where(t => Soaks.Flat(t.Position, counter.Position) <= TeaReach)
            .OrderBy(t => Soaks.Flat(t.Position, counter.Position))
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// The groups the mod sent to <paramref name="faction"/>'s bathhouse (not residents who walked in).
    /// </summary>
    int SentGroups(int faction) => _groups.Values.Count(g => g.Kind != Residents.Kind && g.Owner == faction);

    /// <summary>
    /// Whether a building has a warm tub.
    /// </summary>
    bool Warm(IReadOnlyList<Tub> tubs, string? building) => tubs.Any(t => t.Building == building && heating.Of(building).Warm);

    #endregion

    #region Residents

    /// <summary>
    /// In the evening, invites one off-duty Fiefdom resident with the price in its purse to an open counter of <paramref name="faction"/>'s,
    /// staffed and with a warm free tub, while no resident is still on the way in there; the resident says it wants to relax after a hard day's
    /// work.
    /// </summary>
    void Invite(World world, IReadOnlyList<Tub> tubs, int faction)
    {
        var business = Of(faction);
        if (!business.Open || !Residents.Evening(world.GameHours) || ResidentArriving(faction)) return;
        if (Spawner.OpenCounter(world, faction, b => Warm(tubs, b), IsOpen) is not { } counter || !Staffed(world, counter)) return;
        if (FreeTub(world, counter, tubs) is not { } tub) return;

        long price = business.Prices.Visit(tub.Kind).Price;
        if (Residents.Pick(world, counter.Position, price, counter.Owner, Visiting) is not { } slot) return;

        EnlistResident(world, slot, counter);
    }

    /// <summary>
    /// Whether a resident is still on the way in to <paramref name="faction"/>'s bathhouse.
    /// </summary>
    bool ResidentArriving(int faction) =>
        _visits.Values.Any(v => v.Kind == Residents.Kind && v.Phase == VisitPhase.Arriving && OwnerOf(v) == faction);

    /// <summary>
    /// Whether a character is on a visit.
    /// </summary>
    public bool Visiting(CharacterId id) => _present.ContainsKey(id) || soaks.Of(id) is not null;

    /// <summary>
    /// Gives a resident a visit to the counter in a group of its own.
    /// </summary>
    void EnlistResident(World world, int slot, BuildSite counter)
    {
        var who = world.Characters.IdOf(slot);
        string tag = $"bathhouse.residents.{Serial++}";
        _groups[tag] = new CustomerGroup
        {
            Tag = tag, Kind = Residents.Kind, Counter = counter.Id, SpawnedAt = world.GameHours, Enlisted = true, Owner = counter.Owner,
        };

        var lasting = world.LastingIds.GetOrGive(who);
        var visit = new Visit { Customer = lasting, Group = tag, Kind = Residents.Kind };
        _visits[lasting.Value] = visit;
        _present[who] = visit;
        Residents.Came(world, who);

        Barks.Say(world, who, Residents.Kind, BarkEvent.Relax, purpose);
        Played.Post(world, counter.Owner, ModText.Format("{1} comes to the bathhouse to relax after work.", world.Characters.NameOf(who)));
    }

    #endregion

    #region Groups

    /// <summary>
    /// Each group: forgotten when its platoon is gone, let go when it is done, too old or its counter is gone, else kept held and on course until
    /// it loads, when its members are enlisted.
    /// </summary>
    void StepGroups(World world)
    {
        foreach (var group in _groups.Values.ToList())
        {
            if (group.Kind == Residents.Kind)
            {
                if (Finished(world, group)) EndVisits(world, group);
                continue;
            }

            var platoon = world.Platoons.All.FirstOrDefault(p => p.ModTag == group.Tag);
            if (platoon is null) Lost(world, group);
            else if (Finished(world, group)) Release(world, group, platoon);
            else Steer(world, group, platoon);
        }
    }

    /// <summary>
    /// Whether a group is done: too old, its counter gone, or enlisted with no visit still running.
    /// </summary>
    bool Finished(World world, CustomerGroup group)
    {
        if (world.GameHours - group.SpawnedAt > GroupHours || AnchorOf(world, group) is null) return true;

        return group.Enlisted && !_visits.Values.Any(v => v.Group == group.Tag && v.Phase != VisitPhase.Done);
    }

    /// <summary>
    /// Keeps a group held (a load lets go of holds) and, until it is enlisted, its stand-in on its way; enlists its members once it loads.
    /// </summary>
    void Steer(World world, CustomerGroup group, Platoon platoon)
    {
        if (!platoon.Held) PopulationSystem.HoldPlatoon(world, platoon.Id, true);
        if (group.Enlisted) return;

        var anchor = AnchorOf(world, group)!;
        var goal = group.Plan.HasTea() ? TeaVisits.WaitSpot(world, TeaTableOf(world, group) ?? anchor) : Spawner.FrontOf(anchor);
        PopulationSystem.SendPlatoon(world, platoon.Id, Spawner.Flat(goal));
        if (platoon.SquadId >= 0 && world.Squads.Find(platoon.SquadId) is { } squad) Enlist(world, group, squad.Members);
    }

    /// <summary>
    /// Gives each living person of a loaded group a visit.
    /// </summary>
    void Enlist(World world, CustomerGroup group, IEnumerable<CharacterId> members)
    {
        foreach (var who in members)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { Animal: null, DiedTick: < 0 }) continue;

            var lasting = world.LastingIds.GetOrGive(who);
            var phase = group.Plan.HasTea() ? VisitPhase.TeaWaiting : VisitPhase.Arriving;
            _visits[lasting.Value] = new Visit { Customer = lasting, Group = group.Tag, Kind = group.Kind, Plan = group.Plan, Phase = phase };
        }

        group.Enlisted = true;
    }

    /// <summary>
    /// Lets a group go: the game's travel takes its platoon back and may despawn it, and its visits end.
    /// </summary>
    void Release(World world, CustomerGroup group, Platoon platoon)
    {
        PopulationSystem.HoldPlatoon(world, platoon.Id, false);
        platoon.ModSpawned = false;
        platoon.ModTag = "";
        GaveUp(world, group);
        EndVisits(world, group);
    }

    /// <summary>
    /// Ends a group's visit goals and forgets it.
    /// </summary>
    void EndVisits(World world, CustomerGroup group)
    {
        foreach (var (who, visit) in _present.Where(p => p.Value.Group == group.Tag))
        {
            if (world.Characters.TryResolveNext(who, out int slot) && ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
        }

        Forget(group);
    }

    /// <summary>
    /// Writes down a let-go group's guests who never got a soak: the group when it never arrived, else each visit still arriving.
    /// </summary>
    void GaveUp(World world, CustomerGroup group)
    {
        string kind = CustomerTypes.Find(group.Kind)?.Name ?? group.Kind;
        var book = Of(group.Owner).Book;
        if (!group.Enlisted)
        {
            book.Add(new GuestRecord(world.GameHours, ModText.Format("{1} group", ModText.Get(kind)), kind, GuestOutcome.Failed, 0, float.NaN, ModText.Mark("gave up on the way")));
            return;
        }

        foreach (var visit in _visits.Values.Where(v => v.Group == group.Tag && v.Phase is VisitPhase.Arriving or VisitPhase.TeaWaiting))
        {
            string name = world.Characters.NameOf(world.LastingIds.Find(visit.Customer));
            book.Add(new GuestRecord(world.GameHours, name, kind, GuestOutcome.Failed, 0, float.NaN, ModText.Mark("gave up before reaching the counter")));
        }
    }

    /// <summary>
    /// A group whose platoon the game removed: posted and forgotten, and the next group may set out at once. One lost before it arrived was most
    /// likely wiped out on the road (Meitou's Fights far away setting lets held stand-ins fight off screen, by design: README).
    /// </summary>
    void Lost(World world, CustomerGroup group)
    {
        string name = CustomerTypes.Find(group.Kind)?.Name ?? group.Kind;
        string what = group.Enlisted
            ? ModText.Format("{1} on their way to the bathhouse left the world.", ModText.Get(name))
            : ModText.Format("{1} on their way to the bathhouse never made it, likely attacked on the road.", ModText.Get(name));
        Played.Post(world, group.Owner, what);
        var business = Of(group.Owner);
        if (!group.Enlisted)
        {
            string reason = group.Enlisted ? ModText.Mark("left the world") : ModText.Mark("never made it, likely attacked on the road");
            business.Book.Add(new GuestRecord(world.GameHours, ModText.Format("{1} group", ModText.Get(name)), name, GuestOutcome.Failed, 0, float.NaN, ModText.Get(reason)));
            WastelandLink.Tell(world, data, world.Buildings.Find(group.Counter)?.Position, WastelandMoments.LostOnRoad(name));
        }

        business.NextGroupAt = Math.Min(business.NextGroupAt, world.GameHours);
        Forget(group);
    }

    /// <summary>
    /// Forgets a group and its visits.
    /// </summary>
    void Forget(CustomerGroup group)
    {
        _groups.Remove(group.Tag);
        foreach (var visit in _visits.Values.Where(v => v.Group == group.Tag).ToList()) _visits.Remove(visit.Customer.Value);
    }

    /// <summary>
    /// Rebuilds <see cref="_present"/>: each visit's customer found by lasting id, in lasting-id order.
    /// </summary>
    void Find(World world)
    {
        var present = new Dictionary<CharacterId, Visit>();
        foreach (var visit in _visits.Values)
        {
            var who = world.LastingIds.Find(visit.Customer);
            if (!who.IsNone) present[who] = visit;
        }

        _present = present;
    }

    #endregion

    #region Goal

    float IModGoal.Desire(in ModGoalAsk ask) =>
        _present.TryGetValue(ask.Id, out var visit) && Wants(visit.Phase) ? Want : 0;

    /// <summary>
    /// Whether the visit goal acts out a phase: walking to the counter, the tea table's door, a tea seat or a massage bed.
    /// </summary>
    static bool Wants(VisitPhase phase) => phase is VisitPhase.Arriving or VisitPhase.Massage or VisitPhase.Tea or VisitPhase.TeaWaiting;

    /// <summary>
    /// Walks the customer to its counter's front, or stands it there when it has arrived; one going for a massage walks to its bed, one going for
    /// tea to its table.
    /// </summary>
    bool IModGoal.Start(World world, in ModGoalStart ask)
    {
        if (!_present.TryGetValue(ask.Id, out var visit)) return false;
        if (visit.Phase == VisitPhase.Massage) return ToBed(world, ask.Slot, visit);
        if (visit.Phase == VisitPhase.Tea) return ToTable(world, ask.Slot, visit);
        if (visit.Phase == VisitPhase.TeaWaiting) return ToDoor(world, ask.Slot, visit);
        if (CounterOf(world, visit) is not { } counter) return false;
        if (AtCounter(world, ask.Slot, counter))
            return TaskStart.Become(world, ask.Slot, CharacterTask.Idle, Row, TaskSource.Goal) == StartResult.Started;

        return TaskStart.Walk(world, ask.Slot, Spawner.FrontOf(counter), SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;
    }

    /// <summary>
    /// Nothing to undo: the goal starts again while the visit is arriving.
    /// </summary>
    void IModGoal.End(World world, int slot, CharacterId id, TaskType type, ModGoalEnd why)
    {
    }

    #endregion

    #region Visits

    /// <summary>
    /// One customer: an arriving one checks in at the counter, waits or leaves; a soaking one says its line on getting in; one on a massage bed is
    /// massaged.
    /// </summary>
    void StepVisit(World world, int slot, Visit visit, IReadOnlyList<Tub> tubs, double hours)
    {
        if (visit.Phase == VisitPhase.Arriving) Arrive(world, slot, visit, tubs);
        else if (visit.Phase == VisitPhase.Soaking) Soaking(world, slot, visit);
        else if (visit.Phase == VisitPhase.Massage) Massaging(world, slot, visit, hours);
        else if (visit.Phase == VisitPhase.Tea) Drinking(world, slot, visit, hours);
        else if (visit.Phase == VisitPhase.TeaWaiting) AwaitSeat(world, slot, visit, hours);
    }

    /// <summary>
    /// An arriving customer: leaves when the bathhouse closed or its counter is gone; at the counter, checks in, or leaves complaining after
    /// waiting too long.
    /// </summary>
    void Arrive(World world, int slot, Visit visit, IReadOnlyList<Tub> tubs)
    {
        bool open = BusinessOf(visit).Open;
        if (!open || CounterOf(world, visit) is not { } counter)
        {
            Fail(world, slot, visit, open ? ModText.Mark("its check-in counter was gone") : ModText.Mark("found the bathhouse closed"));
            return;
        }

        if (!AtCounter(world, slot, counter)) return;

        if (!IsOpen(counter.Id))
        {
            CheckInClosed(world, slot, visit);
            return;
        }

        if (double.IsNaN(visit.ArrivedAt)) visit.ArrivedAt = world.GameHours;
        visit.Waited = world.GameHours - visit.ArrivedAt;
        if (CheckIn(world, slot, visit, counter, tubs)) return;
        if (visit.Waited > MostWait) Unhappy(world, slot, visit, ModText.Mark("waited too long at the counter"), GuestOutcome.Failed);
    }

    /// <summary>
    /// The counter was switched closed: the customer goes as a failed arrival (tea it had is paid already).
    /// </summary>
    void CheckInClosed(World world, int slot, Visit visit) => Fail(world, slot, visit, ModText.Mark("found check-in closed"));

    /// <summary>
    /// A soaking customer says its line once it sits in the water; one whose soak is gone (a load, a fight) leaves.
    /// </summary>
    void Soaking(World world, int slot, Visit visit)
    {
        var who = world.Characters.IdOf(slot);
        if (soaks.Of(who) is not { } soak)
        {
            Fail(world, slot, visit, ModText.Mark("never got into the tub"));
            return;
        }

        if (!soak.Seated || visit.InTub) return;

        visit.InTub = true;
        Barks.Say(world, who, visit.Kind, BarkEvent.InTub, purpose);
    }

    /// <summary>
    /// The check-in: a clerk at the counter and a free warm tub in its building, then the price of the bath and the towel and soap in stock. True
    /// when the visit moved on (sent to soak, or turned away by the price); false to keep waiting.
    /// </summary>
    bool CheckIn(World world, int slot, Visit visit, BuildSite counter, IReadOnlyList<Tub> tubs)
    {
        if (!Staffed(world, counter) || FreeTub(world, counter, tubs) is not { } tub) return false;

        var stock = Stock.Of(world, counter);
        bool towel = stock.Towels is not null;
        bool soap = stock.Soap is not null;
        var (price, suggested) = BusinessOf(visit).Prices.Visit(tub.Kind, towel, soap);
        if (!Accepts(world, slot, visit, price / suggested) || !Residents.Covers(world, slot, visit.Kind, visit.Owed + price))
        {
            TurnedAway(world, slot, visit, price);
            return true;
        }

        bool dirty = DirtyFor(tub);
        if (!soaks.Send(world, slot, tub, player: false)) return false;

        Stock.Hand(world, slot, stock);
        visit.Towel = towel;
        visit.Soap = soap;
        visit.Price = price;
        visit.DirtyTub = dirty;
        visit.Phase = VisitPhase.Soaking;
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
        return true;
    }

    /// <summary>
    /// Whether the customer takes a price <paramref name="ratio"/> times the suggested one (<see cref="Pricing.AcceptChance"/>).
    /// </summary>
    bool Accepts(World world, int slot, Visit visit, double ratio, ulong salt = PriceSalt)
    {
        double tolerance = CustomerTypes.Find(visit.Kind)?.Tolerance ?? 1;
        ulong key = Rng.Key(world.Characters.IdOf(slot));
        double roll = Rng.Float(Rng.Hash(world.Seed, key, purpose, salt ^ (ulong)world.Tick));
        return roll < Pricing.AcceptChance(ratio, tolerance);
    }

    /// <summary>
    /// The first tub with a free seat, warm water and a clean use left for one more bather in the counter's building (<see cref="DirtyFor"/>), else
    /// the first dirty one nobody holds the scrubber job at. A dirty tub with a scrubber is left to empty and be scrubbed (customers wait for it).
    /// Null for none.
    /// </summary>
    Tub? FreeTub(World world, BuildSite counter, IReadOnlyList<Tub> tubs)
    {
        var free = WarmSeats(counter, tubs).ToList();
        if (free.FirstOrDefault(t => !DirtyFor(t)) is { } clean) return clean;

        return free.FirstOrDefault(t => !StaffRoles.StaffsPiece(world, t.Site.Id, StaffRole.Scrubber));
    }

    /// <summary>
    /// Whether one more bather getting into the tub finds it dirty: no clean use left beyond those the bathers in it now will use
    /// (<see cref="TubCare.DirtyFor"/>).
    /// </summary>
    bool DirtyFor(Tub tub) => care.DirtyFor(tub, soaks.All.Count(s => s.Tub == tub.Site.Id));

    /// <summary>
    /// The tubs with a free seat and warm water in the counter's building, clean or dirty.
    /// </summary>
    IEnumerable<Tub> WarmSeats(BuildSite counter, IReadOnlyList<Tub> tubs) =>
        tubs.Where(t => t.Building == counter.Parent && heating.Of(t.Building).Warm && soaks.FreeSeat(t) is not null);

    /// <summary>
    /// Whether one of the counter owner's people, alive and on their feet and not a customer (a Fiefdom resident visiting), stands at the counter.
    /// </summary>
    bool Staffed(World world, BuildSite counter)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true, Medical.Incapacitated: false } cold) continue;
            if (cold.Faction != counter.Owner) continue;
            if (_present.ContainsKey(table.IdOf(slot))) continue;
            if (Soaks.Flat(table.Next[slot].Position, counter.Position) <= StaffReach) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a guest walks to a counter or waits at it, so its clerk stays.
    /// </summary>
    public bool Expects(string counter) =>
        _visits.Values.Any(v => v.Phase == VisitPhase.Arriving && _groups.GetValueOrDefault(v.Group)?.Counter == counter);

    /// <summary>
    /// The visit's counter while it stands; null once it is gone.
    /// </summary>
    BuildSite? CounterOf(World world, Visit visit)
    {
        if (_groups.GetValueOrDefault(visit.Group) is not { } group || world.Buildings.Find(group.Counter) is not { } site) return null;

        return Spawner.IsCounter(site) ? site : null;
    }

    /// <summary>
    /// The group's counter, or for a group come for tea only its tea table, while it stands; null once it is gone.
    /// </summary>
    static BuildSite? AnchorOf(World world, CustomerGroup group)
    {
        if (world.Buildings.Find(group.Counter) is not { } site) return null;

        return Spawner.IsCounter(site) || TeaVisits.IsTable(site) ? site : null;
    }

    /// <summary>
    /// The tea table a group come for tea heads to: its own for tea only, else the open table nearest its counter; null for none.
    /// </summary>
    BuildSite? TeaTableOf(World world, CustomerGroup group)
    {
        if (AnchorOf(world, group) is not { } anchor) return null;

        return TeaVisits.IsTable(anchor) ? anchor : OpenTable(world, group.Owner, anchor);
    }

    /// <summary>
    /// Whether the customer stands at the counter's front and has stopped walking.
    /// </summary>
    static bool AtCounter(World world, int slot, BuildSite counter)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        return Soaks.Flat(hot.Position, Spawner.FrontOf(counter)) <= Reach && hot.Task != (byte)CharacterTask.GoTo;
    }

    #endregion

    #region Payment

    /// <summary>
    /// A customer's soak ended (the system's callback for soaks of people not the player's): a visit good enough for its kind takes a massage or
    /// pays (for the tea it had too); a visit not good enough complains; one that never soaked just leaves.
    /// </summary>
    public void Bathed(World world, int slot, Soak soak, SoakEnd end)
    {
        if (!_visits.TryGetValue(soak.Bather.Value, out var visit) || visit.Phase != VisitPhase.Soaking) return;
        if (soak.Missing > 0 && Robbed(world, slot, visit, soak.Missing)) return;

        if (end == SoakEnd.Abandoned)
        {
            Fail(world, slot, visit, ModText.Mark("never got into the tub"));
            return;
        }

        var kind = CustomerTypes.Find(visit.Kind);
        var tub = world.Buildings.Find(soak.Tub);
        float decor = Decorations.BonusIn(world, tub?.Parent);
        float size = Quality.SizeBonus(tub is null ? null : Tubs.KindOf(tub.Record));
        var quality = Quality.Of(soak.Soaked, soak.Lukewarm, visit.Waited, end == SoakEnd.Cold, visit.DirtyTub, visit.Towel, visit.Soap,
            soak.Robed == true, lateTea: false, decor, size);
        visit.Quality = quality.Total;
        if (end == SoakEnd.Cold) Barks.Say(world, world.Characters.IdOf(slot), visit.Kind, BarkEvent.Cold, purpose);
        bool complains = kind is null || quality.Total < kind.Demand;
        Rate(world, visit, quality.Score, complains);
        if (kind is null || complains)
        {
            Unhappy(world, slot, visit, quality.Losses());
            return;
        }

        visit.Owed += quality.Pay(visit.Price);
        if (!OfferMassage(world, slot, visit, tub?.Parent)) Pay(world, slot, visit, kind, quality.Losses());
    }

    /// <summary>
    /// Counts a finished soak toward the rank (<see cref="Customers.Standing"/>) and posts a rise.
    /// </summary>
    void Rate(World world, Visit visit, float score, bool complained)
    {
        var standing = BusinessOf(visit).Standing;
        if (!standing.Judge(score, complained)) return;

        Note(world, visit, ModText.Format("Your bathhouse rose to rank {1}: better guests may come, in bigger groups.", standing.Rank));
    }

    /// <summary>
    /// The customer pays what it owes and leaves happy.
    /// </summary>
    void Pay(World world, int slot, Visit visit, CustomerType kind, string why)
    {
        if (kind.Key == Residents.Kind) visit.Owed = Residents.Take(world, slot, visit.Owed);
        Played.Pay(world, OwnerOf(visit), visit.Owed);
        string name = world.Characters.NameOf(world.Characters.IdOf(slot));
        Note(world, visit, ModText.Format("{1} ({2}) paid {3} cats, {4}.", name, ModText.Get(kind.Name), visit.Owed, ModText.Get(why)));
        var book = BusinessOf(visit).Book;
        bool first = book.Total == 0;
        book.Add(new GuestRecord(world.GameHours, name, kind.Name, GuestOutcome.Paid, visit.Owed, visit.Quality, ModText.Get(why)));
        if (first) WastelandLink.Tell(world, data, CounterAt(world, visit), WastelandMoments.FirstGuest(name, kind.Name));

        Barks.Say(world, world.Characters.IdOf(slot), visit.Kind, BarkEvent.Happy, purpose);
        visit.Phase = VisitPhase.Done;
    }

    /// <summary>
    /// The customer leaves without paying: a complaint, maybe a fight (never from a resident, who is the player's own); the board lists it as
    /// <paramref name="outcome"/>.
    /// </summary>
    void Unhappy(World world, int slot, Visit visit, string why, GuestOutcome outcome = GuestOutcome.Complained)
    {
        var kind = CustomerTypes.Find(visit.Kind);
        bool complains = kind is not null && kind.Key != Residents.Kind;
        bool fight = complains && Complaints.Complain(world, slot, kind!, OwnerOf(visit), purpose, BathhouseSettings.Current);
        Barks.Say(world, world.Characters.IdOf(slot), visit.Kind, fight ? BarkEvent.Fight : BarkEvent.Complaint, purpose);

        string name = world.Characters.NameOf(world.Characters.IdOf(slot));
        string reason = fight ? ModText.Format("{1}, and picked a fight", ModText.Get(why)) : ModText.Get(why);
        Note(world, visit, ModText.Format("{1} ({2}) left without paying: {3}.", name, ModText.Get(kind?.Name ?? visit.Kind), reason));
        BusinessOf(visit).Book.Add(new GuestRecord(world.GameHours, name, KindName(visit), outcome, 0, visit.Quality, reason));
        if (fight) WastelandLink.Tell(world, data, CounterAt(world, visit), WastelandMoments.Fight(name, KindName(visit)));
        Leave(world, slot, visit);
    }

    /// <summary>
    /// A customer finds <paramref name="missing"/> pieces it took off gone (<see cref="MissingGear"/>): blaming bandits, it goes on to pay for the
    /// visit as usual (false); accusing the player (the visit's quality 0, relation lost) or attacking, it leaves without paying (true). A
    /// resident, the player's own, accuses instead of attacking and costs no relation.
    /// </summary>
    bool Robbed(World world, int slot, Visit visit, int missing)
    {
        var who = world.Characters.IdOf(slot);
        var kind = CustomerTypes.Find(visit.Kind);
        bool resident = kind is null || kind.Key == Residents.Kind;
        var reaction = MissingGear.Roll(world, who, purpose);
        if (resident && reaction == GearReaction.Hostile) reaction = GearReaction.Accuse;

        MissingGear.Say(world, who, reaction, purpose);
        string pieces = missing == 1 ? ModText.Get("a piece of its clothes") : ModText.Format("{1} pieces of its clothes", missing);
        string name = world.Characters.NameOf(who);
        if (reaction == GearReaction.Bandits)
        {
            Note(world, visit, ModText.Format("{1} ({2}) found {3} missing and blamed bandits.", name, ModText.Get(KindName(visit)), pieces));
            return false;
        }

        if (reaction == GearReaction.Accuse) visit.Quality = 0;
        if (reaction == GearReaction.Accuse && !resident) Complaints.Accuse(world, slot, OwnerOf(visit), BathhouseSettings.Current);
        if (reaction == GearReaction.Hostile) Complaints.Attack(world, slot, OwnerOf(visit));

        string why = reaction == GearReaction.Accuse
            ? ModText.Format("{1} went missing, accused you of theft", pieces)
            : ModText.Format("{1} went missing, attacked", pieces);
        Note(world, visit, ModText.Format("{1} ({2}) left without paying: {3}.", name, ModText.Get(KindName(visit)), why));
        BusinessOf(visit).Book.Add(new GuestRecord(world.GameHours, name, KindName(visit), GuestOutcome.Complained, 0, visit.Quality, why));
        Leave(world, slot, visit);
        return true;
    }

    /// <summary>
    /// The most a customer is asked to cover before taking tea: the tea and the cheapest bath after it.
    /// </summary>
    static long TeaBill(Pricing prices) => prices.Price(Service.Tea, TubKind.Small) + prices.Visit(TubKind.Small).Price;

    /// <summary>
    /// The most a massage can cost: its hourly price for the whole <see cref="Massage.Hours"/> (an attendant's pay factor is at most 1).
    /// </summary>
    static long MassageBill(Pricing prices) => (long)Math.Ceiling(prices.Price(Service.Massage, TubKind.Small) * Massage.Hours);

    /// <summary>
    /// A Fiefdom resident a player sent to soak pays the tub's price, at the tub owner's prices, from its household's purse into the owner's
    /// money (<see cref="Residents.ChargeSoak"/>), and the owner's board lists it.
    /// </summary>
    public void ChargeResident(World world, int slot, Soak soak)
    {
        if (world.Buildings.Find(soak.Tub) is not { } tub) return;

        var business = Of(tub.Owner);
        long paid = Residents.ChargeSoak(world, slot, tub, business.Prices);
        if (paid <= 0) return;

        string name = world.Characters.NameOf(world.Characters.IdOf(slot));
        string kind = CustomerTypes.Find(Residents.Kind)?.Name ?? Residents.Kind;
        Note(world, tub.Owner, ModText.Format("{1} ({2}) paid {3} cats for a soak.", name, ModText.Get(kind), paid));
        business.Book.Add(new GuestRecord(world.GameHours, name, kind, GuestOutcome.Paid, paid, float.NaN, ModText.Get("sent to soak")));
    }

    /// <summary>
    /// The customer leaves without a visit: the price was too high for it.
    /// </summary>
    void TurnedAway(World world, int slot, Visit visit, long price)
    {
        var who = world.Characters.IdOf(slot);
        Barks.Say(world, who, visit.Kind, BarkEvent.Pricey, purpose);

        // One that still owes for tea pays for it.
        if (visit.Owed > 0 && CustomerTypes.Find(visit.Kind) is { } kind)
        {
            Pay(world, slot, visit, kind, ModText.Format("tea, then would not pay {1} cats for the bath", price));
            return;
        }

        string name = world.Characters.NameOf(who);
        Note(world, visit, ModText.Format("{1} ({2}) would not pay {3} cats.", name, ModText.Get(KindName(visit)), price));
        BusinessOf(visit).Book.Add(new GuestRecord(world.GameHours, name, KindName(visit), GuestOutcome.TurnedAway, 0, float.NaN, ModText.Format("would not pay {1} cats", price)));
        Leave(world, slot, visit);
    }

    /// <summary>
    /// Where the counter of <paramref name="visit"/>'s group stands; null when the group or the counter is gone.
    /// </summary>
    Vector3? CounterAt(World world, Visit visit) =>
        _groups.GetValueOrDefault(visit.Group) is { } group ? world.Buildings.Find(group.Counter)?.Position : null;

    /// <summary>
    /// A payment or complaint of a visit: noted by the business its group came to and posted to that faction.
    /// </summary>
    void Note(World world, Visit visit, string text) => Note(world, OwnerOf(visit), text);

    /// <summary>
    /// A payment or complaint: the latest one of <paramref name="faction"/>'s business, at the top of its recent ones, and a message to that
    /// faction.
    /// </summary>
    void Note(World world, int faction, string text)
    {
        Of(faction).Note(text);
        Played.Post(world, faction, text);
    }

    /// <summary>
    /// The visit ends without a soak, written down as a failed arrival.
    /// </summary>
    void Fail(World world, int slot, Visit visit, string why)
    {
        string name = world.Characters.NameOf(world.Characters.IdOf(slot));
        BusinessOf(visit).Book.Add(new GuestRecord(world.GameHours, name, KindName(visit), GuestOutcome.Failed, 0, float.NaN, ModText.Get(why)));
        Leave(world, slot, visit);
    }

    /// <summary>
    /// Whether the customer is dead or down.
    /// </summary>
    static bool Hurt(World world, int slot) =>
        !world.Characters.Next[slot].Alive || world.Characters.Cold(slot) is not { Medical.Incapacitated: false };

    /// <summary>
    /// The name of a visit's kind.
    /// </summary>
    static string KindName(Visit visit) => CustomerTypes.Find(visit.Kind)?.Name ?? visit.Kind;

    /// <summary>
    /// The visit ends; the customer goes when its group does.
    /// </summary>
    void Leave(World world, int slot, Visit visit)
    {
        visit.Phase = VisitPhase.Done;
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
    }

    #endregion

    #region Tea

    /// <summary>
    /// Game hours a customer sits at a tea table drinking.
    /// </summary>
    public const double TeaHours = 0.5;

    /// <summary>
    /// Game hours a customer tries to get to its tea table before going without.
    /// </summary>
    public const double TeaMostWait = 1;

    /// <summary>
    /// Game hours a seated customer waits for its Tea Set before the visit counts as late tea (<see cref="Quality.LateTeaWeight"/>).
    /// </summary>
    public const double TeaServeWait = 2;

    /// <summary>
    /// Game hours a seated customer waits for its Tea Set at most; then it goes on to the bath without tea.
    /// </summary>
    public const double TeaGiveUp = 4;

    /// <summary>
    /// How far from the counter (world units, flat) a tea table may stand to be offered.
    /// </summary>
    public const float TeaReach = 3000;

    /// <summary>
    /// The chance a customer breaks the tea set it drank from.
    /// </summary>
    public const double BreakChance = 0.15;

    /// <summary>
    /// What a customer who had a good soak (quality <see cref="Quality.FullPay"/> or better) pays for a tea set it broke: the Teaware's worth.
    /// </summary>
    public const long BrokenSetPrice = 37;

    /// <summary>
    /// The roll's counter salt for a broken tea set.
    /// </summary>
    const ulong BreakSalt = 0xB2EA;

    /// <summary>
    /// Walks a customer come for tea to the door of its tea table's building, or stands it there once it has arrived (the visit goal's start).
    /// </summary>
    bool ToDoor(World world, int slot, Visit visit)
    {
        if (_groups.GetValueOrDefault(visit.Group) is not { } group || TeaTableOf(world, group) is not { } table) return false;

        var spot = TeaVisits.WaitSpot(world, table);
        if (Soaks.Flat(world.Characters.Next[slot].Position, spot) <= Reach)
            return TaskStart.Become(world, slot, CharacterTask.Idle, Row, TaskSource.Goal) == StartResult.Started;

        return TaskStart.Walk(world, slot, spot, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;
    }

    /// <summary>
    /// A customer come for tea: takes a seat with a Tea Set as soon as one is free near its tea table, at the price it takes; waits at the door
    /// while none is, up to <see cref="MostWait"/> there; goes without when no tea table is open.
    /// </summary>
    void AwaitSeat(World world, int slot, Visit visit, double hours)
    {
        if (_groups.GetValueOrDefault(visit.Group) is not { } group || TeaTableOf(world, group) is not { } near)
        {
            SkipTea(world, slot, visit, ModText.Mark("found no open tea table"));
            return;
        }

        if (FreeTable(world, near) is { } table)
        {
            TakeSeat(world, slot, visit, table);
            return;
        }

        ref readonly var hot = ref world.Characters.Next[slot];
        if (hot.Task == (byte)CharacterTask.GoTo || Soaks.Flat(hot.Position, TeaVisits.WaitSpot(world, near)) > Reach) return;

        visit.TeaWait += hours;
        if (visit.TeaWait > MostWait) SkipTea(world, slot, visit, ModText.Mark("waited too long for tea"), unhappy: true);
    }

    /// <summary>
    /// Sends the customer to a free seat with a Tea Set when it takes the tea price (and a resident can cover it); else it goes without.
    /// </summary>
    void TakeSeat(World world, int slot, Visit visit, BuildSite table)
    {
        var prices = BusinessOf(visit).Prices;
        long bill = visit.Plan == VisitPlan.Tea ? prices.Price(Service.Tea, TubKind.Small) : TeaBill(prices);
        bool takes = Accepts(world, slot, visit, prices.Percent(Service.Tea) / 100.0, TeaSalt);
        if (!takes || !Residents.Covers(world, slot, visit.Kind, visit.Owed + bill))
        {
            SkipTea(world, slot, visit, ModText.Mark("would not pay for tea"), pricey: true);
            return;
        }

        OfferTea(visit, table);

        // The goal stands it at the door: end it, so the next start walks it to the table.
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
    }

    /// <summary>
    /// The customer goes without tea: one come for a bath too walks on to the counter; one come for tea only leaves (a failed visit, or a
    /// complaint when it waited too long, or turned away by the price).
    /// </summary>
    void SkipTea(World world, int slot, Visit visit, string why, bool unhappy = false, bool pricey = false)
    {
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
        if (visit.Plan.HasBath())
        {
            visit.ArrivedAt = double.NaN;
            visit.Phase = VisitPhase.Arriving;
            return;
        }

        if (pricey) TurnedAway(world, slot, visit, BusinessOf(visit).Prices.Price(Service.Tea, TubKind.Small));
        else if (unhappy) Unhappy(world, slot, visit, why, GuestOutcome.Failed);
        else Fail(world, slot, visit, why);
    }

    /// <summary>
    /// Seats a customer at a tea table with a free seat and a Tea Set for it (<see cref="TeaTables.Takes"/>).
    /// </summary>
    void OfferTea(Visit visit, BuildSite table)
    {
        visit.Table = table.Id;
        visit.Seat = TeaTables.FreeSeat(AtTable(table.Id).Select(v => v.Seat)) ?? 0;
        visit.Sitting = false;
        visit.Drunk = 0;
        visit.TeaWait = 0;
        visit.ServeWait = 0;
        visit.Phase = VisitPhase.Tea;
    }

    /// <summary>
    /// The nearest open tea table of the player's within <see cref="TeaReach"/> of a site (the group's table; tea houses often stand apart from
    /// the baths) with a free seat and a Tea Set for one more customer; null for none.
    /// </summary>
    BuildSite? FreeTable(World world, BuildSite counter) =>
        world.Buildings.All
            .Where(t => t.Record == Ids.TeaTable && t.Complete && !t.Destroyed && t.Owner == counter.Owner && IsOpen(t.Id))
            .Where(t => Soaks.Flat(t.Position, counter.Position) <= TeaReach)
            .Where(t => TeaTables.Takes(AtTable(t.Id).Count(), TeaSets(world, t)))
            .OrderBy(t => Soaks.Flat(t.Position, counter.Position))
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>
    /// The visits holding a seat at a tea table.
    /// </summary>
    IEnumerable<Visit> AtTable(string table) => _visits.Values.Where(v => v.Phase == VisitPhase.Tea && v.Table == table);

    /// <summary>
    /// Whether one of the player's people holds the Tea server job at the table, so a Tea Set comes to it.
    /// </summary>
    static bool Served(World world, BuildSite table) => StaffRoles.StaffsPiece(world, table.Id, StaffRole.Tea);

    /// <summary>
    /// Walks the customer to its seat at the tea table, or sits it down there when it has arrived and a Tea Set is on the table (the visit goal's
    /// start); true when it sits.
    /// </summary>
    bool ToTable(World world, int slot, Visit visit)
    {
        if (TableOf(world, visit) is not { } table) return false;

        var seat = TeaTables.SeatAt(table, visit.Seat);
        if (Soaks.Flat(world.Characters.Next[slot].Position, seat) <= Reach) return HasTea(world, table) && SitAtTable(world, slot, visit, table);

        return TaskStart.Walk(world, slot, seat, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;
    }

    /// <summary>
    /// A customer on its tea: sits down on arrival, drinking once there is a Tea Set; done drinking, it owes the tea and goes on. One that cannot get
    /// to the table in time, or whose table is gone or closed, goes on without; one that finds no Tea Set on the way goes back to wait at the door;
    /// a seated one whose set is gone waits for the Tea server, without one it goes on.
    /// </summary>
    void Drinking(World world, int slot, Visit visit, double hours)
    {
        if (TableOf(world, visit) is not { } table || !IsOpen(table.Id))
        {
            AfterTea(world, slot, visit, ModText.Mark("its tea table was gone"));
            return;
        }

        bool tea = HasTea(world, table);
        if (!tea && !visit.Sitting)
        {
            BackToDoor(world, slot, visit);
            return;
        }

        if (!tea && !Served(world, table))
        {
            AfterTea(world, slot, visit, ModText.Mark("nobody serves tea"));
            return;
        }

        if (!visit.Sitting)
        {
            ApproachTable(world, slot, visit, table, hours);
            return;
        }

        if (world.Characters.Next[slot].Task != (byte)CharacterTask.Rest) SitAtTable(world, slot, visit, table);
        if (!tea)
        {
            AwaitTea(world, slot, visit, hours);
            return;
        }

        visit.Drunk += hours;
        if (visit.Drunk >= TeaHours) Serve(world, slot, visit, table);
    }

    /// <summary>
    /// A customer walking to its seat finds the table's Tea Sets gone: it goes back to wait at the door.
    /// </summary>
    void BackToDoor(World world, int slot, Visit visit)
    {
        visit.Table = null;
        visit.Phase = VisitPhase.TeaWaiting;
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
    }

    /// <summary>
    /// A seated customer without a Tea Set waits: past <see cref="TeaServeWait"/> the visit is late tea (once), past <see cref="TeaGiveUp"/> it goes
    /// on to the bath without.
    /// </summary>
    void AwaitTea(World world, int slot, Visit visit, double hours)
    {
        visit.ServeWait += hours;
        if (visit.ServeWait > TeaServeWait && !visit.LateTea)
        {
            visit.LateTea = true;
            Note(world, visit, ModText.Format("{1} has waited over {2} hours for tea.", world.Characters.NameOf(world.Characters.IdOf(slot)), TeaServeWait.ToString("0")));
        }

        if (visit.ServeWait > TeaGiveUp) AfterTea(world, slot, visit, ModText.Mark("no tea came"));
    }

    /// <summary>
    /// A customer not sitting yet: sits at the table once it stands at its seat; gives up the tea after <see cref="TeaMostWait"/> not walking
    /// there (a tea house may stand far from the counter, so the walk does not count).
    /// </summary>
    void ApproachTable(World world, int slot, Visit visit, BuildSite table, double hours)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        if (hot.Task == (byte)CharacterTask.GoTo) return;
        if (Soaks.Flat(hot.Position, TeaTables.SeatAt(table, visit.Seat)) <= Reach && SitAtTable(world, slot, visit, table)) return;

        visit.TeaWait += hours;
        if (visit.TeaWait > TeaMostWait) AfterTea(world, slot, visit, ModText.Mark("could not get to the tea table"));
    }

    /// <summary>
    /// Sits the customer on the floor at its seat, facing the table, resting on the visit goal's row; true when it sits.
    /// </summary>
    bool SitAtTable(World world, int slot, Visit visit, BuildSite table)
    {
        var at = TeaTables.SeatAt(table, visit.Seat);
        ref var hot = ref world.Characters.Next[slot];
        hot.Position = new Vector3(at.X, world.Walkability.GroundHeight(at.X, at.Z, at.Y), at.Z);
        hot.Yaw = MathF.Atan2(table.Position.X - at.X, table.Position.Z - at.Z);

        var rest = new TaskRequest(CharacterTask.Rest, Row, TaskSource.Goal);
        visit.Sitting = TaskStart.Start(world, slot, rest) == StartResult.Started;
        return visit.Sitting;
    }

    /// <summary>
    /// The tea is drunk: the tea's price is owed and the table's Tea Set becomes a Used Tea Set on it, unless the customer breaks it
    /// (<see cref="Broke"/>).
    /// </summary>
    void Serve(World world, int slot, Visit visit, BuildSite table)
    {
        if (Goods.StoreOf(world, table) is { } store && Goods.Take(store, Ids.TeaSet))
        {
            visit.Owed += BusinessOf(visit).Prices.Price(Service.Tea, TubKind.Small);
            if (!Broke(world, slot, visit) && Goods.Make(world, Ids.UsedTeaSet) is { } used) store.Add(used);
        }

        AfterTea(world, slot, visit, "tea");
    }

    /// <summary>
    /// Whether the customer broke its tea set (<see cref="BreakChance"/>, by the world's random numbers): the player is told, and one that has not bathed
    /// yet or had a good soak offers to pay for it (<see cref="BrokenSetPrice"/>, added to what it owes).
    /// </summary>
    bool Broke(World world, int slot, Visit visit)
    {
        var who = world.Characters.IdOf(slot);
        double roll = Rng.Float(Rng.Hash(world.Seed, Rng.Key(who), purpose, BreakSalt ^ (ulong)world.Tick));
        if (roll >= BreakChance) return false;

        string name = world.Characters.NameOf(who);
        bool pays = float.IsNaN(visit.Quality) || visit.Quality >= Quality.FullPay;
        if (pays) visit.Owed += BrokenSetPrice;
        Note(world, visit, pays
            ? ModText.Format("{1} broke a tea set and offered to pay {2} cats for it.", name, BrokenSetPrice)
            : ModText.Format("{1} broke a tea set.", name));
        return true;
    }

    /// <summary>
    /// The tea is over, drunk or not: the customer gets up and pays for what it had at the table, a transaction of its own. One come for a bath
    /// too goes on to the counter to check in; one come for tea only leaves (a failed visit when it had none). A visit saved after its bath (from
    /// before tea came first) takes a massage, else pays and leaves.
    /// </summary>
    void AfterTea(World world, int slot, Visit visit, string why)
    {
        if (visit.Sitting) TaskStart.Stand(world.Characters, slot);
        visit.Sitting = false;
        visit.Table = null;
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);

        var kind = CustomerTypes.Find(visit.Kind);
        if (!float.IsNaN(visit.Quality))
        {
            var building = world.Buildings.Find(_groups.GetValueOrDefault(visit.Group)?.Counter ?? "")?.Parent;
            if (OfferMassage(world, slot, visit, building)) return;
            if (kind is null) Leave(world, slot, visit);
            else Pay(world, slot, visit, kind, why);
            return;
        }

        if (kind is not null && visit.Owed > 0) PayTea(world, slot, visit, kind);
        if (visit.Plan.HasBath())
        {
            visit.ArrivedAt = double.NaN;
            visit.Phase = VisitPhase.Arriving;
            return;
        }

        if (why == "tea") Barks.Say(world, world.Characters.IdOf(slot), visit.Kind, BarkEvent.Happy, purpose);
        if (why == "tea") Leave(world, slot, visit);
        else Fail(world, slot, visit, why);
    }

    /// <summary>
    /// The customer pays what it owes for the tea (and a broken set), and the board lists it as a visit of its own.
    /// </summary>
    void PayTea(World world, int slot, Visit visit, CustomerType kind)
    {
        if (kind.Key == Residents.Kind) visit.Owed = Residents.Take(world, slot, visit.Owed);
        Played.Pay(world, OwnerOf(visit), visit.Owed);

        string name = world.Characters.NameOf(world.Characters.IdOf(slot));
        Note(world, visit, ModText.Format("{1} ({2}) paid {3} cats for tea.", name, ModText.Get(kind.Name), visit.Owed));
        BusinessOf(visit).Book.Add(new GuestRecord(world.GameHours, name, kind.Name, GuestOutcome.Paid, visit.Owed, float.NaN, ModText.Get("tea")));
        visit.Owed = 0;
    }

    /// <summary>
    /// The visit's tea table while it stands finished; null once it is gone.
    /// </summary>
    static BuildSite? TableOf(World world, Visit visit) =>
        visit.Table is not null && world.Buildings.Find(visit.Table) is { Complete: true, Destroyed: false } site ? site : null;

    /// <summary>
    /// Whether a tea table holds a Tea Set.
    /// </summary>
    static bool HasTea(World world, BuildSite table) => TeaSets(world, table) > 0;

    /// <summary>
    /// The Tea Sets on a tea table.
    /// </summary>
    static int TeaSets(World world, BuildSite table) => Goods.Count(Goods.StoreOf(world, table), Ids.TeaSet);

    #endregion

    #region Massage

    /// <summary>
    /// Offers a soaked customer a massage: a free bed with a station in the building and a price it takes send it to the bed. False for none.
    /// </summary>
    bool OfferMassage(World world, int slot, Visit visit, string? building)
    {
        if (Massage.FreeBed(world, building, _visits.Values, IsOpen) is not { } bed) return false;
        var prices = BusinessOf(visit).Prices;
        if (!Accepts(world, slot, visit, prices.Percent(Service.Massage) / 100.0, MassageSalt)) return false;
        if (!Residents.Covers(world, slot, visit.Kind, visit.Owed + MassageBill(prices))) return false;

        visit.Bed = bed.Id;
        visit.Phase = VisitPhase.Massage;
        return true;
    }

    /// <summary>
    /// Walks the customer to its bed, or lies it down when it is there (the visit goal's start); true when it lies there already.
    /// </summary>
    bool ToBed(World world, int slot, Visit visit)
    {
        if (BedOf(world, visit) is not { } bed) return false;
        if (visit.Lying) return true;
        if (Soaks.Flat(world.Characters.Next[slot].Position, bed.Site.Position) <= BedReach) return LieDown(world, slot, visit, bed.Fixture);

        return TaskStart.Walk(world, slot, bed.Site.Position, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;
    }

    /// <summary>
    /// A customer on the massage: lies down on arrival; massaged while someone works the station, else waiting; paid once the massage is done, and
    /// leaving after waiting too long or when it got up.
    /// </summary>
    void Massaging(World world, int slot, Visit visit, double hours)
    {
        if (BedOf(world, visit) is not { } bed)
        {
            Settle(world, slot, visit, "its massage bed is gone");
            return;
        }

        if (!visit.Lying)
        {
            Approach(world, slot, visit, bed, hours);
            return;
        }

        if (world.Characters.Cold(slot) is not { InSomething: HeldState.Bed })
        {
            Settle(world, slot, visit, "it got up from the massage bed");
            return;
        }

        Rub(world, visit, bed.Site, hours);
        if (visit.Massaged >= Massage.Hours) Settle(world, slot, visit, $"massage {visit.Massaged:0.0} h");
        else if (visit.BedWait > Massage.MostWait) Settle(world, slot, visit, "nobody came to the massage station");
    }

    /// <summary>
    /// A customer not lying yet: lies down at the bed when it is there and free; waits there meanwhile.
    /// </summary>
    void Approach(World world, int slot, Visit visit, (BuildSite Site, Fixture Fixture) bed, double hours)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        if (Soaks.Flat(hot.Position, bed.Site.Position) > BedReach || hot.Task == (byte)CharacterTask.GoTo) return;
        if (LieDown(world, slot, visit, bed.Fixture)) return;

        visit.BedWait += hours;
        if (visit.BedWait > Massage.MostWait) Settle(world, slot, visit, "its massage bed was taken");
    }

    /// <summary>
    /// Lies the customer on the bed; false when the bed would not take it.
    /// </summary>
    bool LieDown(World world, int slot, Visit visit, Fixture bed)
    {
        visit.Lying = world.Fixtures.EnterBed(world, world.Characters.IdOf(slot), bed);
        return visit.Lying;
    }

    /// <summary>
    /// An hour of massage pays the massage price times the attendant's pay factor (Dexterity, robe) and trains the attendant; time with nobody
    /// at the station, or no towel in it, is waiting.
    /// </summary>
    void Rub(World world, Visit visit, BuildSite bed, double hours)
    {
        var station = Massage.Station(world, bed);
        var attendant = station is not null && Massage.TowelsIn(world, station) > 0 ? Massage.Attendant(world, station) : null;
        visit.Attendant = attendant is { } who ? world.Characters.IdOf(who.Slot) : CharacterId.None;
        if (attendant is not { } at)
        {
            visit.BedWait += hours;
            return;
        }

        visit.Massaged += hours;
        visit.MassagePay += BusinessOf(visit).Prices.Price(Service.Massage, TubKind.Small) * hours * at.Pay;
        Massage.Train(world, at.Slot, hours);
    }

    /// <summary>
    /// The massage is over: one that was worked at all uses a towel from the station; the customer gets up and pays for the soak, the tea and the
    /// massage so far.
    /// </summary>
    void Settle(World world, int slot, Visit visit, string why)
    {
        var station = BedOf(world, visit) is { } bed ? Massage.Station(world, bed.Site) : null;
        if (visit.Massaged > 0 && station is not null) Massage.UseTowel(world, slot, station);
        if (visit.Massaged >= Massage.Hours) Soothing.Massage(world, world.Characters.IdOf(slot));

        if (visit.Lying) world.Fixtures.LeaveBed(world, world.Characters.IdOf(slot));
        visit.Lying = false;
        visit.Attendant = CharacterId.None;
        visit.Owed += (long)Math.Round(visit.MassagePay);
        if (ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);

        var kind = CustomerTypes.Find(visit.Kind);
        if (kind is null) Leave(world, slot, visit);
        else Pay(world, slot, visit, kind, why);
    }

    /// <summary>
    /// The visit's massage bed and its fixture while both stand; null once either is gone.
    /// </summary>
    static (BuildSite Site, Fixture Fixture)? BedOf(World world, Visit visit)
    {
        if (visit.Bed is null || world.Buildings.Find(visit.Bed) is not { Destroyed: false } site) return null;

        return Massage.BedOf(world, site) is { } fixture ? (site, fixture) : null;
    }

    #endregion

    #region Views

    /// <summary>
    /// What a counter's check-in waits for, by <see cref="CheckIn"/>'s order: a clerk, then a warm tub with a free seat in its building; null when
    /// a customer at it would check in now.
    /// </summary>
    public CheckInNeed? Waiting(World world, BuildSite counter, IReadOnlyList<Tub> tubs)
    {
        if (!Staffed(world, counter)) return CheckInNeed.Clerk;

        if (FreeTub(world, counter, tubs) is not null) return null;

        return WarmSeats(counter, tubs).Any() ? CheckInNeed.Scrub : CheckInNeed.WarmTub;
    }

    /// <summary>
    /// The debug row's lines: each group and each visit.
    /// </summary>
    public void Describe(World world, StringBuilder text)
    {
        foreach (var (faction, business) in _businesses)
        {
            text.AppendLine($"Customers of faction {faction}: {(business.Open ? "open" : "closed")}, next group at hour {business.NextGroupAt:0.0}, "
                + "prices " + string.Join("/", Enum.GetValues<Service>().Select(business.Prices.Percent)) + "%");
        }

        foreach (var group in _groups.Values)
            text.AppendLine($"{group.Tag}: {group.Kind} to {group.Counter} of faction {group.Owner}, {(group.Enlisted ? "arrived" : "on the way")}");

        foreach (var visit in _visits.Values)
        {
            string name = world.Characters.NameOf(world.LastingIds.Find(visit.Customer));
            text.AppendLine($"{name}: {visit.Phase}, waited {visit.Waited:0.0} h, price {visit.Price}, owes {visit.Owed}"
                + $"{(visit.DirtyTub ? ", dirty tub" : "")}{(visit.Bed is null ? "" : $", massaged {visit.Massaged:0.0} h")}"
                + $"{(visit.Table is null ? "" : $", tea at {visit.Table}, served after {visit.ServeWait:0.0} h")}{(visit.LateTea ? ", late tea" : "")}");
        }
    }

    #endregion
}
