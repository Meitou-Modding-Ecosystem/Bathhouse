using Meitou.Simulation.Bodies;

namespace Bathhouse.Tests;

/// <summary>
/// The test classes that register status effects. The engine's registry is the process's and its add is not safe across threads, so classes in
/// this collection run one at a time: run in parallel, one class's add could drop the other's effect.
/// </summary>
[CollectionDefinition(Name)]
public sealed class StatusEffectRegistry
{
    /// <summary>
    /// The collection's name.
    /// </summary>
    public const string Name = "Status effect registry";

    /// <summary>
    /// Registers <paramref name="effect"/> once per test run and returns the registered effect with its id.
    /// </summary>
    public static StatusEffect Register(StatusEffect effect)
    {
        if (StatusEffects.Find(effect.Id) is { } known) return known;

        StatusEffects.Add(effect);
        return effect;
    }
}
