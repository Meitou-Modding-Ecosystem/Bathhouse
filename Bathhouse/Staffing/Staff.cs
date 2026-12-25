using System.Collections.Frozen;
using System.Numerics;
using Bathhouse.Bathing;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace Bathhouse.Staffing;

/// <summary>
/// One stop of an errand: where to go, how long to work there, what is done at the end (false: the errand is called off) and the caption of the
/// work bar shown while working there (null: none, as for the short handling stops). With <see cref="WorkAt"/>, the worker steps from
/// <see cref="Point"/> to that spot for the work and back out to <see cref="Point"/> after it, as a bather steps into a tub (a tub scrubber works
/// inside the tub). With <see cref="Face"/>, the worker looks at that spot while working there (a clerk at its counter).
/// </summary>
public sealed record Leg(Vector3 Point, double Hours, Func<World, int, bool> Done, Vector3? WorkAt = null, string? Bar = null, Vector3? Face = null);

/// <summary>
/// A staff member's errand: the job it serves (its index in the job list, its role and its piece), its stops left, and when the work at the current
/// stop ends (NaN while walking). Not saved: tasks are not, so a loaded staff member plans its job again.
/// </summary>
public sealed class Errand(StaffRole role, int job, string site, Queue<Leg> legs)
{
    /// <summary>
    /// The role.
    /// </summary>
    public StaffRole Role { get; } = role;

    /// <summary>
    /// The job's index in the character's job list, kept in step with the list as the player reorders or shortens it (<see cref="Staff"/>).
    /// </summary>
    public int Job { get; set; } = job;

    /// <summary>
    /// The site of the piece the job is at.
    /// </summary>
    public string Site { get; } = site;

    /// <summary>
    /// The stops left, the current one first.
    /// </summary>
    public Queue<Leg> Legs { get; } = legs;

    /// <summary>
    /// The game hour the work at the current stop ends; NaN while walking.
    /// </summary>
    public double WorkUntil { get; set; } = double.NaN;

    /// <summary>
    /// The tick the work at the current stop started; meaningless while walking.
    /// </summary>
    public long WorkSince { get; set; }
}

/// <summary>
/// The staff jobs' contributor (docs/bathhouse.md "Staff"): for each listed bathhouse job the chooser asks whether there is work, plans it as an
/// errand of walks and timed work (<see cref="Plans"/>) and starts it on the job's row; the system's serial check walks each errand on.
/// </summary>
public sealed class Staff(Plans plans) : IJobSource
{
    /// <summary>
    /// How near (ground plane) to a stop counts as there.
    /// </summary>
    public const float Reach = 25;

    /// <summary>
    /// Each staff member's errand.
    /// </summary>
    readonly Dictionary<CharacterId, Errand> _errands = [];

    /// <summary>
    /// The tub scrubbers at work and the tick each started, published after each serial step for <see cref="ScrubbingSince"/> (read from the
    /// animation's parallel step).
    /// </summary>
    volatile FrozenDictionary<CharacterId, long> _scrubbers = FrozenDictionary<CharacterId, long>.Empty;

    /// <summary>
    /// The errands under way, for the debug row.
    /// </summary>
    public int Busy => _errands.Count;

    /// <summary>
    /// The tick a tub scrubber started scrubbing, as of the last serial step; null when it is not scrubbing. Its floor scrub clip runs from then.
    /// </summary>
    public long? ScrubbingSince(CharacterId id) => _scrubbers.TryGetValue(id, out long tick) ? tick : null;

    /// <summary>
    /// How far a tub scrubber has scrubbed <paramref name="tub"/>, 0 to 1, as of now; null while nobody is scrubbing it.
    /// </summary>
    public double? ScrubProgress(World world, string tub)
    {
        foreach (var (who, errand) in _errands)
        {
            if (errand.Role != StaffRole.Scrubber || errand.Site != tub || double.IsNaN(errand.WorkUntil)) continue;
            if (errand.Legs.Peek() is not { Hours: > 0 } leg || !world.Characters.TryResolveNext(who, out _)) continue;

            return Math.Clamp(1 - (errand.WorkUntil - world.GameHours) / leg.Hours, 0, 1);
        }

        return null;
    }

    #region Chooser

    /// <summary>
    /// Runs while the character works this job's errand; else whether its job has work now.
    /// </summary>
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (JobAt(world, slot, k) is not { } job || StaffRoles.RoleOf(job.Type) is not { } role) return DecisionCheck.No(null);
        if (_errands.TryGetValue(world.Characters.IdOf(slot), out var errand) && JobOf(world, slot, errand) == k) return DecisionCheck.Runs;

        return Plan(world, slot, role, job.Site) is not null ? DecisionCheck.Run : DecisionCheck.No(null);
    }

    /// <summary>
    /// Plans the job's errand and starts its first stop; an errand under way for it goes on at its current stop.
    /// </summary>
    public void Start(World world, int slot, int k)
    {
        if (_errands.TryGetValue(world.Characters.IdOf(slot), out var current) && JobOf(world, slot, current) == k)
        {
            current.Job = k;
            Resume(world, slot, current);
            return;
        }

        if (JobAt(world, slot, k) is not { } job || StaffRoles.RoleOf(job.Type) is not { } role) return;
        if (Plan(world, slot, role, job.Site) is not { Count: > 0 } legs) return;

        var errand = new Errand(role, k, job.Site!, legs);
        _errands[world.Characters.IdOf(slot)] = errand;
        Walk(world, slot, errand);
    }

    /// <summary>
    /// The job can no longer run: its errand ends.
    /// </summary>
    public void Stop(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (!_errands.TryGetValue(who, out var errand) || JobOf(world, slot, errand) != k) return;

        _errands.Remove(who);
        StepOut(world, slot, errand);
        TaskStart.Stand(world.Characters, slot);
    }

    /// <summary>
    /// The errand of a role's job at a piece (<see cref="Plans.Plan"/>); null for nothing to do, as for a clerk whose counter has another at work.
    /// </summary>
    Queue<Leg>? Plan(World world, int slot, StaffRole role, string? site) =>
        role == StaffRole.Clerk && HasOtherClerk(world, world.Characters.IdOf(slot), site) ? null : plans.Plan(world, slot, role, site);

    #endregion

    #region Counter shifts

    /// <summary>
    /// Ticks a counter stays its clerk's between two errands (one game second), so another holder of the job does not step in while the clerk picks
    /// up its next.
    /// </summary>
    public const long HoldTicks = 30;

    /// <summary>
    /// The clerk who last finished an errand at each counter, and the tick it did. Not saved, as errands are not.
    /// </summary>
    readonly Dictionary<string, (CharacterId Who, long EndedAt)> _shifts = [];

    /// <summary>
    /// Whether somebody other than <paramref name="who"/> clerks at a counter: one clerk works each counter, and the other holders of its job go on
    /// to their next jobs until that clerk leaves (an order, a job above it in its list).
    /// </summary>
    bool HasOtherClerk(World world, CharacterId who, string? counter)
    {
        if (counter is null) return false;
        if (_errands.Any(e => e.Key != who && e.Value.Role == StaffRole.Clerk && e.Value.Site == counter)) return true;

        return _shifts.TryGetValue(counter, out var last) && last.Who != who && world.Tick - last.EndedAt < HoldTicks;
    }

    #endregion

    #region Stepping

    /// <summary>
    /// The serial step: each errand whose character left its row (an order, a fight) is dropped; an arrived one starts working; finished work
    /// moves on to the next stop.
    /// </summary>
    public void Step(World world)
    {
        foreach (var (who, errand) in _errands.ToList())
        {
            if (!world.Characters.TryResolveNext(who, out int slot)) _errands.Remove(who);
            else if (!OnRow(world, slot, StaffRoles.TypeOf(errand.Role)) || JobOf(world, slot, errand) < 0) Drop(world, slot, who, errand);
            else
            {
                errand.Job = JobOf(world, slot, errand);
                StepOne(world, slot, who, errand);
            }
        }

        PublishScrubbers();
    }

    /// <summary>
    /// The work bars of the player's staff working a stop that has one (<see cref="Leg.Bar"/>, <see cref="WorkBars"/>): filled with the time
    /// worked there over the stop's hours.
    /// </summary>
    public IEnumerable<(CharacterId Who, TaskBar Bar)> Bars(World world)
    {
        foreach (var (who, errand) in _errands)
        {
            if (double.IsNaN(errand.WorkUntil) || errand.Legs.Peek() is not { Bar: { } caption, Hours: > 0 } leg) continue;
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: true }) continue;

            double done = 1 - (errand.WorkUntil - world.GameHours) / leg.Hours;
            yield return (who, WorkBars.Bar(caption, done));
        }
    }

    /// <summary>
    /// Drops an errand whose character left its row (an order, a fight); one working inside a piece steps back out first.
    /// </summary>
    void Drop(World world, int slot, CharacterId who, Errand errand)
    {
        _errands.Remove(who);
        StepOut(world, slot, errand);
    }

    /// <summary>
    /// Steps a worker working at its stop's <see cref="Leg.WorkAt"/> back out to the stop's point; nothing for one walking or working at the point.
    /// </summary>
    static void StepOut(World world, int slot, Errand errand)
    {
        if (double.IsNaN(errand.WorkUntil) || errand.Legs.Peek().WorkAt is null) return;

        Soaks.Place(world, slot, errand.Legs.Peek().Point);
    }

    /// <summary>
    /// Steps an arrived worker from the stop's point to its <see cref="Leg.WorkAt"/>; nothing for a stop worked at its point.
    /// </summary>
    static void StepIn(World world, int slot, Leg leg)
    {
        if (leg.WorkAt is { } inside) Soaks.Place(world, slot, inside);
    }

    /// <summary>
    /// Turns a standing worker to look at a spot.
    /// </summary>
    static void Turn(World world, int slot, Vector3 at)
    {
        ref var hot = ref world.Characters.Next[slot];
        hot.Yaw = MathF.Atan2(at.X - hot.Position.X, at.Z - hot.Position.Z);
    }

    /// <summary>
    /// Publishes the tub scrubbers at work for <see cref="ScrubbingSince"/>.
    /// </summary>
    void PublishScrubbers() =>
        _scrubbers = _errands
            .Where(e => e.Value.Role == StaffRole.Scrubber && !double.IsNaN(e.Value.WorkUntil))
            .ToFrozenDictionary(e => e.Key, e => e.Value.WorkSince);

    /// <summary>
    /// One errand: start the work on arrival, end it when its time is up.
    /// </summary>
    void StepOne(World world, int slot, CharacterId who, Errand errand)
    {
        var leg = errand.Legs.Peek();
        if (CalledBack(errand, leg))
        {
            Finish(world, slot, who, errand);
            return;
        }

        if (double.IsNaN(errand.WorkUntil))
        {
            if (!Arrived(world, slot, leg.Point)) return;

            errand.WorkUntil = world.GameHours + leg.Hours;
            errand.WorkSince = world.Tick;
            StepIn(world, slot, leg);
            Work(world, slot, errand);
        }

        if (leg.Face is { } at) Turn(world, slot, at);
        if (world.GameHours < errand.WorkUntil) return;

        StepOut(world, slot, errand);
        errand.Legs.Dequeue();
        errand.WorkUntil = double.NaN;
        if (!leg.Done(world, slot) || errand.Legs.Count == 0) Finish(world, slot, who, errand);
        else Walk(world, slot, errand);
    }

    /// <summary>
    /// Whether a clerk away stocking (not on its shift, the stop where it faces its counter) has a guest coming: it drops the trip and goes back to
    /// the counter.
    /// </summary>
    bool CalledBack(Errand errand, Leg leg) => errand.Role == StaffRole.Clerk && leg.Face is null && plans.Expects(errand.Site);

    /// <summary>
    /// Goes on with an errand: back to work at its stop, or on the walk there.
    /// </summary>
    static void Resume(World world, int slot, Errand errand)
    {
        if (double.IsNaN(errand.WorkUntil)) Walk(world, slot, errand);
        else Work(world, slot, errand);
    }

    /// <summary>
    /// Walks the character to its current stop on the job's row.
    /// </summary>
    static void Walk(World world, int slot, Errand errand)
    {
        var row = StaffRoles.TypeOf(errand.Role);
        var request = new TaskRequest(CharacterTask.GoTo, row, TaskSource.Job) { Point = errand.Legs.Peek().Point, Job = errand.Job };
        TaskStart.Start(world, slot, request);
    }

    /// <summary>
    /// Stands the character working at its stop on the job's row.
    /// </summary>
    static void Work(World world, int slot, Errand errand)
    {
        var row = StaffRoles.TypeOf(errand.Role);
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, row, TaskSource.Job) { Job = errand.Job });
    }

    /// <summary>
    /// Ends an errand: the character stands, and the chooser picks its next job (this one again when there is more work).
    /// </summary>
    void Finish(World world, int slot, CharacterId who, Errand errand)
    {
        _errands.Remove(who);
        if (errand.Role == StaffRole.Clerk) _shifts[errand.Site] = (who, world.Tick);
        TaskStart.Stand(world.Characters, slot);
        if (world.Characters.Cold(slot) is { } cold) DecisionSystem.Request(cold);
    }

    #endregion

    #region Reading

    /// <summary>
    /// The character's job <paramref name="k"/>; null past the list.
    /// </summary>
    static PermaJob? JobAt(World world, int slot, int k) =>
        world.Characters.Cold(slot)?.Jobs is { } jobs && (uint)k < (uint)jobs.Count ? jobs[k] : null;

    /// <summary>
    /// The index of the job an errand serves now: the running job's while the character is on the errand's row, which the game keeps pointing at
    /// its job when the player moves or removes jobs in the list (-1 once its job left the list); else the index it was started with.
    /// </summary>
    static int JobOf(World world, int slot, Errand errand) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job, Implicit: false } run && run.Row == StaffRoles.TypeOf(errand.Role)
            ? run.Job
            : errand.Job;

    /// <summary>
    /// Whether the character's last start was the row's, from a job: its walk or work, or the stand a finished walk leaves (an order, a fight or
    /// another job starts something else).
    /// </summary>
    static bool OnRow(World world, int slot, TaskType row) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job } run && run.Row == row;

    /// <summary>
    /// Whether the character stands at the point and has stopped walking.
    /// </summary>
    static bool Arrived(World world, int slot, Vector3 point)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        return Soaks.Flat(hot.Position, point) <= Reach && hot.Task != (byte)CharacterTask.GoTo;
    }

    #endregion
}
