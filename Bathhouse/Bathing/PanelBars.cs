using System.Globalization;
using Bathhouse.Customers;
using Bathhouse.Records;
using Bathhouse.Staffing;
using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace Bathhouse.Bathing;

/// <summary>
/// One bar under a piece's Condition bar: its caption, how full it is (0 to 1), the number at its right end and its tooltip.
/// </summary>
public readonly record struct Bar(string Name, float Fraction, string Value, string Tip);

/// <summary>
/// The bars under each piece's Condition bar (docs/bathhouse.md "Panels"): for every piece that works only under conditions or with other pieces,
/// what it needs and what it is linked to. Worked out in the serial check from the world and the system's parts; <see cref="ConditionBars"/>
/// draws them.
/// </summary>
public sealed class PanelBars(Heating heating, TubCare care, Clientele clientele, TeaWorks tea, Staff staff)
{
    #region Building

    /// <summary>
    /// Every finished piece's bars by site id (pieces with none are left out).
    /// </summary>
    public Dictionary<string, Bar[]> Build(World world, IReadOnlyList<Tub> tubs, Soaks soaks, BathhouseSettings settings)
    {
        var bars = new Dictionary<string, Bar[]>(StringComparer.Ordinal);
        foreach (var tub in tubs)
            bars[tub.Site.Id] = [.. TubBars(world, tub, soaks.All.Count(s => s.Tub == tub.Site.Id))];

        foreach (var site in world.Buildings.All)
        {
            if (!site.Complete || site.Destroyed || PieceBars(world, site, settings) is not { } piece) continue;

            bars[site.Id] = [.. piece];
        }

        return bars;
    }

    /// <summary>
    /// A piece's bars by its record; null for a piece without any (tubs are done by <see cref="Build"/>).
    /// </summary>
    IEnumerable<Bar>? PieceBars(World world, BuildSite site, BathhouseSettings settings) => site.Record switch
    {
        Ids.Boiler => BoilerBars(heating.Of(site.Parent), settings.WaterPerDay),
        Ids.TeaBench => TeaBars(heating.Of(site.Parent)),
        Ids.UsedTeaRack => [.. TeaBars(heating.Of(site.Parent)), .. RackBars(world, site)],
        Ids.MassageBed => BedBars(world, site),
        Ids.MassageStation => StationBars(world, site),
        Ids.TeaTable => TableBars(world, site),
        Ids.Cistern => CisternBars(world, site),
        _ => null,
    };

    #endregion

    #region Cistern

    /// <summary>
    /// A cistern's bars: the Water it holds, and its Water carrier.
    /// </summary>
    static IEnumerable<Bar> CisternBars(World world, BuildSite cistern)
    {
        if (Cisterns.Tank(world, cistern) is { } tank)
        {
            float share = tank.Recipe.Capacity > 0 ? (float)tank.Count / tank.Recipe.Capacity : 0;
            string tip = ModText.Mark("Water your haulers draw from here as from a well (Hauling to jobs on water tanks, the tea bench). Its Water carrier fills it.");
            yield return new Bar(ModText.Mark("Water stored"), share, $"{tank.Count}/{tank.Recipe.Capacity}", tip);
        }

        yield return Holder(world, cistern.Id, StaffRole.Water, ModText.Mark("Water carrier"), ModText.Mark("Nobody holds the Water carrier job here, so nobody fills it from the wells."));
    }

    #endregion

    #region Tubs and heat

    /// <summary>
    /// The steps the Scrubbing bar fills in.
    /// </summary>
    public const int ScrubTicks = 10;

    /// <summary>
    /// A tub's bars: its clean uses left, its water's heat with the seats taken, and who scrubs it.
    /// </summary>
    IEnumerable<Bar> TubBars(World world, Tub tub, int taken)
    {
        var bars = TubBars(heating.Of(tub.Building), taken, tub.Seats, care.Left(tub), staff.ScrubProgress(world, tub.Site.Id));
        foreach (var bar in bars) yield return bar;

        yield return Scrubber(world, tub, taken);
    }

    /// <summary>
    /// Who scrubs the tub and what holds them up: scrubbing it now, waiting for its bathers to leave, or at another task.
    /// </summary>
    Bar Scrubber(World world, Tub tub, int taken)
    {
        string id = tub.Site.Id;
        if (StaffRoles.HolderAt(world, id, StaffRole.Scrubber) is not { } slot || world.Characters.Cold(slot) is not { } cold)
            return new Bar(ModText.Mark("Scrubber: none"), 0, "", ModText.Mark("Nobody holds the Tub scrubber job at this tub, so its clean uses are not given back."));

        if (!care.NeedsScrub(id))
            return new Bar(ModText.Format("Scrubber: {1}", cold.Name), 1, "", ModText.Format("{1} holds the Tub scrubber job here.", cold.Name));

        var (value, why) = ScrubState(cold, id, taken);
        return new Bar(ModText.Format("Scrubber: {1}", cold.Name), 0.5f, value, why);
    }

    /// <summary>
    /// What a used tub's scrubber is doing about it, as a short value and its tip.
    /// </summary>
    static (string Value, string Tip) ScrubState(CharacterCold cold, string tub, int taken)
    {
        if (taken > 0) return (ModText.Get("waits"), ModText.Format("{1} scrubs it once the {2} bather(s) in it leave.", cold.Name, taken));

        var scrub = StaffRoles.TypeOf(StaffRole.Scrubber);
        var job = cold.Running is { Job: var k } && k >= 0 && k < cold.Jobs.Count ? cold.Jobs[k] : null;
        if (job is { } now && now.Type == scrub && now.Site == tub) return (ModText.Get("scrubbing"), ModText.Format("{1} is scrubbing it.", cold.Name));

        if (job is { } other && other.Type == scrub) return (ModText.Get("next"), ModText.Format("{1} is scrubbing another tub and comes here after.", cold.Name));

        return (
            ModText.Get("busy"),
            ModText.Format("{1} is at another task. Jobs higher in their jobs list, orders and needs come first: move this job up or free them.", cold.Name));
    }

    /// <summary>
    /// A tub's state bars: Clean with its clean uses <paramref name="left"/> over its seats, or Dirty with none, or Scrubbing in tenths while a
    /// scrubber is at it (<paramref name="scrub"/>, 0 to 1), then its water's heat with the seats taken.
    /// </summary>
    public static IEnumerable<Bar> TubBars(BuildingHeat heat, int taken, int seats, int left, double? scrub = null)
    {
        yield return scrub is { } done ? Scrubbing(done) : Cleanliness(seats, left);

        float warmth = heat.Heat switch
        {
            Heat.Hot => 1,
            Heat.Lukewarm => 0.5f,
            _ => 0,
        };
        string water = heat.Warm ? heat.Heat == Heat.Hot ? ModText.Get("Water: hot") : ModText.Get("Water: lukewarm") : ModText.Get("Water: cold");
        string why = BathhouseSystem.Describe(heat.Heat);
        yield return new Bar(water, warmth, $"{taken}/{seats}", ModText.Format("{1}. Seats taken over seats.", char.ToUpperInvariant(why[0]) + why[1..]));
    }

    /// <summary>
    /// A tub's cleanliness bar: its clean uses left over its seats (one use per seat; each soak that ends uses one).
    /// </summary>
    static Bar Cleanliness(int seats, int left)
    {
        string tip = ModText.Get("Clean uses left: one per seat, and each soak that ends uses one. With none left the tub is dirty and makes a worse soak. "
            + "A Tub scrubber scrubs a used tub once it is empty, which gives every use back.");
        float fraction = seats == 0 ? 0 : (float)left / seats;

        return new Bar(left == 0 ? ModText.Mark("Dirty") : ModText.Mark("Clean"), fraction, $"{left}/{seats}", tip);
    }

    /// <summary>
    /// A tub's cleanliness bar while it is scrubbed: the scrub's progress in tenths, 1/10 from its start to 10/10 at its end.
    /// </summary>
    static Bar Scrubbing(double done)
    {
        string tip = ModText.Get("Being scrubbed: the bar fills as the scrub goes on, and every clean use comes back when it is done.");
        int tenths = Math.Clamp((int)Math.Ceiling(done * ScrubTicks), 1, ScrubTicks);

        return new Bar(ModText.Mark("Scrubbing"), tenths / (float)ScrubTicks, $"{tenths}/{ScrubTicks}", tip);
    }

    /// <summary>
    /// A boiler's bars: the hours its building's Water lasts the lit boilers, and the seats they heat.
    /// </summary>
    public static IEnumerable<Bar> BoilerBars(BuildingHeat heat, int waterPerDay)
    {
        string waterTip = ModText.Get("Hours the Water in this building's stores lasts its lit boilers. Each lit boiler drinks Water every day.");
        if (heat.Lit == 0 || waterPerDay <= 0) yield return new Bar(ModText.Mark("Water: not used"), heat.Water > 0 ? 1 : 0, Count(heat.Water), waterTip);
        else
        {
            double hours = heat.Water * 24.0 / (heat.Lit * waterPerDay);
            yield return new Bar(ModText.Format("Water left: {1} h", hours.ToString("0")), (float)Math.Min(1, hours / 24), Count(heat.Water), waterTip);
        }

        float share = heat.Seats == 0 ? 1 : Math.Min(1, (float)heat.Capacity / heat.Seats);
        string tip = ModText.Format(
            "{1} of {2} boilers lit: they heat {3} seats for {4} in this building's tubs.",
            heat.Lit,
            heat.Boilers,
            heat.Capacity,
            heat.Seats);
        yield return new Bar(ModText.Mark("Seats heated"), share, $"{heat.Capacity}/{heat.Seats}", tip);
    }

    /// <summary>
    /// A tea bench's or used tea rack's bars: its building's steam boiler, then the Water in its stores. It works only while both are there
    /// (docs/bathhouse.md "Tea works").
    /// </summary>
    public static IEnumerable<Bar> TeaBars(BuildingHeat heat)
    {
        string boilerTip = ModText.Get("Tea needs hot water: a lit steam boiler in the same building, with Water in its tanks.");
        string state = heat.Boilers == 0 ? ModText.Get("none")
            : heat.Lit > 0 ? ModText.Get("lit")
            : heat.On == 0 ? ModText.Get("switched off")
            : ModText.Get("no power");
        string lit = heat.Boilers > 0 ? $"{heat.Lit}/{heat.Boilers}" : "";
        yield return new Bar(ModText.Format("Steam boiler: {1}", state), heat.Lit > 0 ? 1 : 0, lit, boilerTip);

        string waterTip = ModText.Get("Water in this building's stores (a Bathhouse Water Tank). The boiler drinks it to make hot water.");
        yield return heat.Water > 0 ? new Bar(ModText.Mark("Water in tanks"), 1, Count(heat.Water), waterTip) : new Bar(ModText.Mark("No Water in tanks"), 0, "", waterTip);
    }

    #endregion

    #region Tea

    /// <summary>
    /// A used tea rack's own bars: its rinse under way with the used sets waiting, and the rinsed Teaware in its output over its room.
    /// </summary>
    IEnumerable<Bar> RackBars(World world, BuildSite rack)
    {
        var (used, rinsed, holds) = TeaWorks.Contents(world, rack);
        string rinseTip = ModText.Get("Rinses one Used Tea Set an hour into Teaware while the building has hot water. Used sets waiting at the right.");
        yield return new Bar(ModText.Mark("Rinsing"), (float)tea.Rinsed(rack.Id), Count(used), rinseTip);

        string outTip = ModText.Get("Rinsed Teaware waits here until a hauler on the rack's Auto-Haul job carries it to a teaware shelf. Rinsing stops when"
            + " it is full.");
        float share = holds > 0 ? (float)rinsed / holds : 0;
        yield return new Bar(rinsed >= holds && holds > 0 ? ModText.Mark("Teaware: full") : ModText.Mark("Teaware"), share, Count(rinsed), outTip);
    }

    /// <summary>
    /// A tea table's bars: the Tea Sets on it, the used ones to clear, and who serves it.
    /// </summary>
    static IEnumerable<Bar> TableBars(World world, BuildSite table)
    {
        var store = Goods.StoreOf(world, table);
        int fresh = Goods.Count(store, Ids.TeaSet);
        int used = Goods.Count(store, Ids.UsedTeaSet);
        string setsTip = ModText.Get("Each customer drinks from its own Tea Set and sits only where one is ready. The tea server brings them from a tea set cabinet.");
        yield return new Bar(fresh > 0 ? ModText.Mark("Tea Sets ready") : ModText.Mark("No Tea Set"), fresh / (float)TeaTables.Sets, $"{fresh}/{TeaTables.Sets}", setsTip);
        if (used > 0) yield return new Bar(ModText.Mark("Used Tea Sets to clear"), 0, $"{used}", ModText.Mark("The tea server takes them to a used tea rack."));
        yield return Holder(world, table.Id, StaffRole.Tea, ModText.Mark("Tea server"), ModText.Mark("Nobody holds the Tea server job at this table."));
    }

    #endregion

    #region Massage

    /// <summary>
    /// A massage bed's bars: its customer's massage time left, the attendant at its station with their Dexterity, and the station's towels.
    /// </summary>
    IEnumerable<Bar> BedBars(World world, BuildSite bed)
    {
        var visit = clientele.Visits.FirstOrDefault(v => v.Phase == VisitPhase.Massage && v.Bed == bed.Id);
        yield return Customer(visit);

        if (Massage.Station(world, bed) is not { } station)
        {
            yield return new Bar(ModText.Mark("No massage station"), 0, "", ModText.Mark("A massage bed needs a massage station within 5 m in the same building."));
            yield break;
        }

        yield return Attendant(world, station);
        yield return Towels(world, station);
    }

    /// <summary>
    /// A massage station's bars: whether its bed is in use, its attendant with their Dexterity, and its towels.
    /// </summary>
    IEnumerable<Bar> StationBars(World world, BuildSite station)
    {
        bool paired = world.Buildings.All.Any(s => s.Record == Ids.MassageBed && s.Complete && Massage.Station(world, s)?.Id == station.Id);
        var bed = !paired ? new Bar(ModText.Mark("No massage bed"), 0, "", ModText.Mark("A massage station serves the beds within 5 m in the same building."))
            : Massage.Occupied(world, station) ? new Bar(ModText.Mark("Bed in use"), 1, "", ModText.Mark("Someone lies on a bed this station serves."))
            : new Bar(ModText.Mark("Bed free"), 0, "", ModText.Mark("Nobody lies on the beds this station serves."));
        yield return bed;
        yield return Attendant(world, station);
        yield return Towels(world, station);
    }

    /// <summary>
    /// The massage customer on a bed: the hours of massage left, or none.
    /// </summary>
    static Bar Customer(Visit? visit)
    {
        string tip = ModText.Get("A customer stays for an hour of massage. The time runs only while the attendant works. Nobody coming within an hour, "
            + "they leave.");
        if (visit is null) return new Bar(ModText.Mark("No customer"), 0, "", tip);

        double left = Math.Max(0, Massage.Hours - visit.Massaged);
        return new Bar(ModText.Format("Customer: {1} h left", left.ToString("0.0")), (float)(left / Massage.Hours), "", tip);
    }

    /// <summary>
    /// Who holds the station's Massage attendant job, with their Dexterity (a massage's worth grows with it).
    /// </summary>
    static Bar Attendant(World world, BuildSite station)
    {
        string tip = ModText.Get("The Massage attendant at this station. Dexterity sets what a massage is worth: a tenth at 0, all of it at 100.");
        if (StaffRoles.HolderAt(world, station.Id, StaffRole.Massage) is not { } slot || world.Characters.Cold(slot) is not { } cold)
            return new Bar(ModText.Mark("No attendant"), 0, "", tip);

        float dexterity = cold.Stats?.Dexterity ?? 0;
        return new Bar(ModText.Format("Attendant: {1}", cold.Name), dexterity / 100, ModText.Format("Dex {1}", dexterity.ToString("0")), tip);
    }

    /// <summary>
    /// The towels in a massage station; a massage uses one.
    /// </summary>
    static Bar Towels(World world, BuildSite station)
    {
        int towels = Massage.TowelsIn(world, station);
        int most = Math.Max(1, FurnitureRecords.CapacityOf(Ids.MassageStation));
        return new Bar(ModText.Mark("Towels"), (float)towels / most, $"{towels}/{most}", ModText.Mark("A massage uses one Towel from the station. The Bathhouse clerk and haulers keep it stocked."));
    }

    #endregion

    #region Shared

    /// <summary>
    /// Who holds the role's job at the piece, or nobody.
    /// </summary>
    static Bar Holder(World world, string piece, StaffRole role, string caption, string none)
    {
        if (StaffRoles.HolderAt(world, piece, role) is not { } slot || world.Characters.Cold(slot) is not { } cold)
            return new Bar(ModText.Format("{1}: none", ModText.Get(caption)), 0, "", none);

        return new Bar(
            ModText.Format("{1}: {2}", ModText.Get(caption), cold.Name),
            1,
            "",
            ModText.Format("{1} holds the {2} job here.", cold.Name, ModText.Get(StaffRoles.Name(role))));
    }

    /// <summary>
    /// A count as the bar's number.
    /// </summary>
    static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

    #endregion
}
