using Bathhouse.Customers;
using Bathhouse.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;

namespace Bathhouse.Tests;

/// <summary>
/// The decoration bonus (docs/bathhouse.md "Quality and payment"): 1% per finished decoration in the soak's building, up to 10%, listed as one
/// line in the Why.
/// </summary>
public sealed class DecorationTests
{
    /// <summary>
    /// The next site number.
    /// </summary>
    static int s_next;

    [Fact]
    public void Each_finished_decoration_in_the_building_adds_one_percent_up_to_ten()
    {
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        Put(world, Ids.MonkeyWallArt, "house");
        Put(world, Ids.WallArt, "house");
        Put(world, Ids.Statue, "house");
        Put(world, Ids.TeaDisplay, "house", complete: false);
        Put(world, Ids.Statue, "shed");
        Put(world, Ids.TowelRack, "house");

        Assert.Equal(0.03f, Decorations.BonusIn(world, "house"), 4);
        Assert.Equal(0, Decorations.BonusIn(world, null));

        for (int k = 0; k < 12; k++) Put(world, Ids.ZenGarden, "house");
        Assert.Equal(0.1f, Decorations.BonusIn(world, "house"), 4);
    }

    [Fact]
    public void The_bonus_raises_quality_and_shows_as_one_line_but_never_past_full()
    {
        var weak = Quality.Of(2, 0, 0, cold: false, soap: false, decor: 0.04f);
        var perfect = Quality.Of(2, 0, 0, cold: false, decor: 0.1f);

        Assert.Equal(0.94f, weak.Total, 3);
        Assert.Equal("no soap -10%, decorations +4%", weak.Losses());
        Assert.Equal(1f, perfect.Total, 3);
    }

    [Fact]
    public void Every_piece_described_as_a_decoration_counts()
    {
        foreach (string piece in (string[])[Ids.ReviewBoard, Ids.ZenGarden, Ids.WallArt, Ids.Tapestry, Ids.Statue, Ids.TowelHanger, Ids.TeaDisplay])
            Assert.Contains(piece, Decorations.Pieces);

        Assert.Contains(Ids.MonkeyWallArt, Decorations.Pieces);
        Assert.Contains(Ids.OkranDiorama, Decorations.Pieces);
        Assert.Contains(Ids.BonedogStatue, Decorations.Pieces);
        Assert.Contains(Ids.GorilloStatue, Decorations.Pieces);
        Assert.DoesNotContain(Ids.TowelRack, Decorations.Pieces);
    }

    /// <summary>
    /// A piece of <paramref name="record"/> standing in <paramref name="building"/>, finished unless <paramref name="complete"/> is false.
    /// </summary>
    static void Put(World world, string record, string building, bool complete = true) =>
        world.Buildings.Add(new BuildSite { Id = $"site-{++s_next}", Record = record, Materials = [], Parent = building, Complete = complete });
}
