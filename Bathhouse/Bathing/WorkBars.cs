using GutenStructure.Localisation;
using Meitou.Simulation;

namespace Bathhouse.Bathing;

/// <summary>
/// The floating bars over the player's people at bathhouse work (docs/bathhouse.md "Work bars"; engine <c>CharacterCold.ModTaskBar</c>, the bar
/// the game draws over a character picking a lock): a bather soaking, a massage attendant at work and a scrubber at a tub. Set after each serial
/// check from what the check worked out; a bar set at the last check and not now is taken off, but only while it is still this mod's (another
/// mod may have set its own since). Display only: not saved, set again by the first check after a load.
/// </summary>
public sealed class WorkBars
{
    /// <summary>
    /// A bather's caption.
    /// </summary>
    public static readonly string Bathing = ModText.Mark("Bathing");

    /// <summary>
    /// A massage attendant's caption.
    /// </summary>
    public static readonly string Massaging = ModText.Mark("Massaging");

    /// <summary>
    /// A tub scrubber's caption.
    /// </summary>
    public static readonly string Scrubbing = ModText.Mark("Scrubbing");

    /// <summary>
    /// A blood bath scrubber's caption.
    /// </summary>
    public static readonly string Mopping = ModText.Mark("Mopping");

    /// <summary>
    /// The bars set at the last check, by character.
    /// </summary>
    Dictionary<CharacterId, TaskBar> _shown = [];

    /// <summary>
    /// A bar captioned <paramref name="caption"/> filled by <paramref name="progress"/> (clamped to 0..1).
    /// </summary>
    public static TaskBar Bar(string caption, double progress) => new(ModText.Get(caption), (float)Math.Clamp(progress, 0, 1));

    /// <summary>
    /// Shows <paramref name="bars"/> (the last one for a character wins) and takes off this mod's bars of characters no longer in them.
    /// </summary>
    public void Show(World world, IEnumerable<(CharacterId Who, TaskBar Bar)> bars)
    {
        var next = new Dictionary<CharacterId, TaskBar>();
        foreach (var (who, bar) in bars) next[who] = bar;

        foreach (var (who, bar) in _shown)
        {
            if (!next.ContainsKey(who) && Cold(world, who) is { } cold && cold.ModTaskBar == bar) cold.ModTaskBar = null;
        }

        foreach (var (who, bar) in next)
        {
            if (Cold(world, who) is { } cold) cold.ModTaskBar = bar;
        }

        _shown = next;
    }

    /// <summary>
    /// The character's cold data while it is in the world; null once it is gone.
    /// </summary>
    static CharacterCold? Cold(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot) : null;
}
