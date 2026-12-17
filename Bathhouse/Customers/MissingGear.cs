using GutenStructure.Localisation;
using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// What a customer does on finding the clothes it took off for the bath gone (docs/bathhouse.md "Missing clothes").
/// </summary>
public enum GearReaction
{
    /// <summary>
    /// Blames bandits and pays for the visit as usual: the player got lucky.
    /// </summary>
    Bandits,

    /// <summary>
    /// Accuses the player: the visit's quality drops to 0, and its faction loses a complaint's relation and one point more.
    /// </summary>
    Accuse,

    /// <summary>
    /// Turns its squad against the player's people near it.
    /// </summary>
    Hostile,
}

/// <summary>
/// The roll of a customer's reaction to missing clothes, and its lines (the same for every kind; English only, as <see cref="Barks"/>).
/// </summary>
public static class MissingGear
{
    /// <summary>
    /// The chance of blaming bandits, and of blaming bandits or accusing; the rest turn hostile.
    /// </summary>
    public const float BanditsChance = 0.2f, AccuseChance = 0.8f;

    /// <summary>
    /// The roll's counter salt.
    /// </summary>
    const ulong Salt = 0x6EA2_0055;

    /// <summary>
    /// The lines for each reaction, in <see cref="GearReaction"/> order.
    /// </summary>
    static readonly string[][] Lines =
    [
        [ModText.Mark("My things are gone. Bandits, I bet. I'm leaving."), ModText.Mark("Someone cleaned out my locker. This town is crawling with thieves.")],
        [ModText.Mark("Where are my clothes? You took them, didn't you!"), ModText.Mark("Thief! You run a bathhouse to rob your guests!")],
        [ModText.Mark("Give my gear back or bleed for it!"), ModText.Mark("Thieves! Get them!")],
    ];

    /// <summary>
    /// The reaction a draw in [0, 1) picks: <see cref="BanditsChance"/> bandits, up to <see cref="AccuseChance"/> an accusation, else hostile.
    /// </summary>
    public static GearReaction Pick(float draw) =>
        draw < BanditsChance
            ? GearReaction.Bandits
            : draw < AccuseChance
                ? GearReaction.Accuse
                : GearReaction.Hostile;

    /// <summary>
    /// The customer's reaction, from the world's deterministic random numbers.
    /// </summary>
    public static GearReaction Roll(World world, CharacterId who, RngPurpose purpose) =>
        Pick(Rng.Float(Rng.Hash(world.Seed, Rng.Key(who), purpose, Salt ^ (ulong)world.Tick)));

    /// <summary>
    /// The customer says one of the reaction's lines.
    /// </summary>
    public static void Say(World world, CharacterId who, GearReaction reaction, RngPurpose purpose)
    {
        var choices = Lines[(int)reaction];
        float roll = Rng.Float(Rng.Hash(world.Seed, Rng.Key(who), purpose, ~Salt ^ (ulong)world.Tick));
        world.Bark(who, ModText.Get(choices[(int)(roll * choices.Length) % choices.Length]));
    }
}
