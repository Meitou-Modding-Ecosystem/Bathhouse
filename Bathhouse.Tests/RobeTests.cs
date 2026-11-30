using Bathhouse.Bathing;
using Bathhouse.Records;
using Meitou.Data.Characters;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace Bathhouse.Tests;

/// <summary>
/// Changing for the bath (docs/bathhouse.md "Robes"): shirt, body armour, trousers and boots come off into the bather's own grid, else a locker,
/// and go back on after the soak; the backpack, headgear and belt stay on, and so does a robe.
/// </summary>
public sealed class RobeTests
{
    [Fact]
    public void A_bather_takes_off_shirt_armour_trousers_and_boots_and_keeps_its_backpack_hat_and_belt()
    {
        var root = new Inventory(10, 10);
        WearAll(root, AttachSlot.Shirt, AttachSlot.Body, AttachSlot.Legs, AttachSlot.Boots, AttachSlot.Hat, AttachSlot.Belt);
        root.Items.Add(Piece("bag", AttachSlot.Backpack, 2, 2, "backpack_attach"));

        int taken = Robes.Strip(root, [], "7");

        Assert.Equal(4, taken);
        var worn = root.Items.Where(i => InventoryCommands.IsEquipmentSection(i.Section)).Select(i => i.Section).Order();
        Assert.Equal(["backpack_attach", "belt", "head"], worn);
        Assert.All(root.Items.Where(i => i.Section == "main"), i => Assert.StartsWith("bathhouse.stowed|7|", i.ModTag));
    }

    [Fact]
    public void Pieces_go_back_on_after_the_soak_with_their_own_marks()
    {
        var root = new Inventory(10, 10);
        WearAll(root, AttachSlot.Shirt, AttachSlot.Body, AttachSlot.Legs, AttachSlot.Boots);
        root.Items.Single(i => i.Section == "boots").ModTag = "other.mod";
        Robes.Strip(root, [], "7");

        Robes.Dress(root, [], "7", null, _ => Assert.Fail("nothing should drop"));

        Assert.Equal(["armour", "boots", "legs", "shirt"], root.Items.Select(i => i.Section).Order());
        Assert.Equal("other.mod", root.Items.Single(i => i.Section == "boots").ModTag);
        Assert.All(root.Items.Where(i => i.Section != "boots"), i => Assert.Equal("", i.ModTag));
    }

    [Fact]
    public void Gear_that_does_not_fit_the_bathers_inventory_goes_to_a_locker_and_comes_back_from_it()
    {
        var root = new Inventory(1, 1);
        var locker = new Inventory(8, 8);
        WearAll(root, AttachSlot.Body, AttachSlot.Boots);

        Robes.Strip(root, [locker], "7");

        Assert.DoesNotContain(root.Items, i => i.Section is "armour" or "boots");
        Assert.Contains(locker.Items, i => i.Record == "armour-piece");

        Robes.Dress(root, [locker], "7", null, _ => Assert.Fail("nothing should drop"));

        Assert.Empty(locker.Items);
        Assert.Equal(["armour", "boots"], root.Items.Select(i => i.Section).Order());
    }

    [Fact]
    public void A_worn_robe_stays_on_and_another_bathers_gear_stays_in_the_locker()
    {
        var root = new Inventory(10, 10);
        var locker = new Inventory(8, 8);
        root.Items.Add(Piece(Ids.Robe, AttachSlot.Body, 4, 6, "armour"));
        WearAll(root, AttachSlot.Boots);
        var others = Piece("their-boots", AttachSlot.Boots, 2, 2, "main");
        others.ModTag = "bathhouse.stowed|9|";
        locker.Items.Add(others);

        Assert.Equal(1, Robes.Strip(root, [locker], "7"));
        Robes.Dress(root, [locker], "7", null, _ => { });

        Assert.Contains(root.Items, i => i.Record == Ids.Robe && i.Section == "armour");
        Assert.Contains(others, locker.Items);
    }

    [Fact]
    public void Dressing_counts_the_pieces_found_so_a_taken_one_is_missing()
    {
        var root = new Inventory(1, 1);
        var locker = new Inventory(8, 8);
        WearAll(root, AttachSlot.Body, AttachSlot.Boots);
        Assert.Equal(2, Robes.Strip(root, [locker], "7"));

        var taken = locker.Items.First(i => i.Record == "armour-piece");
        locker.Remove(taken);

        Assert.Equal(1, Robes.Dress(root, [locker], "7", null, _ => { }));
        Assert.Equal(new LastingId(7), Robes.OwnerOf(taken));
    }

    [Theory]
    [InlineData("bathhouse.stowed|42|", 42ul)]
    [InlineData("bathhouse.stowed|42|other.mod", 42ul)]
    [InlineData("", null)]
    [InlineData("bathhouse.robe|42", null)]
    [InlineData("bathhouse.stowed|x|", null)]
    public void A_pieces_mark_names_the_bather_who_took_it_off(string mark, ulong? bather)
    {
        var item = Piece("shirt", AttachSlot.Shirt, 2, 2, "main");
        item.ModTag = mark;

        Assert.Equal(bather is { } id ? new LastingId(id) : null, Robes.OwnerOf(item));
    }

    /// <summary>
    /// Wears one piece in each of <paramref name="slots"/>, sized to fill its slot's width.
    /// </summary>
    static void WearAll(Inventory root, params AttachSlot[] slots)
    {
        foreach (var slot in slots)
        {
            var piece = Piece(Name(slot), slot, 2, 2, "");
            Assert.True(InventoryCommands.TryEquip(root, piece));
        }
    }

    /// <summary>
    /// A record name for a piece in <paramref name="slot"/>.
    /// </summary>
    static string Name(AttachSlot slot) => slot switch
    {
        AttachSlot.Body => "armour-piece",
        _ => slot.ToString().ToLowerInvariant(),
    };

    /// <summary>
    /// An item of <paramref name="record"/> worn in <paramref name="slot"/>, <paramref name="width"/> x <paramref name="height"/> cells, lying in
    /// <paramref name="section"/>.
    /// </summary>
    static ItemInstance Piece(string record, AttachSlot slot, int width, int height, string section) =>
        new() { Record = record, AttachSlot = (int)slot, Width = width, Height = height, Section = section };
}
