using GutenStructure.Localisation;

namespace Bathhouse.Customers;

/// <summary>
/// A kind of customer (docs/bathhouse.md "Customers"): the squad template and faction a group is spawned from (empty for a kind no faction sends
/// yet), its price tolerance (times the suggested price it pays without a second thought; its demand on service rises with it), whether it is rowdy
/// (twice the fight chance) and the rank the bathhouse needs before it comes (<see cref="Standing"/>; rank 1 kinds are the everyday pool).
/// </summary>
public sealed record CustomerType(string Key, string Name, string Template, string Faction, float Tolerance, bool Rowdy, int Reputation)
{
    /// <summary>
    /// Whether the mod can send a group of this kind now.
    /// </summary>
    public bool Spawnable => Template.Length > 0;

    /// <summary>
    /// The least visit quality this kind leaves without complaining: a quarter of its tolerance (drifters and traders 0.25, nobles 0.5).
    /// </summary>
    public float Demand => Tolerance / 4;
}

/// <summary>
/// The customer kinds. Only factions not hostile to the player are sent until the guest truce lands; skeletons, crab raiders, nobles and cannibals
/// have lines and tolerances but no source until their factions are added. Townsfolk are never sent: they are Fiefdom's residents, who walk in
/// (<see cref="Residents"/>).
/// </summary>
public static class CustomerTypes
{
    /// <summary>
    /// Every kind, the spawnable ones first.
    /// </summary>
    public static readonly IReadOnlyList<CustomerType> All =
    [
        new("drifters", ModText.Mark("Drifters"), "3950-gamedata.base", "51707-rebirth.mod", 1.0f, false, 1),
        new("traders", ModText.Mark("Traders"), "1161-gamedata.base", "1088-gamedata.base", 1.0f, false, 1),
        new("hunters", ModText.Mark("Bounty hunters"), "5337-gamedata.base", "14508-gamedata.base", 1.0f, false, 2),
        new("shek", ModText.Mark("Shek"), "51336-rebirth.mod", "11624-Dialogue (10).mod", 1.0f, true, 2),
        new("skeletons", ModText.Mark("Skeletons"), "", "", 1.2f, false, 3),
        new("crabs", ModText.Mark("Crab raiders"), "", "", 1.0f, true, 3),
        new("nobles", ModText.Mark("Nobles"), "", "", 2.0f, false, 3),
        new("cannibals", ModText.Mark("Cannibals"), "", "", 1.5f, true, 3),
        new(Residents.Kind, ModText.Mark("Townsfolk"), "", "", 1.0f, false, 1),
    ];

    /// <summary>
    /// The kind with a key; null for none.
    /// </summary>
    public static CustomerType? Find(string key) => All.FirstOrDefault(t => t.Key == key);
}
