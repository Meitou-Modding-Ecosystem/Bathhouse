using System.Numerics;
using System.Reflection;
using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace Bathhouse.Customers;

/// <summary>
/// What a bathhouse moment tells The Wasteland Remembers (TWR): a line for the squad's History, gossip for the nearest town, or both (pure).
/// Null for either means it is not told that way.
/// </summary>
public readonly record struct WastelandMoment(string? History, string? Gossip, int Weight);

/// <summary>
/// The bathhouse's moments worth telling the world, in the British voice TWR's towns speak in (pure, tested).
/// </summary>
public static class WastelandMoments
{
    /// <summary>
    /// The first paying guest the bathhouse ever had: a History line, and the nearest town hears that there is a bathhouse.
    /// </summary>
    public static WastelandMoment FirstGuest(string guest, string kind) => new(
        ModText.Format("The bathhouse took its first paying guest: {1} ({2}).", guest, ModText.Get(kind)),
        ModText.Get("Somebody's opened a bathhouse out past the walls. Hot water and clean towels, if you've the cats for it."),
        40);

    /// <summary>
    /// A guest who left unhappy and picked a fight: a History line, and the nearest town talks about it.
    /// </summary>
    public static WastelandMoment Fight(string guest, string kind) => new(
        ModText.Format("{1} ({2}) picked a fight at the bathhouse instead of paying.", guest, ModText.Get(kind)),
        ModText.Format("A {1} started a brawl at that bathhouse past the walls. Over the water, they reckon.", ModText.Get(kind)),
        35);

    /// <summary>
    /// A group of guests that never arrived (most likely set upon on the road): gossip only.
    /// </summary>
    public static WastelandMoment LostOnRoad(string kind) => new(
        null,
        ModText.Format("{1} set out for the bathhouse past the walls and never got there. The road had them first.", ModText.Get(kind)),
        30);
}

/// <summary>
/// TWR's public <c>WastelandApi</c>, found by reflection (version 2 or later: <c>Note</c> and <c>Report</c>), so Bathhouse never depends on it:
/// without TWR every call does nothing. Called from the bathhouse system's serial step, as TWR's API asks.
/// </summary>
public static class WastelandLink
{
    /// <summary>
    /// The source TWR records the news under.
    /// </summary>
    public const string Source = "bathhouse";

    /// <summary>
    /// How far from the bathhouse a town still hears of it, in world units.
    /// </summary>
    public const float TownReach = 4000;

    /// <summary>
    /// TWR's assembly and API type.
    /// </summary>
    const string Assembly = "LivingWastelandMeitou", Type = "LivingWasteland.MeitouMod.WastelandApi";

    /// <summary>
    /// How many assemblies were loaded at the last look (TWR may load after Bathhouse).
    /// </summary>
    static int s_assemblies = -1;

    /// <summary>
    /// TWR's <c>Note</c> and <c>Report</c>, once found.
    /// </summary>
    static MethodInfo? s_note, s_report;

    /// <summary>
    /// Set when TWR was found without a usable API, or a call failed: not looked for or called again this session.
    /// </summary>
    static bool s_off;

    /// <summary>
    /// Tells TWR <paramref name="moment"/>, if TWR is installed: its History line, and its gossip in the town nearest <paramref name="at"/>
    /// within <see cref="TownReach"/>. False when TWR is not there or took neither.
    /// </summary>
    public static bool Tell(World world, PopulationData data, Vector3? at, WastelandMoment moment)
    {
        if (!Find()) return false;

        try
        {
            bool noted = moment.History is { } line && s_note!.Invoke(null, [line]) is true;
            bool told = moment.Gossip is { } gossip && at is { } where && TownNear(data, where) is { } town
                && s_report!.Invoke(null, ["bathhouse", town, "", gossip, Math.Clamp(moment.Weight, 0, 100), Source]) is true;
            return noted || told;
        }
        catch (Exception e)
        {
            s_off = true;
            world.Post(ModText.Format("Bathhouse: The Wasteland Remembers' API failed ({1}). Not told again this session.", e.GetBaseException().Message));
            return false;
        }
    }

    /// <summary>
    /// The name of the placed town nearest <paramref name="at"/> within <see cref="TownReach"/>, as the game shows it; null for none.
    /// </summary>
    public static string? TownNear(PopulationData data, Vector3 at)
    {
        string? best = null;
        float nearest = TownReach * TownReach;
        foreach (var site in data.Sites)
        {
            float dx = site.Position.X - at.X, dz = site.Position.Z - at.Z;
            if (dx * dx + dz * dz >= nearest) continue;

            nearest = dx * dx + dz * dz;
            best = site.Town.Name;
        }

        return string.IsNullOrWhiteSpace(best) ? null : best;
    }

    /// <summary>
    /// Looks TWR up when another assembly has loaded since the last look (mods load in any order). True when its API is usable.
    /// </summary>
    static bool Find()
    {
        if (s_note is not null) return !s_off;
        if (s_off) return false;

        var all = AppDomain.CurrentDomain.GetAssemblies();
        if (all.Length == s_assemblies) return false;

        s_assemblies = all.Length;
        var api = all.FirstOrDefault(a => a.GetName().Name == Assembly)?.GetType(Type, false);
        if (api is null) return false;

        return Bind(api);
    }

    /// <summary>
    /// Binds <c>Note</c> and <c>Report</c> on TWR's API type; switches the link off when the API is older than version 2 or has changed.
    /// </summary>
    static bool Bind(Type api)
    {
        int version = api.GetField("Version", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is int v ? v : 0;
        var note = api.GetMethod("Note", BindingFlags.Public | BindingFlags.Static, null, [typeof(string)], null);
        var report = api.GetMethod("Report", BindingFlags.Public | BindingFlags.Static, null,
            [typeof(string), typeof(string), typeof(string), typeof(string), typeof(int), typeof(string)], null);
        if (version < 2 || note?.ReturnType != typeof(bool) || report?.ReturnType != typeof(bool))
        {
            s_off = true;
            return false;
        }

        (s_note, s_report) = (note, report);
        return true;
    }
}
