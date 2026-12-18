using GutenStructure.Localisation;
using Bathhouse.Network;
using Meitou.Game.Ui;

namespace Bathhouse.Bathing;

/// <summary>
/// The pieces' bars under the Condition bar in the selected building's panel (docs/bathhouse.md "Panels"), as <see cref="PanelBars"/> works them
/// out: what each piece needs and what it is linked to. The button column keeps only the buttons. Added through the engine's building panel
/// bars (<see cref="UiRegistration.AddBuildingRows"/>); display only, on the host's thread, from the published view.
/// </summary>
public static class ConditionBars
{
    /// <summary>
    /// The view of the snapshot shown (set by the mod's entry).
    /// </summary>
    public static Func<BathhouseView?> View { get; set; } = () => null;

    /// <summary>
    /// Adds the bars to the panel.
    /// </summary>
    public static void Register(UiRegistration registration) => registration.AddBuildingRows(Rows);

    /// <summary>
    /// The selected piece's bars: none for a piece the system keeps none for.
    /// </summary>
    static IEnumerable<UiBuildingRow> Rows(UiBuildingContext context) => For(View(), context.Building.SiteId);

    /// <summary>
    /// The bars <paramref name="view"/> holds for <paramref name="site"/>, as panel rows (the fraction as the bar's fill).
    /// </summary>
    public static IEnumerable<UiBuildingRow> For(BathhouseView? view, string? site) =>
        site is not null && view?.BarsOf(site) is { } bars
            ? bars.Select(bar => new UiBuildingRow(ModText.Get(bar.Name), bar.Fraction, ModText.Get(bar.Value), ModText.Get(bar.Tip)))
            : [];
}
