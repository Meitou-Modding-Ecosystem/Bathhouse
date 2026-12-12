using System.Numerics;
using Meitou.Modding;
using Meitou.Game.Ui;

namespace Bathhouse.Bathing;

/// <summary>
/// The "what's new" window (docs/bathhouse.md "Panels"): once a world runs, it lists what changed for players since <see cref="Since"/> until
/// the player presses Close, which keeps this version in the hidden <see cref="BathhouseSettings.SeenVersion"/> setting, so it shows again only
/// after an update.
/// </summary>
public sealed class WhatsNew(Func<bool> inGame, Func<ModSettingsGroup?> settings) : IUiExtension
{
    #region Changes

    /// <summary>
    /// The version the list starts after.
    /// </summary>
    public const string Since = "0.1.72";

    /// <summary>
    /// What changed for players since <see cref="Since"/>, one line each.
    /// </summary>
    public static readonly IReadOnlyList<string> Changes =
    [
        "With Universal Wasteland Expansion, everything its Interior Decorating Items and Houseplants research unlocks counts as a decoration.",
        "The Soothed buff's +5 Toughness and Athletics are flat now: other mods' multipliers no longer scale them.",
        "A full massage leaves the guest Massaged for 6 hours, which other mods (a sleep mod) can read.",
        "Ranks: soaks scoring 100% or more (bonuses included) earn a point, complaints lose one. 10 points raise your rank, up to rank 5.",
        "Each rank lets 2 more bathers come in a group, and 30% of groups come from the better guests your rank has unlocked.",
        "The review board's panel shows your rank and sets the most bathers per group, up to what you have unlocked.",
        "Bigger baths: medium, oil and blood baths add 10% quality, large baths 20%, shown in the reviews as \"bath size\".",
        "A scrub cleans the whole tub in 0.75 h (the blood bath 2 h), so a large bath is four times as quick to keep clean per bather.",
        "A tub's cleanliness bar fills from 1/10 to 10/10 while it is scrubbed.",
        "The ledger and review board window is wider and fits your screen.",
        "Selecting a waiting guest shows what it waits for and how long it will keep waiting, on Meitou versions with mod statuses.",
        "With The Wasteland Remembers, the world remembers your first paying guest, guests' fights and groups lost on the road.",
        "A bathhouse piece's own buttons stand above other mods' buttons on its panel, on Meitou versions that order them.",
    ];

    #endregion

    #region Window

    /// <summary>
    /// The window's width: as wide as the screen allows, at most the ledger's narrowest.
    /// </summary>
    const float Width = LedgerRows.LeastWidth;

    /// <summary>
    /// The registered styles and actions (the ledger's keys, reused for its look).
    /// </summary>
    LedgerKeys _keys = new("", "", "", "", "", "", "", "", "", "", "", "", "");

    /// <summary>
    /// Whether the player closed the window this session (the setting keeps it for later sessions).
    /// </summary>
    bool _closed;

    public string Id => BathhouseMod.Id + ".news";

    public void Register(UiRegistration registration)
    {
        _keys = new LedgerKeys(
            registration.RegisterStyle("news-window", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.96f) }),
            registration.RegisterStyle("news-title", Text(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f)),
            registration.RegisterStyle("news-head", Text(new Vector4(0.85f, 0.75f, 0.5f, 1), 1)),
            registration.RegisterStyle("news-text", Text(new Vector4(0.92f, 0.92f, 0.88f, 1), 1)),
            registration.RegisterStyle("news-hint", Text(new Vector4(0.7f, 0.7f, 0.66f, 1), 0.9f)),
            registration.RegisterStyle("news-button", Button()),
            registration.RegisterStyle("news-tab", Button()),
            registration.RegisterAction("news-close", _ => Closed()),
            "", "", "", "", registration.Key("news"));

        string control = registration.RegisterControl("news", frame => Window(frame.Viewport.Width));
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 11);
    }

    /// <summary>
    /// Whether a player who last saw <paramref name="seen"/> ("" for never) is shown the list on version <paramref name="current"/>.
    /// </summary>
    public static bool Due(string seen, Version current) => !Version.TryParse(seen, out var last) || last < current;

    /// <summary>
    /// The mod's version (meitou.json's, which the assembly carries) as major.minor.patch.
    /// </summary>
    public static Version Current
    {
        get
        {
            var full = typeof(WhatsNew).Assembly.GetName().Version ?? new Version(0, 0, 0);
            return new Version(full.Major, full.Minor, Math.Max(0, full.Build));
        }
    }

    /// <summary>
    /// The window's node this frame on a screen <paramref name="screenWidth"/> pixels wide: hidden outside a world, once closed, or when this
    /// version's list was seen.
    /// </summary>
    UiNode Window(float screenWidth)
    {
        if (_closed || !inGame() || !Due(BathhouseSettings.Current.SeenVersion, Current)) return new UiNode(_keys.Window) { Visible = false };

        var rows = Lay(_keys, Math.Min(screenWidth, Width + 2 * LedgerRows.ScreenGap));
        return rows.Build();
    }

    /// <summary>
    /// The window's lines: the title, each change wrapped to the width, under the title's Close button.
    /// </summary>
    public static LedgerRows Lay(LedgerKeys keys, float screenWidth)
    {
        var rows = new LedgerRows(keys, screenWidth);
        rows.Title($"Bathhouse {Current}: what's new", []);
        rows.Head($"Since {Since}");
        foreach (string change in Changes)
        {
            var lines = LedgerRows.Wrap("- " + change, rows.Inner);
            foreach (string line in lines) rows.Text(line);
        }

        return rows;
    }

    /// <summary>
    /// Closes the window and keeps this version as seen.
    /// </summary>
    void Closed()
    {
        _closed = true;
        KeepSeen(settings(), Current.ToString());
    }

    /// <summary>
    /// Keeps <paramref name="version"/> as seen through the registered setting of <paramref name="group"/>, whose change the game keeps for
    /// later sessions (Bathhouse #224); straight in <see cref="BathhouseSettings.Current"/> only when there is no group. The setting writes its
    /// own object: writing that first would make <see cref="ModSetting.Set"/> see no change, so the game would never keep it.
    /// </summary>
    public static void KeepSeen(ModSettingsGroup? group, string version)
    {
        var seen = group?.Settings.FirstOrDefault(s => s.Key == nameof(BathhouseSettings.SeenVersion));
        if (seen is null)
        {
            BathhouseSettings.Current.SeenVersion = version;
            return;
        }

        seen.Set(version);
    }

    /// <summary>
    /// A label style in <paramref name="colour"/> at <paramref name="scale"/>.
    /// </summary>
    static UiStyle Text(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    /// <summary>
    /// The button style.
    /// </summary>
    static UiStyle Button() => new()
    {
        Background = new Vector4(0.45f, 0.36f, 0.2f, 1),
        Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
        Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
        TextAlign = "Center",
    };

    #endregion
}
