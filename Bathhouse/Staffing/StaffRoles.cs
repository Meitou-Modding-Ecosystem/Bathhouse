using Bathhouse.Customers;
using Bathhouse.Records;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace Bathhouse.Staffing;

/// <summary>
/// A bathhouse job (docs/bathhouse.md "Staff").
/// </summary>
public enum StaffRole
{
    /// <summary>
    /// Stands behind the check-in counter, so it is staffed, and stocks it and the building's massage stations between guests.
    /// </summary>
    Clerk,

    /// <summary>
    /// Scrubs the dirty tubs of the building.
    /// </summary>
    Scrubber,

    /// <summary>
    /// Carries dirty towels and soap to the washing machine and clean towels to the racks and the counter.
    /// </summary>
    Laundry,

    /// <summary>
    /// Stocks the tea tables with Tea Sets and clears their Used Tea Sets.
    /// </summary>
    Tea,

    /// <summary>
    /// Works a massage station while a customer (or anyone) lies on a massage bed paired with it.
    /// </summary>
    Massage,

    /// <summary>
    /// Carries Water from wells into a water cistern.
    /// </summary>
    Water,
}

/// <summary>
/// The jobs' task types, names and pieces, and giving one to the player's selected characters (a piece's panel button). A job sits in the
/// character's job list (<c>CharacterCold.Jobs</c>) on the piece it was given at; the jobs panel shows and removes it and the game saves it.
/// </summary>
public static class StaffRoles
{
    /// <summary>
    /// Every role.
    /// </summary>
    public static readonly StaffRole[] All = Enum.GetValues<StaffRole>();

    /// <summary>
    /// Every piece that offers a role.
    /// </summary>
    static readonly string[] Pieces =
        [Ids.Counter, Ids.SmallTub, Ids.MediumTub, Ids.LargeTub, Ids.OilBath, Ids.BloodBath, Ids.WashingMachine, Ids.TeaTable, Ids.MassageStation, Ids.Cistern];

    /// <summary>
    /// A role's task type.
    /// </summary>
    public static TaskType TypeOf(StaffRole role) => (TaskType)(role switch
    {
        StaffRole.Clerk => Ids.ClerkJob,
        StaffRole.Scrubber => Ids.ScrubberJob,
        StaffRole.Laundry => Ids.LaundryJob,
        StaffRole.Tea => Ids.TeaJob,
        StaffRole.Massage => Ids.MassageJob,
        _ => Ids.WaterJob,
    });

    /// <summary>
    /// The role of a task type; null for another type.
    /// </summary>
    public static StaffRole? RoleOf(TaskType type) => All.Cast<StaffRole?>().FirstOrDefault(r => TypeOf(r!.Value) == type);

    /// <summary>
    /// A role's name in the jobs panel and on buttons.
    /// </summary>
    public static string Name(StaffRole role) => role switch
    {
        StaffRole.Clerk => ModText.Mark("Bathhouse clerk"),
        StaffRole.Scrubber => ModText.Mark("Tub scrubber"),
        StaffRole.Laundry => ModText.Mark("Laundry runner"),
        StaffRole.Tea => ModText.Mark("Tea server"),
        StaffRole.Massage => ModText.Mark("Massage attendant"),
        _ => ModText.Mark("Water carrier"),
    };

    /// <summary>
    /// The role a piece's panel offers; null for a piece that offers none.
    /// </summary>
    public static StaffRole? OfferedBy(string? record) => record switch
    {
        Ids.Counter => StaffRole.Clerk,
        Ids.SmallTub or Ids.MediumTub or Ids.LargeTub or Ids.OilBath or Ids.BloodBath => StaffRole.Scrubber,
        Ids.WashingMachine => StaffRole.Laundry,
        Ids.TeaTable => StaffRole.Tea,
        Ids.MassageStation => StaffRole.Massage,
        Ids.Cistern => StaffRole.Water,
        _ => null,
    };

    /// <summary>
    /// The pieces that offer a role: the records <see cref="OfferedBy"/> maps to it.
    /// </summary>
    public static IReadOnlyList<string> PiecesOf(StaffRole role) =>
        Pieces.Where(record => OfferedBy(record) == role).ToList();

    /// <summary>
    /// A role's job offer (engine <c>AddJobOffer</c>): its pieces' right-click menu shows "Work as: name" to selected people, and other mods (such as
    /// Fiefdom's Work tab) read the offers to staff the job.
    /// </summary>
    public static ModJobOffer Offer(StaffRole role) => new(TypeOf(role), PiecesOf(role), ModText.Format("Work as: {1}", ModText.Get(Name(role))), ModJobTakers.People);

    /// <summary>
    /// Whether one of the player's living characters holds the role's job at this piece.
    /// </summary>
    public static bool StaffsPiece(World world, string piece, StaffRole role) => HolderAt(world, piece, role) is not null;

    /// <summary>
    /// The first of the player's living characters holding the role's job at this piece (by slot); null for none.
    /// </summary>
    public static int? HolderAt(World world, string piece, StaffRole role)
    {
        var type = TypeOf(role);
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true, Jobs: { } jobs } || !table.Next[slot].Alive) continue;
            if (jobs.Any(j => j.Type == type && j.Site == piece)) return slot;
        }

        return null;
    }

    /// <summary>
    /// Turns the job a player's Shift + right click just gave at a tub or the cistern into that piece's staff job, in its place in the list
    /// (docs/bathhouse.md "Staff"): the game gives Hauling to (124) at a tub, a storage that takes nothing, and Operating automatic machine (152) at
    /// the cistern. Called with the player's own command, after the game gave the job: the same jobs given any other way (Fiefdom's porters haul to
    /// every storage in town) and those of squads the player does not lead stay what they are. The counter and the massage station take goods, so
    /// Hauling to there stays hauling.
    /// </summary>
    public static void TakeClick(World world, AddJob click)
    {
        if (Clicked(click.Type, world.Buildings.Find(click.Site)?.Record) is not { } role) return;

        foreach (var who in world.Ordered(click, click.Characters))
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: true } cold) continue;
            if (world.Squads.Find(cold.SquadId) is { Independent: true }) continue;

            int k = cold.Jobs.FindIndex(j => j.Type == click.Type && j.Site == click.Site);
            if (k >= 0) Convert(world, slot, cold, k, role, click.Site);
        }
    }

    /// <summary>
    /// The role a clicked game job at a piece becomes: Hauling to at a tub, Operating automatic machine at the cistern; null for any other.
    /// </summary>
    static StaffRole? Clicked(TaskType type, string? record) => (type, OfferedBy(record)) switch
    {
        (TaskType.OperateStorage, StaffRole.Scrubber) => StaffRole.Scrubber,
        (TaskType.OperateAutomaticMachinery, StaffRole.Water) => StaffRole.Water,
        _ => null,
    };

    /// <summary>
    /// Takes the clerk, scrubber, massage and water jobs off the people Fiefdom runs, once, in a save from before layout 14: versions before 0.6.0
    /// turned their porters' hauling and filling jobs into those, and a clerk's job always has work, so none below it ran. Fiefdom gives the jobs of
    /// its own Work tab again.
    /// </summary>
    public static void FreeTownsfolk(World world)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true, Jobs: { Count: > 0 } jobs } cold) continue;
            if (!Residents.IsFiefdoms(world.Squads.Find(cold.SquadId))) continue;

            for (int k = jobs.Count - 1; k >= 0; k--)
            {
                if (RoleOf(jobs[k].Type) is StaffRole.Clerk or StaffRole.Scrubber or StaffRole.Massage or StaffRole.Water) Drop(world, slot, cold, k);
            }
        }
    }

    /// <summary>
    /// Takes job <paramref name="k"/> off a character; one working it stands and looks for its next job.
    /// </summary>
    static void Drop(World world, int slot, CharacterCold cold, int k)
    {
        if (cold.Running is { Source: TaskSource.Job } run && run.Row == cold.Jobs[k].Type) TaskStart.Stand(world.Characters, slot);

        RemoveAt(cold, k);
        DecisionSystem.Request(cold);
    }

    /// <summary>
    /// Puts the role's job in place of the clicked job <paramref name="k"/>; a second one at the same piece goes (jobs at other pieces of the
    /// role stay: each job works its own piece).
    /// </summary>
    static void Convert(World world, int slot, CharacterCold cold, int k, StaffRole role, string site)
    {
        var type = TypeOf(role);
        var job = new PermaJob(type, site);
        if (cold.Running is { Source: TaskSource.Job } run && run.Job == k && run.Row == cold.Jobs[k].Type) TaskStart.Stand(world.Characters, slot);

        if (cold.Running is { Source: TaskSource.Job } held && held.Row == type) TaskStart.Stand(world.Characters, slot);

        cold.Jobs[k] = job;
        for (int i = cold.Jobs.Count - 1; i >= 0; i--)
        {
            if (i != k && cold.Jobs[i].Type == type && cold.Jobs[i].Site == site) RemoveAt(cold, i);
        }

        DecisionSystem.Request(cold);
    }

    /// <summary>
    /// Takes job <paramref name="index"/> out of the list; the running job's index follows, as the jobs panel's X does.
    /// </summary>
    static void RemoveAt(CharacterCold cold, int index)
    {
        cold.Jobs.RemoveAt(index);
        if (cold.Running is { Source: TaskSource.Job, Job: >= 0 } run && run.Job >= index)
            cold.Running = run with { Job = run.Job == index ? -1 : run.Job - 1 };
    }

    /// <summary>
    /// Gives each of <paramref name="selection"/> (the asking seat's selected characters) of the piece owner's faction the role's job at the
    /// piece, once: a character may hold the role at several pieces, each job working its own piece.
    /// </summary>
    public static void Assign(World world, string site, StaffRole role, IReadOnlyList<CharacterId> selection)
    {
        var type = TypeOf(role);
        int owner = world.Buildings.Find(site)?.Owner ?? -1;
        foreach (var who in selection)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: true } cold) continue;
            if (cold.Faction != owner) continue;

            if (cold.Jobs.Any(j => j.Type == type && j.Site == site)) continue;

            cold.Jobs.Add(new PermaJob(type, site));
            cold.Orders |= Meitou.Simulation.Player.CharacterOrders.Jobs;
            DecisionSystem.Request(cold);
        }
    }
}
