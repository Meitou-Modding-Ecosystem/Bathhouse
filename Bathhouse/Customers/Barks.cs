using GutenStructure.Localisation;
using Meitou.Simulation;

namespace Bathhouse.Customers;

/// <summary>
/// The moments a customer says something (docs/bathhouse.md "Barks").
/// </summary>
public enum BarkEvent
{
    /// <summary>
    /// Getting into a tub.
    /// </summary>
    InTub,

    /// <summary>
    /// The water went cold.
    /// </summary>
    Cold,

    /// <summary>
    /// Leaving unhappy, without paying.
    /// </summary>
    Complaint,

    /// <summary>
    /// Leaving happy after paying.
    /// </summary>
    Happy,

    /// <summary>
    /// Turned away by the price.
    /// </summary>
    Pricey,

    /// <summary>
    /// Picking a fight.
    /// </summary>
    Fight,

    /// <summary>
    /// A resident coming in after work (townsfolk only).
    /// </summary>
    Relax,
}

/// <summary>
/// The customers' lines, per kind and event (two each, picked by the world's deterministic random numbers), translated when said
/// (GutenStructure docs/translations.md).
/// </summary>
public static class Barks
{
    /// <summary>
    /// The roll's counter salt.
    /// </summary>
    const ulong Salt = 0xBA2C_5A75;

    /// <summary>
    /// Every kind's lines by event, in <see cref="BarkEvent"/> order; only townsfolk have <see cref="BarkEvent.Relax"/>.
    /// </summary>
    static readonly Dictionary<string, string[][]> Lines = new()
    {
        ["drifters"] =
        [
            [ModText.Mark("Hot water. Haven't seen that in years."), ModText.Mark("Don't mind the dust, it comes off eventually.")],
            [ModText.Mark("Cold as the road. Figures."), ModText.Mark("I could've stayed outside for this.")],
            [ModText.Mark("Not paying for a puddle."), ModText.Mark("Worse than sleeping rough.")],
            [ModText.Mark("Worth every cat. Almost."), ModText.Mark("I feel like a new drifter.")],
            [ModText.Mark("That much? I'll wash in a ditch."), ModText.Mark("You charge nobles' prices to drifters?")],
            [ModText.Mark("You think I won't fight for my cats?"), ModText.Mark("Right, that's it!")],
        ],
        ["traders"] =
        [
            [ModText.Mark("Ah, a civilised end to a long route."), ModText.Mark("Mind the ledgers, they're waterproof. Mostly.")],
            [ModText.Mark("Lukewarm. I'll note that in my accounts."), ModText.Mark("The water's colder than my margins.")],
            [ModText.Mark("Unacceptable value. I'll tell the Guild."), ModText.Mark("I've had better service from a cage.")],
            [ModText.Mark("Good trade. I'll be back."), ModText.Mark("A fair price for honest steam.")],
            [ModText.Mark("I know a markup when I see one."), ModText.Mark("The Guild would never pay that.")],
            [ModText.Mark("Guards! Er, my guards!"), ModText.Mark("You'll regret cheating a trader.")],
        ],
        ["hunters"] =
        [
            [ModText.Mark("Washing off the last bounty."), ModText.Mark("Quiet. I'm off duty.")],
            [ModText.Mark("Cold water. Like the trail."), ModText.Mark("This is a cold case now.")],
            [ModText.Mark("No pay for a cold soak."), ModText.Mark("I've collected on less.")],
            [ModText.Mark("Clean hands, clean conscience."), ModText.Mark("That earned its price.")],
            [ModText.Mark("Your price has a bounty on it."), ModText.Mark("Too rich for a working hunter.")],
            [ModText.Mark("You're worth more to me dead."), ModText.Mark("Wrong person to cheat.")],
        ],
        ["shek"] =
        [
            [ModText.Mark("A warrior's rest. I accept it."), ModText.Mark("Hot enough to temper a blade.")],
            [ModText.Mark("Cold water is for the weak!"), ModText.Mark("Is this a test of endurance?")],
            [ModText.Mark("There is no honour in this bath."), ModText.Mark("The Shek do not pay for shame.")],
            [ModText.Mark("Good. My horns feel lighter."), ModText.Mark("A fine soak. Kral would approve.")],
            [ModText.Mark("You haggle like a Holy Nation priest."), ModText.Mark("Too much. Fight me for a discount?")],
            [ModText.Mark("Draw your weapons!"), ModText.Mark("Finally, a proper welcome!")],
        ],
        ["skeletons"] =
        [
            [ModText.Mark("Oil temperature nominal."), ModText.Mark("Lubrication cycle started.")],
            [ModText.Mark("Warning: coolant cold."), ModText.Mark("Joints seizing.")],
            [ModText.Mark("Service below specification."), ModText.Mark("Filing a fault report.")],
            [ModText.Mark("Systems refreshed."), ModText.Mark("Rust levels reduced. Thank you.")],
            [ModText.Mark("Cost exceeds value. Declined."), ModText.Mark("Pricing error detected.")],
            [ModText.Mark("Hostile mode engaged."), ModText.Mark("Threat response initiated.")],
        ],
        ["crabs"] =
        [
            [ModText.Mark("Into the pot with me, then!"), ModText.Mark("Boil me gently, friend.")],
            [ModText.Mark("Not even hot enough to cook a crab."), ModText.Mark("This pot's gone cold.")],
            [ModText.Mark("Raw service. Like the meat."), ModText.Mark("We'll eat better than we bathed.")],
            [ModText.Mark("Cooked to perfection!"), ModText.Mark("Red as a crab. Lovely.")],
            [ModText.Mark("Pay that? Snip snip."), ModText.Mark("We raid for less.")],
            [ModText.Mark("Claws out!"), ModText.Mark("Crab rave, lads!")],
        ],
        ["nobles"] =
        [
            [ModText.Mark("Adequate. Barely."), ModText.Mark("The steam is acceptable.")],
            [ModText.Mark("Tepid! How dare you."), ModText.Mark("My servants run hotter baths.")],
            [ModText.Mark("I've never been so insulted."), ModText.Mark("You'll hear from my lawyers.")],
            [ModText.Mark("Exquisite. Do keep it up."), ModText.Mark("My compliments to the boiler.")],
            [ModText.Mark("A peasant's bath at a lord's price?"), ModText.Mark("Not worth my coin.")],
            [ModText.Mark("Guards, teach this rabble manners!"), ModText.Mark("Seize them!")],
        ],
        ["cannibals"] =
        [
            [ModText.Mark("Soft meat stews best."), ModText.Mark("Warm, like the feast.")],
            [ModText.Mark("Cold meat. Bad meat."), ModText.Mark("No fire, no feast.")],
            [ModText.Mark("Not good. Eat the keeper."), ModText.Mark("Bad bath. Hungry.")],
            [ModText.Mark("Good stew-bath."), ModText.Mark("Warm and full.")],
            [ModText.Mark("Too much. Eat instead."), ModText.Mark("Coins? Meat.")],
            [ModText.Mark("Meat!"), ModText.Mark("Feast time!")],
        ],
        [Residents.Kind] =
        [
            [ModText.Mark("Ahh. That's the day washed off."), ModText.Mark("My back has been waiting for this all shift.")],
            [ModText.Mark("Cold? After the day I've had?"), ModText.Mark("I get colder water at home.")],
            [ModText.Mark("I work all day for this? No."), ModText.Mark("Not spending my wages on that.")],
            [ModText.Mark("Worth the wages. See you tomorrow."), ModText.Mark("I feel human again.")],
            [ModText.Mark("That's half a day's pay!"), ModText.Mark("I'll wash at the well, thanks.")],
            [ModText.Mark("Don't push me, I've had a long day!"), ModText.Mark("That's it, I'm done being polite!")],
            [ModText.Mark("Long day. Time to relax with a hot bath."), ModText.Mark("Shift's over. I've earned a good soak.")],
        ],
    };

    /// <summary>
    /// The customer says one of its kind's lines for the event.
    /// </summary>
    public static void Say(World world, CharacterId who, string kind, BarkEvent what, RngPurpose purpose)
    {
        if (!Lines.TryGetValue(kind, out var lines) || (int)what >= lines.Length) return;

        var choices = lines[(int)what];
        float roll = Rng.Float(Rng.Hash(world.Seed, Rng.Key(who), purpose, Salt ^ (ulong)world.Tick));
        world.Bark(who, ModText.Get(choices[(int)(roll * choices.Length) % choices.Length]));
    }

    /// <summary>
    /// Whether every kind has lines for every event up to <see cref="BarkEvent.Fight"/>, and townsfolk for every event (for the tests).
    /// </summary>
    public static bool Complete() =>
        CustomerTypes.All.All(t => Lines.TryGetValue(t.Key, out var l) && l.Length == Events(t.Key) && l.All(e => e.Length > 0));

    /// <summary>
    /// How many events a kind has lines for.
    /// </summary>
    static int Events(string kind) => kind == Residents.Kind ? Enum.GetValues<BarkEvent>().Length : (int)BarkEvent.Fight + 1;
}
