using Bathhouse.Customers;
using Bathhouse.Bathing;
using Bathhouse.Records;
using Bathhouse.Staffing;
using System.Text;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;

namespace Bathhouse.Tests;

/// <summary>
/// The heated tubs' rules that need no world (docs/bathhouse.md "Heated tubs"): the heat rule, the seats, the towel roll, which effects a soak
/// clears, the soak lengths and the sidecar round trip.
/// </summary>
public sealed class BathingTests
{
    [Theory]
    [InlineData(0, 0, 0, 5, 1, Heat.NoBoiler)]
    [InlineData(2, 0, 0, 5, 1, Heat.BoilerOff)]
    [InlineData(2, 1, 0, 5, 1, Heat.NoPower)]
    [InlineData(1, 1, 1, 0, 1, Heat.NoWater)]
    [InlineData(1, 1, 1, 5, 4, Heat.Hot)]
    [InlineData(1, 1, 1, 5, 5, Heat.Lukewarm)]
    [InlineData(2, 2, 2, 5, 8, Heat.Hot)]
    public void A_building_is_heated_by_its_lit_boilers_with_water(int boilers, int on, int lit, int water, int seats, Heat heat) =>
        Assert.Equal(heat, Heating.Rule(boilers, on, lit, water, seats, seatsPerBoiler: 4, needsWater: true));

    [Fact]
    public void Boilers_that_drink_no_water_need_none() =>
        Assert.Equal(Heat.Hot, Heating.Rule(1, 1, 1, water: 0, seats: 1, seatsPerBoiler: 4, needsWater: false));

    [Theory]
    [InlineData(TubKind.Small, 1)]
    [InlineData(TubKind.Medium, 2)]
    [InlineData(TubKind.Large, 4)]
    [InlineData(TubKind.Oil, 2)]
    [InlineData(TubKind.Blood, 2)]
    public void Each_seat_of_a_tub_has_its_own_spot(TubKind kind, int seats)
    {
        var spots = Enumerable.Range(0, Tubs.SeatsOf(kind)).Select(seat => Tubs.SeatOffset(kind, seat)).ToList();

        Assert.Equal(seats, spots.Count);
        Assert.Equal(seats, spots.Distinct().Count());
        Assert.All(spots, spot => Assert.True(spot.Length() < WorkSpots.Out(Ids.SmallTub)));
    }

    [Fact]
    public void Towels_come_back_dirty_as_often_as_the_setting_says()
    {
        var who = new CharacterId(3, 1);

        int dirty = Enumerable.Range(0, 10_000).Count(tick => Towels.ComesBackDirty(42, tick, who, RngPurpose.Test, dirtyChance: 80));

        Assert.InRange(dirty, 7_800, 8_200);
    }

    [Fact]
    public void A_soak_clears_bad_effects_but_the_kept_ones()
    {
        var poison = Register(new StatusEffect("bathhouse.test.poison", "Poisoned") { Tone = StatusEffectTone.Bad });
        var curse = Register(new StatusEffect("bathhouse.test.curse", "Cursed") { Tone = StatusEffectTone.Bad });
        var blessing = Register(new StatusEffect("bathhouse.test.blessing", "Blessed") { Tone = StatusEffectTone.Good });
        string[] held = [poison.Id, blessing.Id, curse.Id, "bathhouse.test.unregistered"];

        var cleared = Soothing.Cleared(held, new HashSet<string> { curse.Id });

        Assert.Equal([poison.Id], cleared.Select(e => e.Id));
    }

    [Fact]
    public void Each_kind_of_tub_has_its_soak_length()
    {
        var settings = new BathhouseSettings { SmallSoakHours = 1, MediumSoakHours = 2, LargeSoakHours = 3, SpecialSoakHours = 4 };

        double[] lengths = [.. Enum.GetValues<TubKind>().Select(kind => BathhouseSystem.Length(kind, settings))];

        Assert.Equal([1, 2, 3, 4, 4], lengths);
    }

    [Fact]
    public void The_sidecar_keeps_the_kept_debuffs_and_the_counter()
    {
        var first = NewSystem();
        SimCommand[] commands =
        [
            new KeepDebuffCommand("bathhouse.test.poison", Keep: true) { Tick = 0 },
            new OpenCommand(false) { Tick = 0 },
            new PriceCommand(Service.Towel, 150) { Tick = 0 },
            new PriceCommand(Service.Massage, 200) { Tick = 0 },
        ];
        first.Inputs(null!, commands);
        var saved = Saved(first);

        var second = NewSystem();
        second.Read(new MemoryStream(saved));

        Assert.True(second.Keeps("bathhouse.test.poison"));
        Assert.Equal(saved, Saved(second));
    }

    [Fact]
    public void A_version_2_sidecar_reads_with_tea_and_massage_at_full_price()
    {
        var old = NewSystem();
        old.Read(new MemoryStream(Version2(open: false, bath: 75, towel: 150, soap: 200)));

        var now = NewSystem();
        SimCommand[] commands =
        [
            new OpenCommand(false) { Tick = 0 },
            new PriceCommand(Service.Bath, 75) { Tick = 0 },
            new PriceCommand(Service.Towel, 150) { Tick = 0 },
            new PriceCommand(Service.Soap, 200) { Tick = 0 },
        ];
        now.Inputs(null!, commands);

        Assert.Equal(Saved(now), Saved(old));
    }

    /// <summary>
    /// A version 2 sidecar with no debuffs, water, soaks, groups or visits, the next group at hour 0 and no complaints yet.
    /// </summary>
    static byte[] Version2(bool open, int bath, int towel, int soap)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        int[] header = [2, 0, 0, 0];
        foreach (int value in header) w.Write(value);

        w.Write(open);
        int[] percents = [bath, towel, soap];
        foreach (int percent in percents) w.Write(percent);

        w.Write(0.0);
        int[] rest = [0, -1, 0, 0, 0];
        foreach (int value in rest) w.Write(value);

        w.Flush();
        return stream.ToArray();
    }

    /// <summary>
    /// A system over empty population data.
    /// </summary>
    static BathhouseSystem NewSystem() => new(RngPurpose.Test, new PopulationData { Db = new GameDatabase(), Sites = [], Factions = [] });

    /// <summary>
    /// The system's sidecar bytes.
    /// </summary>
    static byte[] Saved(BathhouseSystem system)
    {
        using var stream = new MemoryStream();
        system.Write(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// Registers a test effect once per test run (the registry is the process's).
    /// </summary>
    static StatusEffect Register(StatusEffect effect)
    {
        if (StatusEffects.Find(effect.Id) is { } known) return known;

        StatusEffects.Add(effect);
        return effect;
    }

    /// <summary>
    /// The mod's clips go to every race on the game's human skeletons: the game's human bodies (not the Hive Queen's) and bodies fitted onto them
    /// in any mod's items/races, never an animal's. Catches a Kenshi Races character (Matthew's Feck, 2026-11-29) scrubbing or bathing without
    /// its clip.
    /// </summary>
    [Theory]
    [InlineData(@"data\character\meshes\human_male.mesh", true)]
    [InlineData(@".\data\character\meshes\Stick_person.mesh", true)]
    [InlineData(@"data\character\meshes\hive_queen.mesh", false)]
    [InlineData(@".\mods\KenshiRaces\items\races\crevan_male.mesh", true)]
    [InlineData(@".\mods\Someone\items\races\owl.mesh", true)]
    [InlineData(@"data\animal\garru\garru.mesh", false)]
    [InlineData("", false)]
    public void Clips_link_to_every_race_on_the_human_skeletons(string maleMesh, bool linked)
    {
        Assert.Equal(linked, AnimationRecords.OnHumanSkeleton(maleMesh));
    }

    [Fact]
    public void Bathers_hold_their_own_fraction_of_a_second_before_kneeling_in()
    {
        var delays = Enumerable.Range(0, 8).Select(slot => AnimationRecords.BathDelay((ulong)slot)).ToArray();

        Assert.All(delays, d => Assert.InRange(d, 0, AnimationRecords.MostBathDelay));
        Assert.Equal(delays.Length, delays.Distinct().Count());
        Assert.Equal(AnimationRecords.BathDelay(5), AnimationRecords.BathDelay(5));
    }

    [Fact]
    public void A_bather_kneels_in_once_then_washes_on_a_loop()
    {
        Assert.Equal((true, 0f), AnimationRecords.BathFrame(0));
        Assert.True(AnimationRecords.BathFrame(AnimationRecords.BathEnterSeconds / 2) is (true, 0.5f));

        var start = AnimationRecords.BathFrame(AnimationRecords.BathEnterSeconds);
        var again = AnimationRecords.BathFrame(AnimationRecords.BathEnterSeconds + 3 * AnimationRecords.BathWashSeconds);
        Assert.False(start.Enter);
        Assert.Equal(0, start.Progress, 3);
        Assert.False(again.Enter);
        Assert.Equal(0, again.Progress % 1, 2);
        Assert.InRange(AnimationRecords.BathFrame(1000).Progress, 0, 1);
    }

    [Fact]
    public void A_scrubber_scrubs_the_floor_on_a_loop()
    {
        Assert.Equal(0, AnimationRecords.ScrubFrame(0));
        Assert.Equal(0.5f, AnimationRecords.ScrubFrame(AnimationRecords.FloorScrubSeconds / 2), 3);
        Assert.Equal(0, AnimationRecords.ScrubFrame(4 * AnimationRecords.FloorScrubSeconds) % 1, 2);
        Assert.InRange(AnimationRecords.ScrubFrame(1000), 0, 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.0001)]
    [InlineData(TubCare.ScrubHours)]
    [InlineData(TubCare.MopHours)]
    public void A_scrub_lasts_whole_loops_of_the_floor_scrub_and_never_less_than_asked_or_one_loop(double hours)
    {
        double loop = AnimationRecords.FloorScrubSeconds / World.SecondsPerGameHour;
        double scrub = AnimationRecords.WholeScrubs(hours);

        Assert.True(scrub >= hours);
        Assert.True(scrub >= loop - 1e-12);
        Assert.True(scrub < Math.Max(hours, loop) + loop);
        Assert.Equal(Math.Round(scrub / loop), scrub / loop, 6);
    }

    [Fact]
    public void Each_clip_has_a_disabled_technique_and_is_in_both_skeleton_files()
    {
        var techniques = AnimationRecords.Build().Where(r => r.RecordType == FcsRecordType.CombatTechnique).ToList();
        string[] clips = [AnimationRecords.TeaSitClip, AnimationRecords.BathEnterClip, AnimationRecords.BathWashClip, AnimationRecords.FloorScrubClip];

        Assert.Equal(clips, techniques.Select(t => t.Strings["anim name"]));
        Assert.All(techniques, t => Assert.True(t.Bools["disabled"]));
        foreach (string file in new[] { "bathhouse_male.skeleton", "bathhouse_female.skeleton" })
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(RepoRoot(), "Bathhouse", "items", "animations", file));
            Assert.All(clips, clip => Assert.True(bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(clip + "\n")) >= 0, $"{file} lacks {clip}"));
        }
    }

    /// <summary>
    /// The repository's root: the first folder above the test binaries that holds the mod's folder.
    /// </summary>
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "Bathhouse", "items"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Bathhouse/items");
    }
}
