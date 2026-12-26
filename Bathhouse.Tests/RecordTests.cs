using Bathhouse.Customers;
using Bathhouse.Records;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation.Factions;

namespace Bathhouse.Tests;

/// <summary>
/// The records the data phase adds, applied to the installed game's data as a last .mod file would be: they merge cleanly, every link lands, and
/// the game's own rules read the machines as designed (docs/bathhouse.md "Records"). Skipped without a game install.
/// </summary>
public sealed class RecordTests
{
    /// <summary>
    /// The base game with the mod's records applied, loaded once for the class.
    /// </summary>
    static readonly Lazy<GameDatabase?> LoadedGame = new(Load);

    [Fact]
    public void Every_link_names_a_record_the_game_has()
    {
        var game = Game();

        var broken = BathhouseData.Records(game)
            .SelectMany(r => r.References.SelectMany(l => l.Value.Select(link => $"{r.Name}.{l.Key} -> {link.TargetStringId}")))
            .Where(line => game.Find(line[(line.LastIndexOf("-> ", StringComparison.Ordinal) + 3)..]) is null);

        Assert.Empty(broken);
    }

    [Theory]
    [InlineData(Ids.TowelLoom, "584-gamedata.base", Ids.Towel)]
    [InlineData(Ids.SoapPress, "1965-gamedata.base", Ids.Soap)]
    [InlineData(Ids.TeaDryer, "42309-changes_otto.mod", Ids.GreenfruitTea)]
    [InlineData(Ids.Kiln, "1515-gamedata.base", Ids.Teaware)]
    public void A_production_machine_turns_its_input_into_its_output(string machine, string input, string output)
    {
        var data = Machine(machine);

        Assert.True(data.IsProducer);
        Assert.Equal([input], data.Inputs.Select(i => i.Item));
        Assert.Equal(output, data.Output?.Item);
    }

    [Fact]
    public void The_washing_machine_washes_towels_and_robes_from_dirty_ones_and_soap()
    {
        var game = Game();
        var data = Machine(Ids.WashingMachine);

        Assert.True(data.IsCrafting);
        Assert.Equal([Ids.Towel, Ids.Robe], data.Craft!.Options.Select(o => o.Item));
        Assert.Equal([(Ids.DirtyTowel, 1), (Ids.Soap, 0.25f)], Drawn(game, data, Ids.Towel));
        Assert.Equal([(Ids.DirtyRobe, 1), (Ids.Soap, 0.25f)], Drawn(game, data, Ids.Robe));
    }

    [Theory]
    [InlineData(Ids.TeaShelf, Ids.GreenfruitTea, 50)]
    [InlineData(Ids.TeawareShelf, Ids.Teaware, 20)]
    [InlineData(Ids.TeaSetCabinet, Ids.TeaSet, 20)]
    [InlineData(Ids.TowelRack, Ids.Towel, 50)]
    [InlineData(Ids.MassageStation, Ids.Towel, 5)]
    public void Each_store_holds_only_its_item_up_to_its_capacity(string piece, string item, int capacity)
    {
        var data = Machine(piece);

        Assert.Equal([item], data.StorageLimit);
        Assert.Equal(capacity, data.StackBonusMult);
    }

    [Theory]
    [InlineData("3950-gamedata.base", 1)]
    [InlineData("1161-gamedata.base", 3)]
    [InlineData("51336-rebirth.mod", 5)]
    public void A_bather_template_makes_its_size_whatever_the_squad_size_setting(string source, int size)
    {
        var record = Game().Find(SquadRecords.Id(source, size)!)!;

        var plan = SquadFactory.Plan(Game(), SquadTemplate.From(record), multiplier: 3, seed: 1, key: 2, checkWorldState: false);

        Assert.Equal(size, plan.TotalMembers);
    }

    [Fact]
    public void The_tea_table_holds_four_tea_sets_fresh_or_used()
    {
        var data = Machine(Ids.TeaTable);

        Assert.Equal([Ids.TeaSet, Ids.UsedTeaSet], data.StorageLimit);
        Assert.Equal((4, 4), (data.StorageWidth, data.StorageHeight));
        Assert.Equal(1, data.StackBonusMult);
    }

    [Theory]
    [InlineData(Ids.WallArt)]
    [InlineData(Ids.Tapestry)]
    public void A_wall_hanging_is_cheap_interior_furniture_that_leaves_the_navmesh_alone(string id)
    {
        var record = Game().Find(id)!;

        Assert.Equal(2, record.GetInt("build materials"));
        Assert.Equal(0, record.GetInt("path mode"));
        Assert.False(record.GetBool("is sign"));
        Assert.False(record.GetBool("is exterior furniture"));
        Assert.True(record.GetBool("is interior furniture"));
    }

    [Fact]
    public void The_tea_table_costs_building_materials_an_iron_plate_and_fabrics()
    {
        var cost = Game().Find(Ids.TeaTable)!.GetReferences("construction").Select(l => (l.TargetStringId, l.Values.Value0));

        Assert.Equal([("580-gamedata.base", 3), ("42159-gamedata.base", 1), ("584-gamedata.base", 4)], cost);
    }

    [Fact]
    public void The_tea_bench_crafts_tea_sets_from_teaware_tea_and_water()
    {
        var game = Game();

        Assert.True(Machine(Ids.TeaBench).IsCrafting);
        Assert.Equal([Ids.Teaware, Ids.GreenfruitTea, "1914-gamedata.base"],
            game.Find(Ids.TeaSet)!.GetReferences("ingredients").Select(l => l.TargetStringId));
    }

    [Theory]
    [InlineData(Ids.TeaDryer)]
    [InlineData(Ids.TeaBench)]
    [InlineData(Ids.WashingMachine)]
    public void Tea_and_washing_train_cooking(string machine) => Assert.Equal((int)StatsEnumerated.Cooking, Machine(machine).Stat);

    [Fact]
    public void The_boiler_is_a_consumer_that_needs_no_operator()
    {
        var data = Machine(Ids.Boiler);

        Assert.True(data.IsConsumer);
        Assert.True(data.IsLight);
        Assert.False(data.Operable);
    }

    [Theory]
    [InlineData(Ids.SmallTub)]
    [InlineData(Ids.MediumTub)]
    [InlineData(Ids.LargeTub)]
    [InlineData(Ids.OilBath)]
    [InlineData(Ids.BloodBath)]
    public void A_tub_is_a_storage_that_takes_nothing_so_only_shift_clicks_use_it(string tub)
    {
        var data = Machine(tub);

        Assert.True(data.IsStorage);
        Assert.False(data.Operable);
        Assert.False(data.Accepts(Ids.Towel, FcsRecordType.Item));
        Assert.False(data.Accepts("1914-gamedata.base", FcsRecordType.Item));
    }

    [Fact]
    public void The_counter_stores_only_towels_and_soap()
    {
        var data = Machine(Ids.Counter);

        Assert.True(data.IsStorage);
        Assert.True(data.Accepts(Ids.Towel, FcsRecordType.Item));
        Assert.True(data.Accepts(Ids.Soap, FcsRecordType.Item));
        Assert.False(data.Accepts(Ids.DirtyTowel, FcsRecordType.Item));
    }

    [Theory]
    [InlineData(Ids.SmallTub)]
    [InlineData(Ids.MediumTub)]
    [InlineData(Ids.LargeTub)]
    [InlineData(Ids.OilBath)]
    [InlineData(Ids.BloodBath)]
    [InlineData(Ids.Boiler)]
    public void Tubs_and_the_boiler_steam_with_a_system_the_mod_ships(string piece)
    {
        var game = Game();
        var effects = game.Find(piece)!.Instances.Values
            .Select(i => game.Find(i.Target))
            .Where(r => r?.Type == FcsRecordType.Effect)
            .ToList();
        var library = new Meitou.Data.Particles.ParticleLibrary();
        library.AddScript(File.ReadAllText(SteamScript()), "bathhouse_steam.pu");

        var steam = Assert.Single(effects);
        Assert.Empty(library.Errors);
        Assert.NotNull(library.FindSystem(steam!.GetString("particle system")));
    }

    [Fact]
    public void The_steam_uses_a_particle_material_of_the_base_game()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No game install (KENSHI_PATH).");
        var library = new Meitou.Data.Particles.ParticleLibrary();
        library.AddScript(File.ReadAllText(SteamScript()), "bathhouse_steam.pu");
        var materials = Directory.EnumerateFiles(Path.Combine(install!.DataDirectory, "particles", "materials"), "*.material")
            .Select(File.ReadAllText);

        Assert.All(library.AllSystems, s => Assert.Contains(materials, m => s.Techniques.All(t => m.Contains("material " + t.Material))));
    }

    /// <summary>
    /// The mod's steam script in the repo.
    /// </summary>
    static string SteamScript()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Bathhouse", "items", "particles", "bathhouse_steam.pu"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Bathhouse", "items", "particles", "bathhouse_steam.pu");
    }

    [Fact]
    public void The_water_tank_stores_only_water()
    {
        var game = Game();

        Assert.True(Machine(Ids.WaterTank).IsStorage);
        Assert.Equal(["1914-gamedata.base"], game.Find(Ids.WaterTank)!.GetReferences("limit inventory").Select(l => l.TargetStringId));
    }

    [Fact]
    public void The_used_tea_rack_is_an_unattended_machine_with_used_sets_in_and_teaware_out_that_the_mod_runs()
    {
        var data = Machine(Ids.UsedTeaRack);

        Assert.False(data.IsStorage);
        Assert.True(data.IsProducer);
        Assert.True(data.IsAutomatic);
        Assert.True(data.Unattended);
        Assert.Equal(0, data.OutputRate);
        Assert.Equal([Ids.UsedTeaSet], data.Inputs.Select(i => i.Item));
        Assert.Equal(20, data.Inputs[0].Capacity);
        Assert.Equal(new RecipeOutput(Ids.Teaware, 20), data.Output);
    }

    [Fact]
    public void The_cistern_is_an_unattended_well_that_makes_nothing_and_holds_water()
    {
        var data = Machine(Ids.Cistern);

        Assert.False(data.IsStorage);
        Assert.True(data.IsProducer);
        Assert.True(data.IsAutomatic);
        Assert.True(data.Unattended);
        Assert.Equal(0, data.OutputRate);
        Assert.Equal(new RecipeOutput("1914-gamedata.base", 200), data.Output);
    }

    [Fact]
    public void The_soap_shelf_stores_only_soap_and_is_researched_with_the_basics()
    {
        var game = Game();

        Assert.True(Machine(Ids.SoapShelf).IsStorage);
        Assert.Equal([Ids.Soap], game.Find(Ids.SoapShelf)!.GetReferences("limit inventory").Select(l => l.TargetStringId));
        Assert.Contains(Ids.SoapShelf, game.Find(Ids.BasicsResearch)!.GetReferences("enable buildings").Select(l => l.TargetStringId));
    }

    [Fact]
    public void The_robe_rack_takes_only_robes_holds_at_least_five_and_is_researched_with_the_basics()
    {
        var game = Game();

        var rack = Machine(Ids.RobeRack);
        var robe = game.Find(Ids.Robe)!;
        int robes = rack.StorageWidth / robe.GetInt("inventory footprint width", 1) * (rack.StorageHeight / robe.GetInt("inventory footprint height", 1));

        Assert.True(rack.IsStorage);
        Assert.True(rack.Accepts(Ids.Robe, FcsRecordType.Armour));
        Assert.False(rack.Accepts(Ids.DirtyRobe, FcsRecordType.Item));
        Assert.False(rack.Accepts("any-shirt", FcsRecordType.Armour));
        Assert.True(robes >= 5, $"The rack's grid holds {robes} robes.");
        Assert.Contains(Ids.RobeRack, game.Find(Ids.BasicsResearch)!.GetReferences("enable buildings").Select(l => l.TargetStringId));
    }

    [Fact]
    public void The_lockers_lock_and_haulers_bring_them_nothing_but_the_player_may_put_clothes_in()
    {
        var game = Game();
        var lockers = Machine(Ids.Lockers);

        Assert.True(game.Find(Ids.Lockers)!.GetBool("has lock"));
        Assert.Empty(game.Find(Ids.Lockers)!.GetReferences("limit inventory"));
        Assert.False(lockers.Accepts(Ids.Robe, FcsRecordType.Armour));
        Assert.False(lockers.Accepts("any-item", FcsRecordType.Item));
        Assert.True(lockers.TakesByHand("any-shirt", FcsRecordType.Armour));
    }

    [Theory]
    [InlineData(Ids.BathGoal, Ids.BathGoalType)]
    [InlineData(Ids.VisitGoal, Ids.VisitGoalType)]
    public void Every_race_and_the_player_faction_weigh_the_goals(string id, int type)
    {
        var game = Game();
        var goal = game.Find(id)!;
        var owners = game.OfType(FcsRecordType.Race).Append(game.Find("204-gamedata.base")!);

        Assert.Equal(type, goal.GetInt("enum"));
        Assert.Equal(3, goal.GetInt("classification"));
        Assert.All(owners, o => Assert.Contains(o.GetReferences("AI Goals"), l => l.TargetStringId == id && l.Values.Value1 == 100));
    }

    [Fact]
    public void The_clothing_bench_makes_the_bathhouse_robe_once_bathhouse_basics_is_done()
    {
        var game = Game();
        var function = game.Find(game.Find("2929-gamedata.base")!.GetReferences("functionality")[0].TargetStringId)!;
        var bench = CraftBench.From(game, function)!;

        Assert.Contains(bench.Options, o => o.Kind == CraftKind.Armour && o.Item == Ids.Robe);
        Assert.Contains(game.Find(Ids.BasicsResearch)!.GetReferences("enable armour"), l => l.TargetStringId == Ids.Robe);
    }

    [Fact]
    public void The_clothing_bench_makes_a_robe_from_one_fabrics_and_its_other_clothes_at_their_own_cost()
    {
        const string clothingBench = "2929-gamedata.base";
        var game = Game();
        var before = GameDatabase.Load(LoadOrder.BaseGame(GameInstall.Locate()!));
        var without = MachineData.From(before, before.Find(clothingBench)!)!;

        var bench = Machine(clothingBench);

        Assert.Equal([(CraftBench.Fabrics, 1)], Drawn(game, bench, Ids.Robe));
        Assert.All(without.Craft!.Options, o => Assert.Equal(Drawn(before, without, o.Item), Drawn(game, bench, o.Item)));
    }

    [Fact]
    public void Every_spawnable_customer_kind_names_a_squad_and_a_faction_of_the_game()
    {
        var game = Game();

        Assert.All(CustomerTypes.All.Where(k => k.Spawnable), k =>
        {
            Assert.Equal(FcsRecordType.SquadTemplate, game.Find(k.Template)?.Type);
            Assert.Equal(FcsRecordType.Faction, game.Find(k.Faction)?.Type);
        });
    }

    [Fact]
    public void Research_unlocks_every_building()
    {
        var game = Game();
        var unlocked = game.OfType(FcsRecordType.Research)
            .SelectMany(r => r.GetReferences("enable buildings"))
            .Select(l => l.TargetStringId)
            .ToHashSet();

        var buildings = BathhouseData.Records(game).Where(r => r.RecordType == FcsRecordType.Building).Select(r => r.StringId);

        Assert.All(buildings, b => Assert.Contains(b, unlocked));
    }

    [Theory]
    [InlineData(Ids.WashingMachine)]
    [InlineData(Ids.TeaBench)]
    public void A_research_enables_every_craft_of_the_bench_so_it_lists_its_recipes(string bench)
    {
        var enabled = ResearchData.LoadAll(Game())
            .SelectMany(r => r.EnableCrafts)
            .Select(e => (e.Kind, e.Id))
            .ToHashSet();

        var options = Machine(bench).Craft!.Options;

        Assert.NotEmpty(options);
        Assert.All(options, o => Assert.Contains((o.Kind, o.Item), enabled));
    }

    /// <summary>
    /// The items and amounts a bench draws for one <paramref name="item"/>.
    /// </summary>
    static IEnumerable<(string Item, float Amount)> Drawn(GameDatabase game, MachineData bench, string item)
    {
        var option = bench.Craft!.Options.First(o => o.Item == item);
        return bench.Craft.Recipe(game, GameConstants.FromDatabase(game), option, bench.Inputs).Inputs.Select(i => (i.Item, i.PerItem));
    }

    /// <summary>
    /// The machine data the game builds for one of the mod's buildings.
    /// </summary>
    static MachineData Machine(string id)
    {
        var game = Game();
        return MachineData.From(game, game.Find(id)!) ?? throw new InvalidOperationException($"No machine data for {id}.");
    }

    /// <summary>
    /// The loaded game, or a skip when there is no install.
    /// </summary>
    static GameDatabase Game()
    {
        Assert.SkipWhen(LoadedGame.Value is null, "No game install (KENSHI_PATH).");
        return LoadedGame.Value!;
    }

    /// <summary>
    /// Loads the base game and applies the mod's records as its .mod file; null without an install.
    /// </summary>
    static GameDatabase? Load()
    {
        if (GameInstall.Locate() is not { } install) return null;

        return GameDatabase.Load(LoadOrder.BaseGame(install), game => game.Apply(BathhouseData.File(game), Ids.FileName));
    }
}
