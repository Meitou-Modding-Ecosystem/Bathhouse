using System.Reflection;
using Bathhouse.Bathing;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace Bathhouse.Tests;

/// <summary>
/// The "what's new" window: when it shows, that it fits a small screen with its Close button, and that closing it is kept for later sessions.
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

    [Fact]
    public void Closing_it_changes_the_registered_setting_so_the_game_keeps_it()
    {
        var target = new BathhouseSettings();
        var group = Group(target);
        var changed = new List<string>();
        group.Changed += s => changed.Add(s.Key);

        WhatsNew.KeepSeen(group, "0.1.78");

        Assert.Equal(new[] { nameof(BathhouseSettings.SeenVersion) }, changed);
        Assert.Equal("0.1.78", target.SeenVersion);
        Assert.False(group.Settings.Single(s => s.Key == nameof(BathhouseSettings.SeenVersion)).IsDefault);
        Assert.False(WhatsNew.Due(target.SeenVersion, Version.Parse("0.1.78")));
    }

    [Fact]
    public void A_kept_version_loaded_in_a_later_session_keeps_it_closed()
    {
        var first = new BathhouseSettings();
        var kept = new Dictionary<string, string>();
        var group = Group(first);
        group.Changed += s => kept[s.Key] = s.Text;
        WhatsNew.KeepSeen(group, "0.1.78");

        var later = new BathhouseSettings();
        Load(Group(later), kept);

        Assert.False(WhatsNew.Due(later.SeenVersion, Version.Parse("0.1.78")));
        Assert.True(WhatsNew.Due(later.SeenVersion, Version.Parse("0.1.79")));
    }

    [Fact]
    public void Without_a_settings_group_it_keeps_the_version_in_the_current_settings()
    {
        string previous = BathhouseSettings.Current.SeenVersion;
        try
        {
            WhatsNew.KeepSeen(null, "0.1.78");

            Assert.Equal("0.1.78", BathhouseSettings.Current.SeenVersion);
        }
        finally
        {
            BathhouseSettings.Current.SeenVersion = previous;
        }
    }

    /// <summary>
    /// Puts <paramref name="kept"/> onto <paramref name="group"/> as the game does with its saved values when the mod loads.
    /// </summary>
    static void Load(ModSettingsGroup group, IReadOnlyDictionary<string, string> kept) =>
        typeof(ModSettingsGroup).GetMethod("Load", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(IReadOnlyDictionary<string, string>)])!
            .Invoke(group, [kept]);

    /// <summary>
    /// The settings group the game makes for <paramref name="target"/> (its constructor is the engine's own).
    /// </summary>
    static ModSettingsGroup Group(BathhouseSettings target) =>
        (ModSettingsGroup)Activator.CreateInstance(typeof(ModSettingsGroup), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [BathhouseMod.Id, "Bathhouse", target], null)!;
}
