using Bathhouse.Bathing;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Production;

namespace Bathhouse.Tests;

/// <summary>
/// The work bars over the player's people at bathhouse work (docs/bathhouse.md "Work bars"): shown each check, taken off once the work stops, and
/// another mod's bar left alone.
/// </summary>
public sealed class WorkBarsTests
{
    [Fact]
    public void A_bar_shows_while_the_check_lists_it_and_goes_when_it_does_not()
    {
        var world = NewWorld();
        var bather = Put(world);
        var bars = new WorkBars();

        bars.Show(world, [(bather, WorkBars.Bar(WorkBars.Bathing, 0.25))]);

        Assert.Equal(new TaskBar(WorkBars.Bathing, 0.25f), Cold(world, bather).ModTaskBar);

        bars.Show(world, [(bather, WorkBars.Bar(WorkBars.Bathing, 0.5))]);

        Assert.Equal(0.5f, Cold(world, bather).ModTaskBar?.Progress);

        bars.Show(world, []);

        Assert.Null(Cold(world, bather).ModTaskBar);
    }

    [Fact]
    public void Another_mods_bar_set_since_stays()
    {
        var world = NewWorld();
        var scrubber = Put(world);
        var bars = new WorkBars();
        bars.Show(world, [(scrubber, WorkBars.Bar(WorkBars.Scrubbing, 0.1))]);
        var theirs = new TaskBar("Fishing", 0.3f);
        Cold(world, scrubber).ModTaskBar = theirs;

        bars.Show(world, []);

        Assert.Equal(theirs, Cold(world, scrubber).ModTaskBar);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0.4, 0.4)]
    [InlineData(3, 1)]
    public void A_bars_fill_is_clamped(double progress, float fill) => Assert.Equal(fill, WorkBars.Bar(WorkBars.Massaging, progress).Progress, 0.0001f);

    /// <summary>
    /// An empty world on flat ground.
    /// </summary>
    static World NewWorld() => new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));

    /// <summary>
    /// A player character in <paramref name="world"/>.
    /// </summary>
    static CharacterId Put(World world) =>
        world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { IsPlayer = true, Medical = new MedicalState([]) }, 0);

    /// <summary>
    /// The character's cold data.
    /// </summary>
    static CharacterCold Cold(World world, CharacterId id) => world.Characters.Cold(id.Slot)!;
}
