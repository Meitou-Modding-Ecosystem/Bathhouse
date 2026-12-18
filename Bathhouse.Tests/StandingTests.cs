using Bathhouse.Bathing;
using Bathhouse.Customers;
using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace Bathhouse.Tests;

/// <summary>
/// The review board's rank (docs/bathhouse.md "Rank"): points from soaks scoring 100% or more, ranks every 10 points, the two pools of kinds and
/// the group size the rank unlocks.
/// </summary>
public sealed class StandingTests
{
    [Fact]
    public void Ten_soaks_at_one_hundred_percent_raise_the_rank()
    {
        var standing = new Standing();

        for (int k = 0; k < Standing.PointsPerRank - 1; k++) Assert.False(standing.Judge(1, complained: false));
        Assert.True(standing.Judge(1.2f, complained: false));

        Assert.Equal((2, 0), (standing.Rank, standing.Points));
    }

    [Fact]
    public void A_soak_under_one_hundred_percent_earns_nothing_and_a_complaint_loses_a_point_but_never_the_rank()
    {
        var standing = new Standing();
        standing.Set(2, 1);

        standing.Judge(0.99f, complained: false);
        Assert.Equal(1, standing.Points);
        standing.Judge(1, complained: true);
        standing.Judge(1, complained: true);

        Assert.Equal((2, 0), (standing.Rank, standing.Points));
    }

    [Fact]
    public void The_rank_stops_at_five()
    {
        var standing = new Standing();
        standing.Set(Standing.TopRank, 9);

        Assert.False(standing.Judge(1, complained: false));
        Assert.Equal((5, 0), (standing.Rank, standing.Points));
        Assert.Equal("Rank 5 of 5, the highest.", standing.Describe());
    }

    [Fact]
    public void The_score_runs_past_one_hundred_percent_with_bonuses_while_the_quality_stops_there()
    {
        var quality = Quality.Of(soaked: 3, lukewarm: 0, waited: 0, cold: false, decor: 0.05f, size: Quality.SizeBonus(TubKind.Large));

        Assert.Equal(1.25f, quality.Score, 3);
        Assert.Equal(1f, quality.Total, 3);
    }

    [Theory]
    [InlineData(0.0f, "hunters")]
    [InlineData(0.29f, "hunters")]
    [InlineData(0.3f, "drifters")]
    [InlineData(0.99f, "drifters")]
    public void Thirty_percent_of_groups_come_from_the_unlocked_higher_kinds(float roll, string first)
    {
        var everyday = CustomerTypes.All.Where(k => k.Key is "drifters" or "traders").ToList();
        var higher = CustomerTypes.All.Where(k => k.Key is "hunters" or "shek").ToList();

        Assert.Equal(first, Spawner.PoolOf(everyday, higher, roll)[0].Key);
    }

    [Fact]
    public void With_one_pool_empty_the_other_is_used()
    {
        var everyday = CustomerTypes.All.Where(k => k.Key == "drifters").ToList();

        Assert.Same(everyday, Spawner.PoolOf(everyday, [], 0));
        Assert.Same(everyday, Spawner.PoolOf([], everyday, 0.9f));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(5, 11)]
    public void Each_rank_unlocks_two_more_bathers_a_group(int rank, int unlocked) => Assert.Equal(unlocked, GroupSize.Unlocked(rank, 3));

    [Theory]
    [InlineData(0, 3, 8, 7)]
    [InlineData(2, 3, 8, 2)]
    [InlineData(9, 3, 8, 7)]
    [InlineData(0, 5, 2, 4)]
    public void The_players_limit_lowers_the_cap_but_never_raises_it(int limit, int rank, int seats, int cap) =>
        Assert.Equal(cap, GroupSize.Cap(rank, seats, 3, limit));

    [Theory]
    [InlineData(0, 7, 1)]
    [InlineData(3, 7, 4)]
    [InlineData(7, 7, 1)]
    [InlineData(9, 7, 1)]
    public void The_boards_line_steps_up_to_the_unlocked_most_then_back_to_one(int current, int unlocked, int next) =>
        Assert.Equal(next, GroupSize.NextLimit(current, unlocked));

    [Fact]
    public void The_rank_and_limit_survive_a_save()
    {
        var system = System();
        system.Business(2).Standing.Set(3, 4);
        system.Business(2).Standing.GroupLimit = 5;
        using var stream = new MemoryStream();
        system.Write(stream);

        var read = System();
        stream.Position = 0;
        read.Read(stream);

        var standing = read.Business(2).Standing;
        Assert.Equal((3, 4, 5), (standing.Rank, standing.Points, standing.GroupLimit));
    }

    /// <summary>
    /// A bathhouse system with no world data.
    /// </summary>
    static BathhouseSystem System() =>
        new(RngPurpose.Test, new PopulationData { Db = new GameDatabase(), Sites = [], Factions = [] });
}
