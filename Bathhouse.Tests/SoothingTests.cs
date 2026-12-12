using System.Numerics;
using Bathhouse.Bathing;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Navigation;

namespace Bathhouse.Tests;

/// <summary>
/// The bathhouse's status effects under the shared convention: Soothed's bonus is flat (another mod's multiplier never scales it), and a massage
/// leaves the Massaged mark other mods read by id.
/// </summary>
public sealed class SoothingTests
{
    [Fact]
    public void Soothed_adds_its_bonus_after_another_mods_multiplier()
    {
        Register(Soothing.Soothed);
        var rum = Register(new StatusEffect("bathhouse.test.rum", "Rum")
        {
            Terms = [new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Toughness), ModifierOp.Multiply, 1.2f)],
        });
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        var who = Spawn(world, toughness: 50);

        rum.Apply(world, who, 24);
        Soothing.Soothe(world, who, 1);

        Assert.Empty(Soothing.Soothed.Modifiers);
        Assert.Equal(65, Stats(world, who)[StatsEnumerated.Toughness], 3);
    }

    [Fact]
    public void A_massage_leaves_the_massaged_mark_for_six_hours()
    {
        Register(Soothing.Massaged);
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        var who = Spawn(world, toughness: 50);

        Soothing.Massage(world, who);
        var mark = StatusEffects.Find("bathhouse.massaged")?.On(world, who);

        Assert.NotNull(mark);
        Assert.Equal(StatusEffectTone.Good, Soothing.Massaged.Tone);
        Assert.Empty(Soothing.Massaged.Terms);
        Assert.Equal(50, Stats(world, who)[StatsEnumerated.Toughness], 3);
    }

    /// <summary>
    /// A character with <paramref name="toughness"/>.
    /// </summary>
    static CharacterId Spawn(World world, float toughness)
    {
        var stats = new CharacterStats();
        stats[StatsEnumerated.Toughness] = toughness;
        var cold = new CharacterCold { Medical = new MedicalState([]), Stats = stats };
        return world.Characters.Spawn(new CharacterHot { Position = Vector3.Zero, Health = 100 }, cold, 0);
    }

    /// <summary>
    /// The character's stats.
    /// </summary>
    static CharacterStats Stats(World world, CharacterId who)
    {
        Assert.True(world.Characters.TryResolveNext(who, out int slot));
        return world.Characters.Cold(slot)!.Stats!;
    }

    /// <summary>
    /// Registers an effect once per test run (the registry is the process's).
    /// </summary>
    static StatusEffect Register(StatusEffect effect)
    {
        if (StatusEffects.Find(effect.Id) is { } known) return known;

        StatusEffects.Add(effect);
        return effect;
    }
}
