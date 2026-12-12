using Bathhouse.Customers;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace Bathhouse.Tests;

/// <summary>
/// The buildings another mod's decorating research unlocks count as decorations, read from the data by the research's name.
/// </summary>
public sealed class DecorationResearchTests
{
    [Fact]
    public void The_decorating_researchs_buildings_count_and_nothing_else()
    {
        var file = new FcsFile();
        file.Records.Add(Building("1-test.mod", "Potted Cactus"));
        file.Records.Add(Building("2-test.mod", "Rug"));
        file.Records.Add(Building("3-test.mod", "Forge"));
        file.Records.Add(Research("4-test.mod", "  interior decorating items and HOUSEPLANTS ", "1-test.mod", "2-test.mod", "99-missing.mod"));
        file.Records.Add(Research("5-test.mod", "Smithing", "3-test.mod"));
        var data = new GameDatabase();
        data.Apply(file, "test.mod");

        var unlocked = Decorations.Unlocks(data);

        Assert.Equal(["1-test.mod", "2-test.mod"], unlocked.Order());
        Assert.Empty(Decorations.Unlocks(new GameDatabase()));
    }

    /// <summary>
    /// A building record.
    /// </summary>
    static FcsRecord Building(string id, string name) => new() { Type = (int)FcsRecordType.Building, StringId = id, Name = name };

    /// <summary>
    /// A research record unlocking <paramref name="buildings"/>.
    /// </summary>
    static FcsRecord Research(string id, string name, params string[] buildings)
    {
        var record = new FcsRecord { Type = (int)FcsRecordType.Research, StringId = id, Name = name };
        record.References["enable buildings"] = [.. buildings.Select(b => new FcsReference(b, 0, 0, 0))];
        return record;
    }
}
