using Bathhouse.Records;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;

namespace Bathhouse.Tests;

/// <summary>
/// What the benches draw for a Bathhouse Robe (docs/bathhouse.md "Records"), by the game's own recipe rule over invented stand-ins for the game's
/// records, so it is checked without a game install too. <see cref="RecordTests"/> asks the same of the installed game.
/// </summary>
public sealed class RobeRecipeTests
{
    const string ClothingBench = "2929-gamedata.base", ClothingCrafting = "2931-gamedata.base", Shirt = "shirt", Fabrics = CraftBench.Fabrics;

    [Fact]
    public void The_clothing_bench_makes_a_robe_from_one_fabrics()
    {
        Assert.Equal([(Fabrics, 1)], Drawn(WithMod(), ClothingCrafting, Ids.Robe));
    }

    [Fact]
    public void The_robe_leaves_the_clothing_benchs_other_clothes_at_their_cost()
    {
        var before = Drawn(Game(), ClothingCrafting, Shirt);

        Assert.Equal([(Fabrics, 1)], before);
        Assert.Equal(before, Drawn(WithMod(), ClothingCrafting, Shirt));
    }

    [Theory]
    [InlineData(Ids.Robe, Ids.DirtyRobe)]
    [InlineData(Ids.Towel, Ids.DirtyTowel)]
    public void The_washing_machine_washes_a_dirty_one_with_a_quarter_of_a_soap_in_an_hour(string clean, string dirty)
    {
        var game = WithMod();

        Assert.Equal([(dirty, 1), (Ids.Soap, 0.25f)], Drawn(game, Ids.WasherWork, clean));
        Assert.Equal(1, Recipe(game, Ids.WasherWork, clean).Hours);
    }

    /// <summary>
    /// The items and amounts a bench of functionality <paramref name="work"/> draws for one <paramref name="item"/>.
    /// </summary>
    static IEnumerable<(string Item, float Amount)> Drawn(GameDatabase game, string work, string item) =>
        Recipe(game, work, item).Inputs.Select(i => (i.Item, i.PerItem));

    static CraftRecipe Recipe(GameDatabase game, string work, string item)
    {
        var function = game.Find(work)!;
        var bench = CraftBench.From(game, function)!;
        var consumes = function.GetReferences("consumes")
            .Select(c => new RecipeInput(c.TargetStringId, c.Values.Value0, c.Values.Value1 * 0.01f))
            .ToList();
        return bench.Recipe(game, GameConstants.Default, bench.Options.Single(o => o.Item == item), consumes);
    }

    /// <summary>
    /// The stand-in game with the mod's items, washing machine and clothing bench change.
    /// </summary>
    static GameDatabase WithMod()
    {
        var game = Game();
        var file = new FcsFile();
        file.Records.AddRange([.. ItemRecords.Build(game), MachineRecords.WasherWork(game), .. CraftRecords.Build(game)]);
        game.Apply(file, Ids.FileName);
        return game;
    }

    /// <summary>
    /// The game's records the mod copies its items, robe and washing machine from, and its clothing bench: one Fabrics section, making a shirt.
    /// </summary>
    static GameDatabase Game()
    {
        var file = new FcsFile();
        string[] items = [Fabrics, "43959-rebirth.mod", "42309-changes_otto.mod", "42319-changes_otto.mod", "42316-changes_otto.mod"];
        file.Records.AddRange(items.Select(i => Record(i, FcsRecordType.Item)));
        file.Records.AddRange([Clothing(Shirt), Clothing("2189-gamedata.base"), Bench("43954-rebirth.mod")]);

        var clothing = Bench(ClothingCrafting);
        RecordKit.Links(clothing, "consumes", (Fabrics, 5, 100));
        RecordKit.Links(clothing, "armour crafts", (Shirt, 0, 0));
        var building = Record(ClothingBench, FcsRecordType.Building);
        RecordKit.Links(building, "functionality", (ClothingCrafting, 0, 0));
        file.Records.AddRange([clothing, building]);

        var game = new GameDatabase();
        game.Apply(file, "gamedata.base");
        return game;
    }

    static FcsRecord Record(string id, FcsRecordType type) => new() { StringId = id, Flags = 0x10, Name = id, RecordType = type };

    /// <summary>
    /// A piece of clothing over the arms, stomach and chest, of a total coverage of 100.
    /// </summary>
    static FcsRecord Clothing(string id)
    {
        var record = Record(id, FcsRecordType.Armour);
        RecordKit.Links(record, "part coverage", ("left-arm", 20, 0), ("right-arm", 20, 0), ("stomach", 20, 0), ("101-gamedata.quack", 27, 0));
        return record;
    }

    /// <summary>
    /// A crafting bench's functionality.
    /// </summary>
    static FcsRecord Bench(string id)
    {
        var record = Record(id, FcsRecordType.BuildingFunctionality);
        record.Ints["function"] = CraftBench.CraftingFunction;
        return record;
    }
}
