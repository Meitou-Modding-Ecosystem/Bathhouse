using System.Numerics;
using Bathhouse.Customers;
using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace Bathhouse.Tests;

/// <summary>
/// The moments Bathhouse tells The Wasteland Remembers, and that the link does nothing without it (WastelandLink.cs).
/// </summary>
public sealed class WastelandLinkTests
{
    [Fact]
    public void A_first_guest_and_a_fight_go_into_History_and_town_gossip_a_lost_group_only_into_gossip()
    {
        var first = WastelandMoments.FirstGuest("Ruka", "Drifters");
        Assert.Equal("The bathhouse took its first paying guest: Ruka (Drifters).", first.History);
        Assert.NotNull(first.Gossip);

        var fight = WastelandMoments.Fight("Haru", "Shek");
        Assert.Contains("Haru (Shek)", fight.History);
        Assert.Contains("A Shek started a brawl", fight.Gossip);

        var lost = WastelandMoments.LostOnRoad("Traders");
        Assert.Null(lost.History);
        Assert.StartsWith("Traders set out for the bathhouse", lost.Gossip);

        Assert.All([first, fight, lost], m => Assert.InRange(m.Weight, 1, 100));
    }

    [Fact]
    public void Without_The_Wasteland_Remembers_nothing_is_told_and_no_town_is_near_an_empty_map()
    {
        var data = new PopulationData { Db = new GameDatabase(), Sites = [], Factions = [] };
        Assert.Null(WastelandLink.TownNear(data, Vector3.Zero));

        using var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        Assert.False(WastelandLink.Tell(world, data, Vector3.Zero, WastelandMoments.FirstGuest("Ruka", "Drifters")));
    }
}
