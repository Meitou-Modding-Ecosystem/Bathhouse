using System.Reflection;
using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Network;
using Bathhouse.Records;
using Bathhouse.Staffing;
using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;

namespace Bathhouse.Tests;

/// <summary>
/// The bathhouse in a shared game (docs/bathhouse.md "Multiplayer"): its commands and its view cross between machines, a server takes a joined
/// player's command only for that player's own pieces and business, and each clan runs a business of its own that its customers pay.
/// </summary>
public sealed class NetworkTests
{
    /// <summary>
    /// The host's faction, a clan's and a faction no human plays.
    /// </summary>
    const int HostFaction = 2, Clan = 5, Stranger = 0;

    static readonly CharacterId A = new(3, 1);

    /// <summary>
    /// One command of every type the interface sends.
    /// </summary>
    static IReadOnlyList<SimCommand> Samples() =>
    [
        new KeepDebuffCommand("mod.poison", true) { Tick = 9 },
        new BatheCommand("tub") { Tick = 9 },
        new OpenCommand(false) { Tick = 9 },
        new OpenPieceCommand("table", true) { Tick = 9 },
        new GroupLimitCommand(4) { Tick = 9 },
        new PriceCommand(Service.Massage, 150) { Tick = 9 },
        new SendCustomersCommand("drifters", true) { Tick = 9 },
        new AssignStaffCommand("counter", StaffRole.Clerk) { Tick = 9 },
    ];

    #region Commands

    [Fact]
    public void Every_command_of_the_mod_is_registered_once_by_a_valid_name()
    {
        var types = Registered();
        var commands = typeof(BathhouseMod).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SimCommand)) && !t.IsAbstract).ToHashSet();

        Assert.Equal(commands.OrderBy(t => t.Name), types.Select(t => t.Type).OrderBy(t => t.Name));
        Assert.Equal(types.Count, types.Select(t => t.Name).Distinct().Count());
        Assert.All(types, t => Assert.Matches("^[a-z][a-z-]{0,63}$", t.Name));
        Assert.All(types, t => Assert.NotNull(t.Allow));
        Assert.Equal(commands, Samples().Select(c => c.GetType()).ToHashSet());
    }

    [Fact]
    public void Every_command_comes_back_as_it_was_written()
    {
        var types = Registered().ToDictionary(t => t.Type);
        foreach (var command in Samples())
        {
            var type = types[command.GetType()];
            var read = type.Read(new BinaryReader(new MemoryStream(Bytes(type, command))), 9);

            Assert.Equal(command, read);
        }
    }

    [Fact]
    public void A_joined_player_switches_and_staffs_only_their_own_pieces()
    {
        using var world = World(out int seat);
        Site(world, "ours", Ids.SmallTub, Clan);
        Site(world, "hosts", Ids.SmallTub, HostFaction);
        var types = Registered().ToDictionary(t => t.Type);

        Assert.True(Allows(world, types, new BatheCommand("ours") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new BatheCommand("hosts") { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new OpenPieceCommand("ours", false) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new OpenPieceCommand("hosts", false) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new AssignStaffCommand("gone", StaffRole.Clerk) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new BatheCommand("ours") { Tick = 1, Seat = 9 }));
    }

    [Fact]
    public void Business_switches_need_a_seat_and_debug_customers_only_the_host()
    {
        using var world = World(out int seat);
        var types = Registered().ToDictionary(t => t.Type);

        Assert.True(Allows(world, types, new PriceCommand(Service.Bath, 150) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new OpenCommand(false) { Tick = 1, Seat = 9 }));
        Assert.False(Allows(world, types, new SendCustomersCommand("drifters") { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new SendCustomersCommand("drifters") { Tick = 1, Seat = 0 }));
    }

    [Fact]
    public void A_server_refuses_a_service_or_staff_role_the_mod_does_not_have()
    {
        using var world = World(out int seat);
        Site(world, "ours", Ids.SmallTub, Clan);
        var types = Registered().ToDictionary(t => t.Type);

        Assert.False(Allows(world, types, new PriceCommand((Service)99, 150) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new PriceCommand((Service)(-1), 150) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new AssignStaffCommand("ours", (StaffRole)99) { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new AssignStaffCommand("ours", StaffRole.Water) { Tick = 1, Seat = seat }));
    }

    [Fact]
    public void A_clans_switches_change_its_own_business_and_leave_the_hosts_alone()
    {
        using var world = World(out int seat);
        var system = NewSystem();

        system.Inputs(world, [new PriceCommand(Service.Bath, 150) { Tick = 0, Seat = seat }, new OpenCommand(false) { Tick = 0, Seat = seat }]);
        system.Inputs(world, [new GroupLimitCommand(3) { Tick = 0 }]);

        Assert.Equal(150, system.Business(Clan).Prices.Percent(Service.Bath));
        Assert.False(system.Business(Clan).Open);
        Assert.Equal(100, system.Business(HostFaction).Prices.Percent(Service.Bath));
        Assert.True(system.Business(HostFaction).Open);
        Assert.Equal(3, system.Business(HostFaction).Standing.GroupLimit);
        Assert.Equal(0, system.Business(Clan).Standing.GroupLimit);
    }

    [Fact]
    public void A_staff_button_gives_the_job_only_to_the_senders_selected_people_of_the_pieces_owner()
    {
        using var world = World(out int seat);
        Site(world, "counter", Ids.Counter, Clan);
        var ours = Person(world, Clan);
        var hosts = Person(world, HostFaction);
        world.Players.Seat(seat)!.Selection.AddRange([ours, hosts]);

        StaffRoles.Assign(world, "counter", StaffRole.Clerk, Commands.SelectionOf(world, new AssignStaffCommand("counter", StaffRole.Clerk) { Tick = 0, Seat = seat }));

        Assert.Single(Cold(world, ours).Jobs);
        Assert.Empty(Cold(world, hosts).Jobs);
    }

    #endregion

    #region Businesses

    [Fact]
    public void A_save_before_layout_13_hands_its_one_business_to_the_host()
    {
        var system = NewSystem();
        var old = NewSystem();
        old.Business(Business.Unclaimed).Open = false;
        old.Business(Business.Unclaimed).Prices.Set(Service.Tea, 150);
        system.Read(new MemoryStream(Layout12(old)));
        using var world = World(out _);

        system.SlowWorld(world);

        var host = system.Published.Business(HostFaction);
        Assert.False(host.Counter.Open);
        Assert.Equal(150, host.Counter.Percent(Service.Tea));
        Assert.True(system.Published.Business(Clan).Counter.Open);
    }

    [Fact]
    public void Each_faction_keeps_its_business_through_a_save()
    {
        var system = NewSystem();
        system.Business(HostFaction).Prices.Set(Service.Soap, 50);
        system.Business(Clan).Standing.Set(2, 7);
        using var stream = new MemoryStream();
        system.Write(stream);

        var read = NewSystem();
        stream.Position = 0;
        read.Read(stream);

        Assert.Equal(50, read.Business(HostFaction).Prices.Percent(Service.Soap));
        Assert.Equal((2, 7), (read.Business(Clan).Standing.Rank, read.Business(Clan).Standing.Points));
        Assert.Equal(100, read.Business(Clan).Prices.Percent(Service.Soap));
    }

    [Fact]
    public void Only_the_factions_own_counter_opens_for_its_customers()
    {
        using var world = World(out _);
        Site(world, "hosts", Ids.Counter, HostFaction).Parent = "hall";
        Site(world, "ours", Ids.Counter, Clan).Parent = "hut";

        Assert.Equal("ours", Spawner.OpenCounter(world, Clan, _ => true, _ => true)?.Id);
        Assert.Equal("hosts", Spawner.OpenCounter(world, HostFaction, _ => true, _ => true)?.Id);
        Assert.Null(Spawner.OpenCounter(world, Stranger, _ => true, _ => true));
    }

    [Fact]
    public void Money_goes_to_the_faction_that_earned_it()
    {
        using var world = World(out _);
        world.Player.Money = 100;

        Played.Pay(world, Clan, 400);
        Played.Pay(world, Stranger, 400);

        Assert.Equal(100, world.Player.Money);
        Assert.Equal(400, Played.Money(world, Clan));
        Assert.Equal([HostFaction, Clan], Played.All(world));
    }

    #endregion

    #region View

    [Fact]
    public void The_view_comes_back_as_it_was_written()
    {
        var view = Sample();
        byte[] bytes = Bytes(new BathhouseViewCodec(), view);
        var read = new BathhouseViewCodec().Read(new BinaryReader(new MemoryStream(bytes)));

        Assert.Equal(bytes, Bytes(new BathhouseViewCodec(), read));
        Assert.Equal(HostFaction, read.Host);
        Assert.Equal(view.Pieces["tub"], read.Pieces["tub"]);
        Assert.Equal(view.Bars["tub"], read.Bars["tub"]);
        Assert.Equal(view.CheckIns["counter"], read.CheckIns["counter"]);
        Assert.False(read.IsOpen("table"));
        Assert.True(read.Keeps("mod.poison"));
        Assert.Equal(view.Waits[A], read.Waits[A]);
        Assert.Equal("Lena paid 40 cats.", read.Business(Clan).Counter.Recent[0]);
        Assert.Equal(150, read.Business(Clan).Counter.Percent(Service.Tea));
        Assert.Equal(view.Businesses[Clan].Guests.Guests, read.Business(Clan).Guests.Guests);
        Assert.Equal(view.Businesses[Clan].Reviews.Records, read.Business(Clan).Reviews.Records);
        Assert.Equal(view.Businesses[Clan].Reviews.Summary, read.Business(Clan).Reviews.Summary);
        Assert.Equal("counter", read.FirstCounter(Clan));
        Assert.Null(read.FirstCounter(HostFaction));
    }

    [Fact]
    public void The_feed_shows_the_viewers_own_business_and_the_hosts_to_a_viewer_without_a_faction()
    {
        var feed = new ViewFeed();
        var view = Sample();

        feed.Take(new WorldSnapshot(1, []) { Extras = [new object(), view], Viewer = new SeatView { Faction = Clan } });
        Assert.Same(view, feed.Current);
        Assert.Same(view.Businesses[Clan], feed.Mine);

        feed.Take(new WorldSnapshot(1, []) { Extras = [view] });
        Assert.Same(view.Businesses[HostFaction], feed.Mine);

        feed.Take(null);
        Assert.False(feed.Running);
        Assert.Same(BusinessView.Empty, feed.Mine);
    }

    [Fact]
    public void The_source_hands_over_the_systems_last_view()
    {
        var system = NewSystem();

        Assert.Same(BathhouseView.Empty, new ViewSource(() => null).Publish(null!));
        Assert.Same(system.Published, new ViewSource(() => system).Publish(null!));
    }

    static BathhouseView Sample()
    {
        var counter = new CounterView(true, [100, 100, 100, 150, 100], 30, 1, 2, "Lena paid 40 cats.", ["Lena paid 40 cats."]);
        var guests = new GuestsNow(["Drifters on their way."], [new GuestView("Lena", "Drifters", "soaking", "1.0 h", 0.9f, "")]);
        var reviews = new ReviewsNow(new GuestSummary(3, 2, 0.7, 1, 0, 80), [new GuestRecord(5, "Lena", "Drifters", GuestOutcome.Paid, 40, 1, "tea")],
            "Rank 2", 3, 2);
        return new BathhouseView
        {
            Host = HostFaction,
            Pieces = new Dictionary<string, PieceView> { ["tub"] = new(new BuildingHeat(Heat.Hot, 1, 1, 1, 4, 4, 30), 2, 4, 7) },
            Bars = new Dictionary<string, Bar[]> { ["tub"] = [new Bar("Water", 0.5f, "hot", "tip")] },
            CheckIns = new Dictionary<string, CheckInView> { ["counter"] = new(CheckInNeed.Clerk, true, false, Clan) },
            Closed = new HashSet<string> { "table" },
            Kept = new HashSet<string> { "mod.poison" },
            Waits = new Dictionary<CharacterId, GuestWait> { [A] = new("check-in", 1.5) },
            Businesses = new Dictionary<int, BusinessView>
            {
                [Clan] = new(counter, guests, reviews),
                [HostFaction] = BusinessView.Empty,
            },
        };
    }

    #endregion

    #region Helpers

    /// <summary>
    /// The sidecar of <paramref name="system"/> rewritten as layout 12: the one business it keeps at <see cref="Business.Unclaimed"/> in the old
    /// order.
    /// </summary>
    static byte[] Layout12(BathhouseSystem system)
    {
        var business = system.Business(Business.Unclaimed);
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        int[] header = [12, 0, 0, 0];
        foreach (int value in header) w.Write(value);

        w.Write(business.Open);
        foreach (var service in Enum.GetValues<Service>()) w.Write(business.Prices.Percent(service));
        w.Write(0.0);
        int[] rest = [0, -1, 0, 0, 0, 0];
        foreach (int value in rest) w.Write(value);

        business.Book.Write(w);
        int[] closed = [0, 1, 0, 0];
        foreach (int value in closed) w.Write(value);

        w.Flush();
        return stream.ToArray();
    }

    static byte[] Bytes(ModCommandType type, SimCommand command)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) type.Write(writer, command);
        return buffer.ToArray();
    }

    static byte[] Bytes(BathhouseViewCodec codec, BathhouseView view)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) codec.Write(writer, view);
        return buffer.ToArray();
    }

    static bool Allows(World world, Dictionary<Type, ModCommandType> types, SimCommand command) => types[command.GetType()].Allow!(world, command);

    /// <summary>
    /// The mod's command types as the game would hold them.
    /// </summary>
    static List<ModCommandType> Registered()
    {
        var sink = new ListSink();
        Commands.Register(sink);
        return sink.Types;
    }

    sealed class ListSink : ICommandSink
    {
        public List<ModCommandType> Types { get; } = [];

        public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
            Types.Add(ModCommandType.Of(BathhouseMod.Id, name, codec, allow));
    }

    static BathhouseSystem NewSystem() => new(RngPurpose.Test, new PopulationData { Db = new GameDatabase(), Sites = [], Factions = [] });

    static BuildSite Site(World world, string id, string record, int owner)
    {
        var site = new BuildSite { Id = id, Record = record, Owner = owner, Complete = true, Materials = [] };
        world.Buildings.Add(site);
        return site;
    }

    static CharacterId Person(World world, int faction) =>
        world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Person", Faction = faction, IsPlayer = true }, 0);

    static CharacterCold Cold(World world, CharacterId id)
    {
        Assert.True(world.Characters.TryResolveNext(id, out int slot));
        return world.Characters.Cold(slot)!;
    }

    /// <summary>
    /// A world the host plays at <see cref="HostFaction"/>, with a clan at <see cref="Clan"/> and a seat of the clan's (the roster's clans and
    /// seats are added by the server only, so the test reaches its internal members).
    /// </summary>
    static World World(out int seat)
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = HostFaction;
        var roster = typeof(PlayerRoster);
        var add = roster.GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        var clan = (PlayerFaction)add.Invoke(world.Players, [Clan])!;
        var addSeat = roster.GetMethod("AddSeat", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PlayerFaction)])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction) is gone: update the test's seat setup.");
        seat = ((PlayerSeat)addSeat.Invoke(world.Players, [clan])!).Id;
        return world;
    }

    #endregion
}
