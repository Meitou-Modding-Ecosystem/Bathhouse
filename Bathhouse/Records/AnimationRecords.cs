using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;

namespace Bathhouse.Records;

/// <summary>
/// The mod's animations (docs/bathhouse.md "Animations"): an ANIMATION_FILE naming the clips' files in items/animations (one per body skeleton),
/// linked to every race built on the game's human skeletons, and a disabled COMBAT_TECHNIQUE per clip, which the mod plays as a combat move
/// (disabled, so no fight ever picks it).
/// </summary>
public static class AnimationRecords
{
    /// <summary>
    /// The clip a customer sits at a tea table in (cross-legged on the floor; a 2.5 s loop).
    /// </summary>
    public const string TeaSitClip = "bathhouse_tea_sit";

    /// <summary>
    /// The clip a bather kneels into the water with (1.3 s, played once), and the washing clip it loops after it (6.37 s, its last key the first
    /// pose, so it repeats without a seam).
    /// </summary>
    public const string BathEnterClip = "bathhouse_bath_enter", BathWashClip = "bathhouse_bath_wash";

    /// <summary>
    /// The lengths in seconds of <see cref="BathEnterClip"/> and <see cref="BathWashClip"/>.
    /// </summary>
    public const float BathEnterSeconds = 1.3f, BathWashSeconds = 6.3667f;

    /// <summary>
    /// The clip a tub scrubber kneels and scrubs the floor in while it cleans a tub (a loop: its last 0.5 s eases into its first pose).
    /// </summary>
    public const string FloorScrubClip = "bathhouse_floor_scrub";

    /// <summary>
    /// The length in seconds of <see cref="FloorScrubClip"/>.
    /// </summary>
    public const float FloorScrubSeconds = 4.9667f;

    /// <summary>
    /// How far through <see cref="FloorScrubClip"/> (0 to 1) a scrubber is <paramref name="seconds"/> after it started scrubbing.
    /// </summary>
    public static float ScrubFrame(float seconds) => Math.Max(0, seconds) % FloorScrubSeconds / FloorScrubSeconds;

    /// <summary>
    /// <paramref name="hours"/> of scrubbing rounded up to whole <see cref="FloorScrubClip"/> loops, at least one: a scrub never ends mid-stroke.
    /// </summary>
    public static double WholeScrubs(double hours)
    {
        double loop = FloorScrubSeconds / World.SecondsPerGameHour;
        return Math.Max(1, Math.Ceiling(hours / loop - 1e-9)) * loop;
    }

    /// <summary>
    /// The longest a bather holds the kneel's first pose before kneeling in, in seconds (<see cref="BathDelay"/>).
    /// </summary>
    public const float MostBathDelay = 0.8f;

    /// <summary>
    /// How long a bather (by <see cref="Rng.Key(CharacterId)"/>) holds the kneel's first pose before kneeling in: a fixed share of
    /// <see cref="MostBathDelay"/> per character, so bathers who sit down together kneel and wash out of step.
    /// </summary>
    public static float BathDelay(ulong key)
    {
        ulong mixed = (key + 0x9E37_79B9_7F4A_7C15UL) * 0xBF58_476D_1CE4_E5B9UL;
        return (mixed >> 40) / (float)(1 << 24) * MostBathDelay;
    }

    /// <summary>
    /// Which bath clip plays <paramref name="seconds"/> after the bather sat down, and how far through it (0 to 1): the kneel once, then the wash
    /// looping until the soak ends.
    /// </summary>
    public static (bool Enter, float Progress) BathFrame(float seconds)
    {
        if (seconds < BathEnterSeconds) return (true, Math.Max(0, seconds) / BathEnterSeconds);

        return (false, (seconds - BathEnterSeconds) % BathWashSeconds / BathWashSeconds);
    }

    /// <summary>
    /// The clip files for male and female bodies (male_skeleton and female_skeleton bones); the game links them by bare name.
    /// </summary>
    const string MaleFile = @".\mods\Bathhouse\items\animations\bathhouse_male.skeleton",
        FemaleFile = @".\mods\Bathhouse\items\animations\bathhouse_female.skeleton";

    /// <summary>
    /// The folder of the game's human body meshes (humans, shek, hivers, skeletons, fishmen): every mesh in it uses male_skeleton or
    /// female_skeleton, except the Hive Queen's.
    /// </summary>
    const string HumanoidMeshes = "data/character/meshes/";

    /// <summary>
    /// The one mesh in <see cref="HumanoidMeshes"/> with a skeleton of its own.
    /// </summary>
    const string QueenMesh = "hive_queen.mesh";

    /// <summary>
    /// The folder fitted bodies sit in, in any mod: races fitted onto the game's human skeletons (Kenshi Races' convention, read from the data
    /// only: Bathhouse does not depend on Kenshi Races).
    /// </summary>
    const string FittedBodies = "/items/races/";

    /// <summary>
    /// The clips' techniques and the animation file.
    /// </summary>
    public static IEnumerable<FcsRecord> Build()
    {
        yield return Technique(Ids.TeaSitMove, "Bathhouse tea sit", TeaSitClip);
        yield return Technique(Ids.BathEnterMove, "Bathhouse bath enter", BathEnterClip);
        yield return Technique(Ids.BathWashMove, "Bathhouse bath wash", BathWashClip);
        yield return Technique(Ids.FloorScrubMove, "Bathhouse floor scrub", FloorScrubClip);

        var file = RecordKit.New(Ids.Animations, FcsRecordType.AnimationFile, "Bathhouse animations");
        file.Filenames["male animation"] = MaleFile;
        file.Filenames["female animation"] = FemaleFile;
        yield return file;
    }

    /// <summary>
    /// A disabled technique that plays one clip.
    /// </summary>
    static FcsRecord Technique(string id, string name, string clip)
    {
        var technique = RecordKit.New(id, FcsRecordType.CombatTechnique, name);
        technique.Strings["anim name"] = clip;
        technique.Bools["disabled"] = true;
        return technique;
    }

    /// <summary>
    /// Adds the animation file to the <c>animation files</c> of every race on the human skeletons loaded before Bathhouse
    /// (<see cref="OnHumanSkeleton"/>); returns how many. A race a mod below Bathhouse in the mod list adds does not get it.
    /// </summary>
    public static int LinkRaces(ModDataContext context)
    {
        var races = context.Data.OfType(FcsRecordType.Race).Where(r => OnHumanSkeleton(r.GetPath("male mesh"))).ToList();
        foreach (var race in races) context.Edit(race.StringId).References["animation files"] = [new FcsReference(Ids.Animations, 0, 0, 0)];
        return races.Count;
    }

    /// <summary>
    /// Whether a race whose <c>male mesh</c> is <paramref name="maleMesh"/> is on the game's human skeletons, so the clips' bones fit it: one of the
    /// game's human meshes (not the Hive Queen's), or a fitted body in some mod's <see cref="FittedBodies"/>.
    /// </summary>
    public static bool OnHumanSkeleton(string maleMesh)
    {
        string mesh = maleMesh.Replace('\\', '/').TrimStart('.', '/').ToLowerInvariant();
        bool human = mesh.StartsWith(HumanoidMeshes, StringComparison.Ordinal) && !mesh.EndsWith(QueenMesh, StringComparison.Ordinal);
        return human || mesh.Contains(FittedBodies, StringComparison.Ordinal);
    }
}
