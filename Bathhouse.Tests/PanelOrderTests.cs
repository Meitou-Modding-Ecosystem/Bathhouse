using Bathhouse.Bathing;
using Meitou.Game.Ui;

namespace Bathhouse.Tests;

/// <summary>
/// <see cref="PanelOrder.At"/> (docs/bathhouse.md "Panel order"): sets a panel line's priority where the engine has one, and leaves it alone
/// where it has none.
/// </summary>
public sealed class PanelOrderTests
{
    /// <summary>
    /// A button type with the engine's priority property, as a Meitou that orders the panel has it.
    /// </summary>
    sealed record WithPriority(string Caption)
    {
        public int Priority { get; init; }
    }

    [Fact]
    public void Sets_the_priority_where_the_type_has_one()
    {
        var button = new WithPriority("Take a bath").At(PanelOrder.Own);

        Assert.Equal(PanelOrder.Own, button.Priority);
    }

    [Fact]
    public void Returns_the_same_line_on_any_engine()
    {
        var button = new UiBuildingAction("Take a bath", null, () => { });

        Assert.Same(button, button.At(PanelOrder.Own));
    }
}
