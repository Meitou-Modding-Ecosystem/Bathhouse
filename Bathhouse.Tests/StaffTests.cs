using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Records;
using Bathhouse.Staffing;
using System.Numerics;
using Meitou.Data.Gameplay.Construction;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Construction;

namespace Bathhouse.Tests;

/// <summary>
/// Milestone 4's rules that need no world (docs/bathhouse.md "Staff", "Customers"): dirty tubs, the massage skill, the dirty tub's quality part,
/// the check-in price leaving tea and massage out, and the staff roles' types and pieces.
/// </summary>
public sealed class StaffTests
{
    [Fact]
    public void A_tub_has_one_clean_use_per_seat_until_scrubbed()
    {
        var care = new TubCare();
        var large = LargeTub("tub-1");

        for (int use = 0; use < 3; use++) care.Used("tub-1");
        Assert.Equal(1, care.Left(large));
        Assert.False(care.IsDirty(large));
        Assert.True(care.NeedsScrub("tub-1"));

        care.Used("tub-1");
        Assert.True(care.IsDirty(large));

        care.Scrubbed("tub-1");
        Assert.Equal(4, care.Left(large));
        Assert.False(care.NeedsScrub("tub-1"));
        Assert.Empty(care.Uses);
    }

    [Fact]
    public void A_party_filling_a_fresh_tub_all_get_a_clean_soak()
    {
        var care = new TubCare();
        var large = LargeTub("tub-1");

        for (int soaking = 0; soaking < large.Seats; soaking++) Assert.False(care.DirtyFor(large, soaking), $"bather {soaking + 1}");

        care.Used("tub-1");
        Assert.True(care.DirtyFor(large, 3));
        Assert.False(care.DirtyFor(large, 2));
    }

    [Fact]
    public void A_one_seat_tub_is_dirty_after_one_soak()
    {
        var care = new TubCare();
        var small = new Tub(new BuildSite { Id = "tub-s", Record = Ids.SmallTub, Materials = [] }, TubKind.Small);

        Assert.False(care.DirtyFor(small, 0));
        care.Used("tub-s");
        Assert.True(care.IsDirty(small));
    }

    [Fact]
    public void An_old_sidecars_dirty_tub_comes_back_with_no_clean_use_left()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(1);
            w.Write("tub-1");
        }

        stream.Position = 0;
        var care = new TubCare();
        care.Restore(ClienteleSave.ReadTubUses(new BinaryReader(stream), version: 8));

        Assert.True(care.IsDirty(LargeTub("tub-1")));
    }

    [Fact]
    public void The_tub_bar_shows_clean_uses_over_seats()
    {
        var hot = new BuildingHeat(Heat.Hot, 1, 1, 1, 2, 4, 10);

        var fresh = PanelBars.TubBars(hot, 0, 4, left: 4).First();
        var used = PanelBars.TubBars(hot, 2, 4, left: 1).First();
        var dirty = PanelBars.TubBars(hot, 0, 4, left: 0).First();

        Assert.Equal(("Clean", 1f, "4/4"), (fresh.Name, fresh.Fraction, fresh.Value));
        Assert.Equal(("Clean", 0.25f, "1/4"), (used.Name, used.Fraction, used.Value));
        Assert.Equal(("Dirty", 0f, "0/4"), (dirty.Name, dirty.Fraction, dirty.Value));
    }

    [Theory]
    [InlineData(0.0, 0.1f, "1/10")]
    [InlineData(0.05, 0.1f, "1/10")]
    [InlineData(0.42, 0.5f, "5/10")]
    [InlineData(1.0, 1f, "10/10")]
    public void While_scrubbed_the_tub_bar_ticks_up_in_tenths(double done, float fraction, string value)
    {
        var hot = new BuildingHeat(Heat.Hot, 1, 1, 1, 2, 4, 10);

        var bar = PanelBars.TubBars(hot, 0, 4, left: 0, scrub: done).First();

        Assert.Equal(("Scrubbing", fraction, value), (bar.Name, bar.Fraction, bar.Value));
    }

    /// <summary>
    /// A Large Bath (four seats) at site <paramref name="id"/>.
    /// </summary>
    static Tub LargeTub(string id) => new(new BuildSite { Id = id, Record = Ids.LargeTub, Materials = [] }, TubKind.Large);

    [Fact]
    public void One_scrub_cleans_every_seat_in_the_same_time_so_a_large_tub_is_four_times_as_quick_per_bather()
    {
        var care = new TubCare();
        var small = new Tub(new BuildSite { Id = "tub-s", Record = Ids.SmallTub, Materials = [] }, TubKind.Small);
        var large = LargeTub("tub-l");

        care.Used(small.Site.Id);
        for (int k = 0; k < 4; k++) care.Used(large.Site.Id);
        Assert.True(care.IsDirty(small));
        Assert.True(care.IsDirty(large));

        care.Scrubbed(small.Site.Id);
        care.Scrubbed(large.Site.Id);
        Assert.Equal((1, 4), (care.Left(small), care.Left(large)));
        Assert.Equal(TubCare.HoursFor(TubKind.Small), TubCare.HoursFor(TubKind.Large));
        Assert.Equal(4 * TubCare.HoursFor(TubKind.Large) / large.Seats, TubCare.HoursFor(TubKind.Small) / small.Seats);
    }

    [Fact]
    public void A_scrub_takes_three_quarters_of_an_hour() => Assert.Equal(0.75, TubCare.ScrubHours);

    [Fact]
    public void The_blood_bath_takes_longer_to_clean()
    {
        Assert.Equal(TubCare.ScrubHours, TubCare.HoursFor(TubKind.Large));
        Assert.Equal(TubCare.MopHours, TubCare.HoursFor(TubKind.Blood));
    }

    [Theory]
    [InlineData(0f, 0.1)]
    [InlineData(50f, 0.55)]
    [InlineData(100f, 1.0)]
    [InlineData(150f, 1.0)]
    [InlineData(-10f, 0.1)]
    public void Massage_pay_scales_with_dexterity_from_a_tenth_to_all_of_the_price(float level, double factor) =>
        Assert.Equal(factor, Massage.Pay(level), 6);

    [Fact]
    public void A_robed_attendant_earns_more_but_never_past_the_price()
    {
        Assert.Equal(0.66, Massage.Pay(50f, robed: true), 6);
        Assert.Equal(1.0, Massage.Pay(90f, robed: true), 6);
    }

    [Fact]
    public void An_attendant_with_dexterity_100_earns_300_an_hour_at_the_suggested_price() =>
        Assert.Equal(300, new Pricing().Price(Service.Massage, TubKind.Small) * Massage.Pay(100f));

    [Fact]
    public void Massage_trains_dexterity_a_little()
    {
        var stats = new Meitou.Simulation.Bodies.CharacterStats();
        stats[Meitou.Data.Gameplay.Bodies.StatsEnumerated.Dexterity] = 20;
        for (int hour = 0; hour < 10; hour++) stats.Gain(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Dexterity, Massage.TrainingPerHour);

        Assert.InRange(stats.Dexterity, 22, 24);
    }

    [Fact]
    public void Every_work_spot_stands_clear_of_its_piece()
    {
        foreach (string piece in (string[])[Ids.WashingMachine, Ids.TowelLoom, Ids.SmallTub, Ids.LargeTub, Ids.MassageStation, Ids.Hamper])
            Assert.True(WorkSpots.Out(piece) >= WorkSpots.Clearance + 2.5f, piece);
    }

    [Fact]
    public void A_dirty_tub_takes_a_fifth_off_quality()
    {
        var clean = Quality.Of(2, 0, 0, cold: false);
        var dirty = Quality.Of(2, 0, 0, cold: false, dirty: true);

        Assert.Equal(1f, clean.Total);
        Assert.Equal(1f - Quality.DirtWeight, dirty.Total, 5);
    }

    [Fact]
    public void Tea_and_massage_prices_leave_the_check_in_price_alone()
    {
        var prices = new Pricing();
        var before = prices.Visit(TubKind.Medium);
        prices.Set(Service.Tea, 200);
        prices.Set(Service.Massage, 50);

        Assert.Equal(before, prices.Visit(TubKind.Medium));
        Assert.Equal(200, prices.Price(Service.Tea, TubKind.Medium));
        Assert.Equal(150, prices.Price(Service.Massage, TubKind.Medium));
    }

    [Fact]
    public void Each_role_has_its_own_job_type_and_name()
    {
        foreach (var role in StaffRoles.All) Assert.Equal(role, StaffRoles.RoleOf(StaffRoles.TypeOf(role)));

        Assert.Equal(StaffRoles.All.Length, StaffRoles.All.Select(StaffRoles.TypeOf).Distinct().Count());
        Assert.Equal(StaffRoles.All.Length, StaffRoles.All.Select(StaffRoles.Name).Distinct().Count());
        Assert.Null(StaffRoles.RoleOf((Meitou.Data.Gameplay.Ai.TaskType)Ids.VisitGoalType));
    }

    [Fact]
    public void The_pieces_offer_their_jobs()
    {
        Assert.Equal(StaffRole.Clerk, StaffRoles.OfferedBy(Ids.Counter));
        Assert.Equal(StaffRole.Scrubber, StaffRoles.OfferedBy(Ids.BloodBath));
        Assert.Equal(StaffRole.Laundry, StaffRoles.OfferedBy(Ids.WashingMachine));
        Assert.Equal(StaffRole.Tea, StaffRoles.OfferedBy(Ids.TeaTable));
        Assert.Equal(StaffRole.Massage, StaffRoles.OfferedBy(Ids.MassageStation));
        Assert.Equal(StaffRole.Water, StaffRoles.OfferedBy(Ids.Cistern));
        Assert.Null(StaffRoles.OfferedBy(Ids.Boiler));
    }

    [Fact]
    public void A_piece_has_two_use_nodes_in_front_of_it_so_the_game_reads_them()
    {
        var nodes = WorkSpots.Nodes(Ids.TeaBench);

        Assert.Equal(2, nodes.Length);
        Assert.All(nodes, n => Assert.Equal(WorkSpots.Out(Ids.TeaBench), n.Z));
        Assert.NotEqual(nodes[0], nodes[1]);
    }

    [Fact]
    public void The_cistern_is_poured_into_from_in_front_of_its_model()
    {
        Assert.True(WorkSpots.Measured(Ids.Cistern));
        Assert.Equal(11, WorkSpots.Out(Ids.Cistern), 3);
    }

    [Fact]
    public void The_cistern_is_refused_inside_a_building_but_not_outside_or_on_a_roof()
    {
        static PlacementAsk Ask(string id, string? parent) =>
            new(new BuildingBuildData { Id = id, Name = id }, Vector3.Zero, 0, parent, 0, false);

        Assert.Equal(Cisterns.OutsideOnly, Cisterns.Refuse(Ask(Ids.Cistern, "house")));
        Assert.Null(Cisterns.Refuse(Ask(Ids.Cistern, null)));
        Assert.Null(Cisterns.Refuse(Ask(Ids.Counter, "house")));
    }

    [Fact]
    public void A_scrubber_walks_to_the_tub_front_and_scrubs_inside_the_tub()
    {
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        var site = new BuildSite { Id = "tub-1", Record = Ids.LargeTub, Materials = [], Position = new Vector3(100, 0, 50), Complete = true };
        world.Buildings.Add(site);
        var care = new TubCare();
        care.Used("tub-1");
        var plans = new Plans(new Soaks(new Heating(), (_, _, _, _) => { }), care, _ => false);

        var leg = Assert.Single(plans.Plan(world, 0, StaffRole.Scrubber, "tub-1")!);

        var tub = new Tub(site, TubKind.Large);
        Assert.Equal(Tubs.ApproachOf(tub), leg.Point);
        Assert.Equal(site.Position, leg.WorkAt);
        Assert.NotEqual(leg.Point, leg.WorkAt);
    }

    [Fact]
    public void A_tea_table_seats_one_customer_on_each_edge()
    {
        var table = new BuildSite { Id = "table-1", Record = Ids.TeaTable, Materials = [], Position = new Vector3(100, 0, 50) };
        float out_ = WorkSpots.Out(Ids.TeaTable);

        Assert.Equal(WorkSpots.Front(table), TeaTables.SeatAt(table, 0));
        Vector3[] edges = [new(0, 0, out_), new(out_, 0, 0), new(0, 0, -out_), new(-out_, 0, 0)];
        for (int seat = 0; seat < TeaTables.Seats; seat++)
        {
            var offset = TeaTables.SeatAt(table, seat) - table.Position;
            Assert.True(Vector3.Distance(offset, edges[seat]) < 0.01f, $"seat {seat} at {offset}");
        }
    }

    [Fact]
    public void A_tea_table_takes_a_customer_only_with_a_free_seat_and_a_tea_set_for_it()
    {
        Assert.False(TeaTables.Takes(holders: 0, teaSets: 0));
        Assert.True(TeaTables.Takes(holders: 0, teaSets: 1));
        Assert.False(TeaTables.Takes(holders: 1, teaSets: 1));
        Assert.True(TeaTables.Takes(holders: 3, teaSets: 4));
        Assert.False(TeaTables.Takes(holders: 4, teaSets: 4));

        Assert.Equal(0, TeaTables.FreeSeat([]));
        Assert.Equal(1, TeaTables.FreeSeat([0, 2]));
        Assert.Null(TeaTables.FreeSeat([0, 1, 2, 3]));
    }
}
