using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Bathhouse.Bathing;

/// <summary>
/// What a soak or a massage does for the guest (docs/bathhouse.md "Soothed and debuffs"): the Soothed buff and the Massaged effect, and every Bad
/// status effect of any mod cleared but those the player keeps. Vanilla has no status effects (injuries and hunger are not effects), so this clears
/// only mods' effects. Bonuses are flat Add terms, which the modifier set adds after every scale and multiply, so another mod's multiplier never
/// scales them; other mods (a sleep mod) find both by their ids, which stay as they are.
/// </summary>
public static class Soothing
{
    /// <summary>
    /// The Soothed buff: a little tougher and fitter for a few days. A fresh soak starts its time again.
    /// </summary>
    public static readonly StatusEffect Soothed = new("bathhouse.soothed", ModText.Get("Soothed"))
    {
        Description = ModText.Get("Fresh from a hot bath: a little tougher and lighter on the feet."),
        Tone = StatusEffectTone.Good,
        Stacking = StatusEffectStacking.Refresh,
        Terms =
        [
            new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Toughness), ModifierOp.Add, 5),
            new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Athletics), ModifierOp.Add, 5),
        ],
    };

    /// <summary>
    /// The game hours the Massaged effect lasts.
    /// </summary>
    public const double MassagedHours = 6;

    /// <summary>
    /// The Massaged effect, after a full massage: no stat change of its own, a mark other mods can read (a sleep mod restores rest by it). A fresh
    /// massage starts its time again.
    /// </summary>
    public static readonly StatusEffect Massaged = new("bathhouse.massaged", ModText.Get("Massaged"))
    {
        Description = ModText.Get("Kneaded loose on a massage bed: the aches of the road are gone for now."),
        Tone = StatusEffectTone.Good,
        Stacking = StatusEffectStacking.Refresh,
    };

    /// <summary>
    /// The registered effects whose tone is Bad, in registration order: what a soak clears and the debuff list offers.
    /// </summary>
    public static IEnumerable<StatusEffect> Debuffs => StatusEffects.All.Where(e => e.Tone == StatusEffectTone.Bad);

    /// <summary>
    /// Gives the bather the Soothed buff for <paramref name="days"/> game days.
    /// </summary>
    public static void Soothe(World world, CharacterId who, int days) => Soothed.Apply(world, who, days * 24.0);

    /// <summary>
    /// Gives the guest the Massaged effect for <see cref="MassagedHours"/>.
    /// </summary>
    public static void Massage(World world, CharacterId who) => Massaged.Apply(world, who, MassagedHours);

    /// <summary>
    /// Removes the bather's Bad effects but those in <paramref name="kept"/>; returns how many it removed.
    /// </summary>
    public static int Clear(World world, CharacterId who, IReadOnlySet<string> kept)
    {
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot)?.Stats is not { } stats) return 0;

        var clear = Cleared(stats.EffectsOrNull?.All.Select(e => e.Id) ?? [], kept);
        foreach (var effect in clear) effect.Remove(world, who);
        return clear.Count;
    }

    /// <summary>
    /// The registered Bad effects among <paramref name="held"/> that are not kept, in the order held.
    /// </summary>
    public static List<StatusEffect> Cleared(IEnumerable<string> held, IReadOnlySet<string> kept) =>
        [.. held.Select(StatusEffects.Find).OfType<StatusEffect>().Where(e => e.Tone == StatusEffectTone.Bad && !kept.Contains(e.Id))];
}
