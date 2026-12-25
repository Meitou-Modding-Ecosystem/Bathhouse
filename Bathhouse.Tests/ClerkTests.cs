using System.Numerics;
using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Records;
using Bathhouse.Staffing;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;

namespace Bathhouse.Tests;

/// <summary>
/// The Bathhouse clerk (docs/bathhouse.md "Staff") in a running world with the game's own chooser, walking and hauling jobs: where it stands, what
/// it stocks and when, one clerk at work per counter, and which Shift + right clicks become staff jobs.
/// </summary>
public sealed class ClerkTests
{
    const int PlayerFaction = 2;

    const string Hall = "hall";

    /// <summary>
    /// The ground's height: above the sea, which nobody walks into.
    /// </summary>
    const float Ground = 300;

    #region Standing

    [Fact]
    public void A_clerk_stands_behind_its_counter_and_faces_it()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0), yaw: 0.7f);
        var clerk = rig.Person(At(20, 60), (Clerk, counter.Id));

        rig.Run(600);

        var hot = rig.Hot(clerk);
        var to = Vector3.Normalize(counter.Position - hot.Position);
        Assert.True(Soaks.Flat(hot.Position, WorkSpots.Behind(counter)) <= Staff.Reach, $"at {hot.Position}, not {WorkSpots.Behind(counter)}");
        Assert.True(Vector3.Dot(to, new Vector3(MathF.Sin(hot.Yaw), 0, MathF.Cos(hot.Yaw))) > 0.99f, $"looks {hot.Yaw} instead of at the counter");
    }

    [Fact]
    public void One_clerk_works_a_counter_and_the_other_goes_on_to_its_next_job()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var other = rig.Build(Ids.Counter, At(400, 0));
        var first = rig.Person(At(90, 0), (Clerk, counter.Id));
        rig.Run(120);
        var second = rig.Person(At(90, 20), (Clerk, counter.Id), (Clerk, other.Id));

        rig.Run(1200);

        Assert.True(rig.Near(first, WorkSpots.Behind(counter)));
        Assert.True(rig.Near(second, WorkSpots.Behind(other)), $"the second clerk stands at {rig.Hot(second).Position}");
    }

    [Fact]
    public void Another_clerk_takes_over_when_the_first_is_ordered_away()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var first = rig.Person(At(90, 0), (Clerk, counter.Id));
        rig.Run(120);
        var second = rig.Person(At(600, 0), (Clerk, counter.Id));
        rig.Run(300);
        Assert.False(rig.Near(second, WorkSpots.Behind(counter)));

        rig.Cold(first).Jobs.Clear();
        rig.World.Commands.Enqueue(new MoveOrder([first], At(100, 900)) { Tick = rig.World.Tick });
        rig.Run(2400);

        Assert.True(rig.Near(second, WorkSpots.Behind(counter)), $"the second clerk stands at {rig.Hot(second).Position}");
    }

    [Fact]
    public void A_clerk_whose_other_counter_is_moved_to_the_top_of_its_jobs_goes_there()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var other = rig.Build(Ids.Counter, At(400, 0));
        var clerk = rig.Person(At(90, 0), (Clerk, counter.Id), (Clerk, other.Id));
        rig.Run(600);
        Assert.True(rig.Near(clerk, WorkSpots.Behind(counter)));

        rig.World.Commands.Enqueue(new MoveJob(clerk, 1, 0) { Tick = rig.World.Tick });
        rig.Run(1200);

        Assert.True(rig.Near(clerk, WorkSpots.Behind(other)), $"the clerk stands at {rig.Hot(clerk).Position}");
    }

    #endregion

    #region Stocking

    [Fact]
    public void Between_guests_a_clerk_fills_the_massage_station_then_the_counter_and_leaves_the_washer_its_soap()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var station = rig.Build(Ids.MassageStation, At(200, 0));
        var rack = rig.Build(Ids.TowelRack, At(100, 100));
        var shelf = rig.Build(Ids.SoapShelf, At(200, 100));
        rig.Run(2);
        rig.Fill(rack, Ids.Towel, 30);
        rig.Fill(shelf, Ids.Soap, 8);
        var clerk = rig.Person(At(90, 0), (Clerk, counter.Id));

        rig.RunUntil(() => rig.Count(station, Ids.Towel) == 5);
        Assert.Equal(0, rig.Count(counter, Ids.Towel));
        rig.RunUntil(() => rig.Near(clerk, WorkSpots.Behind(counter)) && rig.Count(counter, Ids.Soap) > 0);

        Assert.Equal((Plans.CounterStock, 15), (rig.Count(counter, Ids.Towel), rig.Count(rack, Ids.Towel)));
        Assert.Equal((5, Plans.SoapKept), (rig.Count(counter, Ids.Soap), rig.Count(shelf, Ids.Soap)));
    }

    [Fact]
    public void A_clerk_with_a_guest_coming_stays_at_its_counter()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var rack = rig.Build(Ids.TowelRack, At(100, 100));
        rig.Run(2);
        rig.Fill(rack, Ids.Towel, 30);
        var clerk = rig.Person(At(90, 0));
        Queue<Leg> Next(bool guest) =>
            new Plans(new Soaks(new Heating(), (_, _, _, _) => { }), new TubCare(), _ => guest).Plan(rig.World, clerk.Slot, StaffRole.Clerk, counter.Id)!;

        Assert.Equal(WorkSpots.Behind(counter), Assert.Single(Next(guest: true)).Point);
        Assert.Equal([WorkSpots.Front(rack), WorkSpots.Front(counter)], Next(guest: false).Select(l => l.Point));
    }

    [Fact]
    public void A_clerk_away_stocking_drops_the_trip_when_a_guest_comes()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var rack = rig.Build(Ids.TowelRack, At(100, 400));
        rig.Run(2);
        rig.Fill(rack, Ids.Towel, 30);
        var clerk = rig.Person(At(90, 0), (Clerk, counter.Id));
        bool guest = false;
        var staff = new Staff(new Plans(new Soaks(new Heating(), (_, _, _, _) => { }), new TubCare(), _ => guest));

        staff.Start(rig.World, clerk.Slot, 0);
        staff.Step(rig.World);
        Assert.Equal(1, staff.Busy);

        guest = true;
        staff.Step(rig.World);
        Assert.Equal(0, staff.Busy);

        staff.Start(rig.World, clerk.Slot, 0);
        staff.Step(rig.World);
        Assert.Equal(1, staff.Busy);
    }

    [Fact]
    public void A_clerk_takes_what_it_carries_back_to_the_rack_once_its_shelves_are_full()
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var rack = rig.Build(Ids.TowelRack, At(100, 100));
        rig.Run(2);
        rig.Fill(counter, Ids.Towel, Plans.CounterStock);
        var clerk = rig.Person(At(90, 0), (Clerk, counter.Id));
        rig.Cold(clerk).Inventory!.Add(rig.Items.Create(Ids.Towel, 4)!);

        rig.RunUntil(() => rig.Count(rack, Ids.Towel) == 4);

        Assert.Equal(Plans.CounterStock, rig.Count(counter, Ids.Towel));
        Assert.Equal(0, Goods.Count(rig.Cold(clerk).Inventory, Ids.Towel));
    }

    #endregion

    #region Shift + right click

    [Fact]
    public void The_players_shift_click_makes_a_scrubber_at_a_tub_and_a_hauler_at_the_counter_and_massage_station()
    {
        using var rig = new Rig();
        var tub = rig.Build(Ids.SmallTub, At(100, 0));
        var counter = rig.Build(Ids.Counter, At(200, 0));
        var station = rig.Build(Ids.MassageStation, At(300, 0));
        var who = rig.Person(At(90, 0));
        rig.Run(2);

        foreach (var site in (BuildSite[])[counter, tub, station]) rig.ShiftClick(who, site);
        rig.Run(60);

        Assert.Equal([(TaskType.OperateStorage, counter.Id), (Scrubber, tub.Id), (TaskType.OperateStorage, station.Id)], rig.Jobs(who));
    }

    [Fact]
    public void Hauling_another_mod_gives_at_a_tub_or_counter_stays_hauling()
    {
        using var rig = new Rig();
        var tub = rig.Build(Ids.SmallTub, At(100, 0));
        var counter = rig.Build(Ids.Counter, At(200, 0));
        var porter = rig.Person(At(90, 0), (TaskType.OperateStorage, tub.Id), (TaskType.OperateStorage, counter.Id));

        rig.Run(120);

        Assert.Equal([(TaskType.OperateStorage, tub.Id), (TaskType.OperateStorage, counter.Id)], rig.Jobs(porter));
    }

    [Fact]
    public void A_click_never_makes_staff_of_a_squad_the_player_does_not_lead()
    {
        using var rig = new Rig();
        var tub = rig.Build(Ids.SmallTub, At(100, 0));
        var townsman = rig.Person(At(90, 0));
        rig.SquadOf(townsman).Independent = true;
        rig.Run(2);

        rig.ShiftClick(townsman, tub);
        rig.Run(60);

        Assert.Equal([(TaskType.OperateStorage, tub.Id)], rig.Jobs(townsman));
    }

    #endregion

    #region Old saves

    [Theory]
    [InlineData(13, false)]
    [InlineData(BathhouseSystem.SaveVersion, true)]
    public void Loading_a_save_from_before_layout_14_frees_the_townsfolk_and_keeps_the_players_own_staff(int version, bool keeps)
    {
        using var rig = new Rig();
        var counter = rig.Build(Ids.Counter, At(100, 0));
        var far = rig.Build(Ids.Counter, At(400, 0));
        var porter = rig.Person(At(90, 0), (Clerk, counter.Id), (TaskType.OperateStorage, far.Id));
        var clerk = rig.Person(At(390, 0), (Clerk, far.Id));
        rig.SquadOf(porter).ModTags[Residents.ModId] = "guards:hall";
        rig.Bathhouse.Read(new MemoryStream(Saved(version)));

        rig.Run(60);

        (TaskType, string)[] hauling = [(TaskType.OperateStorage, far.Id)];
        Assert.Equal(keeps ? [(Clerk, counter.Id), .. hauling] : hauling, rig.Jobs(porter));
        Assert.Equal([(Clerk, far.Id)], rig.Jobs(clerk));
    }

    [Fact]
    public void An_old_save_written_again_before_the_first_check_still_has_its_townsfolk_to_free()
    {
        using var rig = new Rig();
        rig.Bathhouse.Read(new MemoryStream(Saved(13)));

        Assert.Equal(13, VersionOf(rig.Bathhouse));
        rig.Run(60);
        Assert.Equal(BathhouseSystem.SaveVersion, VersionOf(rig.Bathhouse));
    }

    /// <summary>
    /// An empty bathhouse's sidecar marked <paramref name="version"/> (layouts 13 and 14 hold the same).
    /// </summary>
    static byte[] Saved(int version)
    {
        using var stream = new MemoryStream();
        NewSystem().Write(stream);
        byte[] bytes = stream.ToArray();
        BitConverter.TryWriteBytes(bytes, version);
        return bytes;
    }

    /// <summary>
    /// The layout version a system writes.
    /// </summary>
    static int VersionOf(BathhouseSystem system)
    {
        using var stream = new MemoryStream();
        system.Write(stream);
        return BitConverter.ToInt32(stream.ToArray());
    }

    #endregion

    #region Helpers

    static Vector3 At(float x, float z) => new(x, Ground, z);

    static readonly TaskType Clerk = StaffRoles.TypeOf(StaffRole.Clerk), Scrubber = StaffRoles.TypeOf(StaffRole.Scrubber);

    static BathhouseSystem NewSystem() => new(RngPurpose.Test, new PopulationData { Db = new GameDatabase(), Sites = [], Factions = [] });

    /// <summary>
    /// A running world on flat ground with the game's movement and production, the bathhouse and its pieces' records: storages for their own goods.
    /// </summary>
    sealed class Rig : IDisposable
    {
        /// <summary>
        /// The storages' functionality record.
        /// </summary>
        const string StorageWork = "1-test.mod";

        public Rig()
        {
            var db = Records();
            Items = new ItemFactory(db, GameConstants.Default);
            Bathhouse = NewSystem();
            var walk = new OpenGroundWalkability((_, _) => Ground);
            ITickSystem[] systems =
            [
                new PlayerSystem { Extensions = Claims() }, new MovementSystem(new PathService(walk, true)),
                new ProductionSystem(db, GameConstants.Default, BodyOptions.Default, Items, null), Bathhouse,
            ];
            World = new World(new WorldSettings { Seed = 5, PublishSnapshots = false }, walk, systems);
            World.Player.Faction = PlayerFaction;
        }

        public World World { get; }

        public ItemFactory Items { get; }

        public BathhouseSystem Bathhouse { get; }

        /// <summary>
        /// The player's finished piece in the hall.
        /// </summary>
        public BuildSite Build(string record, Vector3 at, float yaw = 0)
        {
            var site = new BuildSite
            {
                Id = $"site-{World.Buildings.All.Count}", Record = record, Position = at, Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw),
                Owner = PlayerFaction, Parent = Hall, Town = 1, Materials = [], Complete = true,
            };
            World.Buildings.Add(site);
            return site;
        }

        /// <summary>
        /// One of the player's people in a squad of their own, holding these jobs.
        /// </summary>
        public CharacterId Person(Vector3 at, params (TaskType Type, string Site)[] jobs)
        {
            var squad = new Squad { Id = World.Squads.NextId(), TemplateId = "t", Faction = PlayerFaction };
            World.Squads.Add(squad);
            var cold = new CharacterCold
            {
                Name = "Person", Faction = PlayerFaction, IsPlayer = true, SquadId = squad.Id, Inventory = new Inventory(), Stats = new CharacterStats(),
                Medical = new MedicalState([]),
            };
            foreach (var (type, site) in jobs) cold.Jobs.Add(new PermaJob(type, site));

            cold.Orders |= CharacterOrders.Jobs;
            var hot = new CharacterHot { Position = at, Health = 100, MaxSpeed = 40, WalkSpeed = 15, Task = (byte)CharacterTask.Idle };
            var id = World.Characters.Spawn(hot, cold, 0);
            squad.Members.Add(id);
            squad.Leader = id;
            return id;
        }

        public void ShiftClick(CharacterId who, BuildSite site) =>
            World.Commands.Enqueue(new AddJob([who], TaskType.OperateStorage, site.Id) { Tick = World.Tick });

        public void Fill(BuildSite site, string item, int count) => Assert.True(Goods.StoreOf(World, site)!.Add(Items.Create(item, count)!));

        public int Count(BuildSite site, string item) => Goods.Count(Goods.StoreOf(World, site), item);

        public CharacterCold Cold(CharacterId id) => World.Characters.Cold(id.Slot)!;

        public CharacterHot Hot(CharacterId id) => World.Characters.Next[id.Slot];

        public Squad SquadOf(CharacterId id) => World.Squads.Find(Cold(id).SquadId)!;

        public IEnumerable<(TaskType, string)> Jobs(CharacterId id) => Cold(id).Jobs.Select(j => (j.Type, j.Site!));

        public bool Near(CharacterId id, Vector3 at) => Soaks.Flat(Hot(id).Position, at) <= Staff.Reach;

        public void Run(int ticks)
        {
            for (int k = 0; k < ticks; k++) World.RunTick();
        }

        /// <summary>
        /// Runs until <paramref name="done"/>, failing after ten minutes of play.
        /// </summary>
        public void RunUntil(Func<bool> done)
        {
            for (int k = 0; k < 18_000; k++)
            {
                if (done()) return;

                World.RunTick();
            }

            Assert.Fail("Nothing came of it in ten minutes of play.");
        }

        public void Dispose() => World.Dispose();

        /// <summary>
        /// The mod's goal and job types as its entry point claims them.
        /// </summary>
        static SimulationExtensions Claims()
        {
            var claims = new SimulationExtensions();
            claims.GoalTypes[Soaks.Row] = new ModGoalType(BathhouseMod.Id, "bath");
            claims.GoalTypes[Clientele.Row] = new ModGoalType(BathhouseMod.Id, "visit");
            foreach (var role in StaffRoles.All) claims.JobTypes[StaffRoles.TypeOf(role)] = StaffRoles.Name(role);
            return claims;
        }

        /// <summary>
        /// The goods and the pieces that store them.
        /// </summary>
        static GameDatabase Records()
        {
            var work = Record(StorageWork, FcsRecordType.BuildingFunctionality);
            work.Ints["function"] = MachineData.ResourceStorageFunction;
            var file = new FcsFile();
            file.Records.AddRange(
            [
                work, Item(Ids.Towel), Item(Ids.Soap), Item(Ids.DirtyTowel), Store(Ids.Counter, 100, Ids.Towel, Ids.Soap), Store(Ids.MassageStation, 5, Ids.Towel),
                Store(Ids.TowelRack, 50, Ids.Towel), Store(Ids.SoapShelf, 100, Ids.Soap), Store(Ids.SmallTub, 1, Ids.DirtyTowel),
            ]);
            var db = new GameDatabase();
            db.Apply(file, "test.mod");
            return db;
        }

        static FcsRecord Record(string id, FcsRecordType type) => new() { StringId = id, Flags = 0x10, Name = id, RecordType = type };

        /// <summary>
        /// An item that stacks only by a storage's own bonus.
        /// </summary>
        static FcsRecord Item(string id)
        {
            var item = Record(id, FcsRecordType.Item);
            item.Floats["weight kg"] = 1;
            item.Ints["stackable"] = 1;
            return item;
        }

        /// <summary>
        /// A storage of two cells, each stacking up to <paramref name="holds"/> of one of the items it is limited to.
        /// </summary>
        static FcsRecord Store(string id, int holds, params string[] items)
        {
            var store = Record(id, FcsRecordType.Building);
            store.References["functionality"] = [new FcsReference(StorageWork, 0, 0, 0)];
            store.Bools["has inventory"] = true;
            store.Ints["storage size width"] = items.Length;
            store.Ints["storage size height"] = 1;
            store.Floats["stackable bonus mult"] = holds;
            store.References["limit inventory"] = [.. items.Select(i => new FcsReference(i, 0, 0, 0))];
            return store;
        }
    }

    #endregion
}
