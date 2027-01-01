using System.Text.Json;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Bathhouse.Tests;

/// <summary>
/// The thank-you window (docs/bathhouse.md "Panels"): it opens once for each player, after the What's new windows, its links open their pages, and
/// every row fits in every language and on every screen.
/// </summary>
public sealed class ThanksWindowTests
{
    #region Opening

    [Fact]
    public void It_opens_once_a_world_is_ready_and_never_again_after_closing()
    {
        var rig = new Rig { Ready = false };
        Assert.Empty(rig.Arrange());

        rig.Ready = true;
        var controls = rig.Arrange();
        Assert.Contains(controls, c => c.Caption == ThanksWindow.Title);
        Assert.Equal(ThanksWindow.SlotName, rig.Slot);

        rig.Host.Dispatch(controls.Single(c => c.Caption == "X"));
        Assert.Empty(rig.Arrange());
        Assert.True(rig.Seen);
        Assert.Null(rig.Slot);
    }

    [Fact]
    public void It_waits_for_the_whats_new_windows()
    {
        var rig = new Rig { Waiting = true };
        Assert.Empty(rig.Arrange());

        rig.Waiting = false;
        rig.Slot = "other.mod";
        Assert.Empty(rig.Arrange());

        rig.Slot = null;
        Assert.NotEmpty(rig.Arrange());
    }

    [Fact]
    public void A_player_who_closed_it_before_never_sees_it()
    {
        var rig = new Rig { Seen = true };

        Assert.Empty(rig.Arrange());
        Assert.Null(rig.Slot);
    }

    [Fact]
    public void A_click_beside_it_neither_closes_it_nor_reaches_the_game()
    {
        var rig = new Rig();
        var backdrop = rig.Arrange().First(c => c.Type == "Button");

        Assert.Equal(new UiRect(0, 0, 1920, 1080), backdrop.Bounds);
        Assert.Equal(UiOverlayLayer.Popup, UiHost.LayerOf(backdrop));
        Assert.True(rig.Host.Dispatch(backdrop));
        Assert.NotEmpty(rig.Arrange());
        Assert.False(rig.Seen);
    }

    #endregion

    #region Links

    [Fact]
    public void Its_links_show_their_addresses_and_open_them()
    {
        var rig = new Rig();
        var controls = rig.Arrange();

        foreach (var (_, url) in ThanksWindow.Links) rig.Host.Dispatch(controls.Single(c => c.Caption == url));

        Assert.Equal(["https://steamcommunity.com/sharedfiles/filedetails/?id=3848783775", "https://discord.gg/AyWMqaPn9z"], rig.Browsed);
        Assert.NotEmpty(rig.Arrange());
    }

    #endregion

    #region Layout

    /// <summary>
    /// A small screen, the usual one, a wide one and a 4K one, each with the text as wide as the game draws it there and half as wide again.
    /// </summary>
    public static TheoryData<int, int, float> Screens => new()
    {
        { 1280, 720, 7 }, { 1280, 720, 10.5f },
        { 1920, 1080, 7 }, { 1920, 1080, 10.5f },
        { 3440, 1440, 9.3f },
        { 3840, 2160, 14 }, { 3840, 2160, 21 },
    };

    [Theory]
    [MemberData(nameof(Screens))]
    public void Every_row_fits_in_every_language(int width, int height, float charWidth)
    {
        float Measure(string text, float scale) => text.Sum(c => c > '\u2E80' ? 2 : 1) * charWidth * scale;
        foreach (var (language, message) in Messages())
        {
            var panel = new Rig().Window.Build(width, height, Measure, message).Children[1];
            float panelWidth = panel.Placement.Width.Pixels, panelHeight = panel.Placement.Height.Pixels;

            Assert.True(panelWidth <= width && panelHeight <= height, $"{language}: {panelWidth} by {panelHeight}");
            foreach (var node in panel.Children.Where(n => n.Text.Length > 0))
            {
                var place = node.Placement;
                float needs = Measure(node.Text, node.TextScale ?? 1);

                Assert.True(needs <= place.Width.Pixels + 0.1f, $"{language}: \"{node.Text}\" needs {needs} of {place.Width.Pixels}");
                Assert.True(place.Left.Pixels + place.Width.Pixels <= panelWidth, $"{language}: \"{node.Text}\" passes the edge");
                Assert.True(place.Top.Pixels + place.Height.Pixels <= panelHeight, $"{language}: \"{node.Text}\" passes the foot");
            }
        }
    }

    [Theory]
    [InlineData("one two three", new[] { "one two", "three" })]
    [InlineData("fait plaisir ! Si", new[] { "fait", "plaisir !", "Si" })]
    [InlineData("とても。うれしいです！よろしく", new[] { "とても。うれ", "しいです！よ", "ろしく" })]
    public void Rows_break_at_spaces_or_between_characters_but_never_before_closing_punctuation(string text, string[] rows) =>
        Assert.Equal(rows, ThanksWindow.Wrap(text, t => t.Sum(c => c > '\u2E80' ? 2 : 1), most: text[0] > '\u2E80' ? 12 : 9));

    /// <summary>
    /// The message in English and as each catalogue translates it.
    /// </summary>
    static IEnumerable<(string Language, string Message)> Messages()
    {
        yield return ("en_GB", ThanksWindow.Message);

        var mod = typeof(ThanksWindow).Assembly;
        foreach (string name in mod.GetManifestResourceNames().Where(n => n.StartsWith("GutenStructure.Locale.", StringComparison.Ordinal)))
        {
            using var stream = mod.GetManifestResourceStream(name)!;
            yield return (name, JsonSerializer.Deserialize<Dictionary<string, string>>(stream)![ThanksWindow.Message]);
        }
    }

    #endregion

    /// <summary>
    /// A window in a host, over local state: whether it was seen, whether a world is ready, whether What's new waits, the shared slot and the links
    /// opened.
    /// </summary>
    sealed class Rig
    {
        public bool Seen, Ready = true, Waiting;
        public string? Slot;
        public List<string> Browsed { get; } = [];
        public ThanksWindow Window { get; }
        public UiHost Host { get; } = new();

        public Rig()
        {
            Window = new ThanksWindow(() => Seen, () => Seen = true, () => Ready, () => Waiting, (() => Slot, s => Slot = s), Browsed.Add);
            Host.Register(Window);
        }

        /// <summary>
        /// The window's controls this frame on a 1920 by 1080 screen.
        /// </summary>
        public IReadOnlyList<UiControl> Arrange() => Host.Arrange(UiMode.Meitou, 1920, 1080, new UiBindings(),
            new Dictionary<string, UiRect> { [UiSlots.Overlay] = new(0, 0, 1920, 1080) });
    }
}
