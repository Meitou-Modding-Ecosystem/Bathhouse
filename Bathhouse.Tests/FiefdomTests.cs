using System.Numerics;
using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Production;

namespace Bathhouse.Tests;

/// <summary>
/// Fiefdom's residents as patrons (docs/bathhouse.md "Fiefdom"): who counts as a resident, when one comes, who is invited and how it pays.
/// </summary>
public sealed class FiefdomTests
{
    /// <summary>
    /// The next squad id.
    /// </summary>
    static int s_nextSquad = 1;

    [Fact]
    public void A_fiefdom_household_with_its_own_purse_is_a_resident_and_guards_are_not()
    {
        Assert.True(Residents.IsHousehold(Household("home:house-1")));
        Assert.False(Residents.IsHousehold(Household("guards:house-2")));
        Assert.False(Residents.IsHousehold(Household("home:house-1", purse: false)));
        Assert.False(Residents.IsHousehold(new Squad { Id = 9, TemplateId = "t" }));
        Assert.True(Residents.IsFiefdoms(Household("guards:house-2")));
    }

    [Theory]
    [InlineData(18.9, false)]
    [InlineData(19, true)]
    [InlineData(22.9, true)]
    [InlineData(23, false)]
    [InlineData(43, true)]
    public void Residents_come_only_in_the_evening_after_the_day_shift(double hours, bool evening) =>
        Assert.Equal(evening, Residents.Evening(hours));

    [Fact]
    public void Townsfolk_are_never_sent_by_the_schedule() => Assert.False(CustomerTypes.Find(Residents.Kind)!.Spawnable);

    [Fact]
    public void Only_an_off_duty_resident_near_the_counter_with_the_price_in_its_purse_is_invited()
    {
        var world = NewWorld();
        var residents = new Residents();
        var working = Put(world, Household("home:a", money: 500), new Vector3(100, 0, 0), job: true);
        var poor = Put(world, Household("home:b", money: 10), new Vector3(100, 0, 0));
        var far = Put(world, Household("home:c", money: 500), new Vector3(Residents.InviteReach + 100, 0, 0));
        var guard = Put(world, Household("guards:d", money: 500), new Vector3(100, 0, 0));
        var resident = Put(world, Household("home:e", money: 500), new Vector3(100, 0, 0));

        Assert.Equal(resident.Slot, residents.Pick(world, Vector3.Zero, 100, 0, _ => false));
        Assert.Null(residents.Pick(world, Vector3.Zero, 100, 0, id => id == resident));
        Assert.DoesNotContain(new[] { working, poor, far, guard }, c => c.Slot == residents.Pick(world, Vector3.Zero, 100, 0, _ => false));

        residents.Came(world, resident);
        Assert.Null(residents.Pick(world, Vector3.Zero, 100, 0, _ => false));
    }

    [Fact]
    public void Only_a_resident_of_the_counters_own_faction_is_invited()
    {
        var world = NewWorld();
        var residents = new Residents();
        var clans = Put(world, Household("home:a", money: 500), new Vector3(100, 0, 0), faction: 5);
        var ours = Put(world, Household("home:b", money: 500), new Vector3(100, 0, 0), faction: 2);

        Assert.Equal(ours.Slot, residents.Pick(world, Vector3.Zero, 100, 2, _ => false));
        Assert.Equal(clans.Slot, residents.Pick(world, Vector3.Zero, 100, 5, _ => false));
        Assert.Null(residents.Pick(world, Vector3.Zero, 100, 7, _ => false));
    }

    [Fact]
    public void A_resident_pays_from_the_household_purse_and_never_more_than_is_in_it()
    {
        var world = NewWorld();
        var squad = Household("home:a", money: 80);
        var who = Put(world, squad, Vector3.Zero);

        Assert.Equal(50, Residents.Take(world, who.Slot, 50));
        Assert.Equal(30, squad.Money);
        Assert.Equal(30, Residents.Take(world, who.Slot, 50));
        Assert.Equal(0, squad.Money);
    }

    [Fact]
    public void A_resident_takes_on_tea_a_bath_or_a_massage_only_when_its_purse_holds_the_whole_bill()
    {
        var world = NewWorld();
        var resident = Put(world, Household("home:a", money: 120), Vector3.Zero);
        var drifter = Put(world, Household("guards:b"), Vector3.Zero);

        Assert.True(Residents.Covers(world, resident.Slot, Residents.Kind, 120));
        Assert.False(Residents.Covers(world, resident.Slot, Residents.Kind, 121));
        Assert.True(Residents.Covers(world, drifter.Slot, "drifters", 10_000));
    }

    [Fact]
    public void A_resident_sent_to_soak_pays_the_tub_price_from_its_household_purse()
    {
        var world = NewWorld();
        var prices = new Pricing();
        world.Player.Faction = 2;
        var tub = new BuildSite { Id = "tub-1", Record = Ids.SmallTub, Materials = [], Owner = 2 };
        var household = Household("home:a", money: 10_000);
        var resident = Put(world, household, Vector3.Zero);
        var guard = Put(world, Household("guards:b", money: 10_000), Vector3.Zero);
        long price = prices.Visit(TubKind.Small).Price;
        long before = world.Player.Money;

        Assert.Equal(price, Residents.ChargeSoak(world, resident.Slot, tub, prices));
        Assert.Equal(10_000 - price, household.Money);
        Assert.Equal(before + price, world.Player.Money);
        Assert.Equal(0, Residents.ChargeSoak(world, guard.Slot, tub, prices));
        Assert.Equal(0, Residents.ChargeSoak(world, resident.Slot, new BuildSite { Id = "x", Record = Ids.TeaTable, Materials = [] }, prices));
    }

    /// <summary>
    /// A world on flat ground.
    /// </summary>
    static World NewWorld() => new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));

    /// <summary>
    /// A player squad Fiefdom tagged <paramref name="tag"/>, with its own purse of <paramref name="money"/> unless <paramref name="purse"/> is false.
    /// </summary>
    static Squad Household(string tag, long money = 0, bool purse = true)
    {
        var squad = new Squad { Id = s_nextSquad++, TemplateId = "t", OwnPurse = purse, Money = money };
        squad.ModTags[Residents.ModId] = tag;
        return squad;
    }

    /// <summary>
    /// A player character of <paramref name="faction"/> in <paramref name="squad"/> at <paramref name="at"/>, holding a job when <paramref name="job"/>.
    /// </summary>
    static CharacterId Put(World world, Squad squad, Vector3 at, bool job = false, int faction = 0)
    {
        var cold = new CharacterCold { IsPlayer = true, Medical = new MedicalState([]), SquadId = squad.Id, Faction = faction };
        if (job) cold.Jobs.Add(new PermaJob(TaskType.JobMedic, "machine-1"));

        var id = world.Characters.Spawn(new CharacterHot { Position = at, Health = 100 }, cold, 0);
        squad.Members.Add(id);
        world.Squads.Add(squad);
        return id;
    }
}
