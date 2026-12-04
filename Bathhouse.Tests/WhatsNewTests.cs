using Bathhouse.Bathing;
using Meitou.Game.Ui;

namespace Bathhouse.Tests;

/// <summary>
/// The "what's new" window: when it shows and that it fits a small screen with its Close button.
/// </summary>
public sealed class WhatsNewTests
{
    [Theory]
    [InlineData("", "0.1.74", true)]
    [InlineData("0.1.72", "0.1.74", true)]
    [InlineData("0.1.74", "0.1.74", false)]
    [InlineData("0.1.75", "0.1.74", false)]
    [InlineData("rubbish", "0.1.74", true)]
    public void It_shows_until_this_version_was_seen(string seen, string current, bool due) =>
        Assert.Equal(due, WhatsNew.Due(seen, Version.Parse(current)));

    [Fact]
    public void It_lists_every_change_whole_and_fits_a_small_screen_with_one_close_button()
    {
        var keys = new LedgerKeys("w", "t", "h", "x", "i", "b", "tab", "close", "", "", "", "", "news");

        var window = WhatsNew.Lay(keys, 1280).Build();
        string text = string.Join(" ", window.Children.Where(n => n.Text is not null && n.Kind != UiNodeKind.Button).Select(n => n.Text));

        Assert.True(window.Placement.Width.Pixels <= 1280);
        Assert.True(LedgerRows.Top + window.Placement.Height.Pixels <= 720);
        Assert.Contains(window.Children, n => n.Text == "Close" && n.Action == "close");
        Assert.DoesNotContain(window.Children, n => n.Text == "Okay!");
        Assert.All(WhatsNew.Changes, change => Assert.Contains(change, text));
    }
}
