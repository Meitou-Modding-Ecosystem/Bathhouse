using System.Numerics;
using HarmonyLib;
using Bathhouse.Customers;
using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;

namespace Bathhouse.Tests;

/// <summary>
/// A bathhouse's Fiefdom visitor draw: two shop counters for a town with a built check-in counter, patched onto Fiefdom's town draw.
/// </summary>
public sealed class FiefdomDrawTests
{
    [Fact]
    public void A_bathhouse_draws_as_two_single_category_shop_counters()
    {
        Assert.Equal(2.5, FiefdomDraw.Bonus);
    }

    [Fact]
    public void A_built_counter_in_a_building_of_the_town_counts_once()
    {
        var world = World();
        Site(world, "hall", "hall record").Town = 1;
        Site(world, "counter", Ids.Counter).Parent = "hall";
        Site(world, "counter 2", Ids.Counter).Town = 1;

        Assert.Equal(FiefdomDraw.Bonus, FiefdomDraw.Of(world, 1));
        Assert.Equal(0, FiefdomDraw.Of(world, 2));
    }

    [Fact]
    public void A_counter_unfinished_destroyed_or_outside_every_town_adds_nothing()
    {
        var world = World();
        Site(world, "townless", Ids.Counter);
        var unfinished = Site(world, "unfinished", Ids.Counter);
        unfinished.Complete = false;
        unfinished.Town = 1;
        var destroyed = Site(world, "destroyed", Ids.Counter);
        destroyed.Destroyed = true;
        destroyed.Town = 1;

        Assert.Equal(0, FiefdomDraw.Of(world, 1));
        Assert.Equal(0, FiefdomDraw.Of(world, 0));
    }

    [Fact]
    public void The_patch_adds_the_bonus_to_Fiefdoms_town_draw_and_nothing_without_a_target()
    {
        var world = World();
        Site(world, "counter", Ids.Counter).Town = 1;
        var system = new Fiefdom.FiefdomSystem();
        var harmony = new Harmony("bathhouse.tests.fiefdom-draw");

        Assert.Null(FiefdomDraw.Patch(harmony, null));
        Assert.Contains("adds", FiefdomDraw.Patch(harmony, typeof(Fiefdom.FiefdomSystem)));
        Assert.Null(FiefdomDraw.Patch(harmony, typeof(Fiefdom.FiefdomSystem)));

        try
        {
            Assert.Equal(1.0 + FiefdomDraw.Bonus, system.Draw(world, new PlayerTown { Number = 1 }));
            Assert.Equal(1.0, system.Draw(world, new PlayerTown { Number = 2 }));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void A_Fiefdom_without_the_draw_method_only_gets_a_log_line()
    {
        string? line = FiefdomDraw.Patch(new Harmony("bathhouse.tests.fiefdom-none"), typeof(FiefdomDrawTests));

        Assert.Contains("no visitor draw", line);
    }

    /// <summary>
    /// An empty world.
    /// </summary>
    static World World() => new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));

    /// <summary>
    /// A finished site of <paramref name="record"/> in no town.
    /// </summary>
    static BuildSite Site(World world, string id, string record)
    {
        var site = new BuildSite { Id = id, Record = record, Materials = [], Position = Vector3.Zero, Complete = true, Owner = 0 };
        world.Buildings.Add(site);
        return site;
    }
}
