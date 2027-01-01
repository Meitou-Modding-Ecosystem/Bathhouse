using System.Diagnostics;
using System.Numerics;
using System.Text;
using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace Bathhouse;

/// <summary>
/// The thank-you window (docs/bathhouse.md "Panels"): once for each player, the first time a world is ready, it thanks them for trying the mod and
/// asks for a review, with links to the Workshop page and the Discord that open in the browser. It waits for the What's new windows (its own mod's
/// and others', <see cref="WhatsNewWindow.OpenSlot"/>) and holds that slot while open, so no two windows stack. Only its X or Esc closes it, for
/// good (the hidden setting <see cref="BathhouseSettings.ThanksSeen"/>): it comes up while the player is clicking in the world, where a stray click
/// beside it would lose it unread. Host thread.
/// </summary>
/// <param name="seen">Whether the player has closed the window before.</param>
/// <param name="keep">Keeps the window as seen (must change the registered setting so the game saves it).</param>
/// <param name="ready">Whether a world is ready.</param>
/// <param name="waiting">Whether the mod's own What's new window has releases to list or lists them now.</param>
/// <param name="slot">Reads and sets the shared window slot (null: the process-wide <see cref="WhatsNewWindow.OpenSlot"/>).</param>
/// <param name="browse">Opens a link (null: in the system's browser).</param>
internal sealed class ThanksWindow(Func<bool> seen, Action keep, Func<bool> ready, Func<bool> waiting,
    (Func<string?> Get, Action<string?> Set)? slot = null, Action<string>? browse = null) : IUiExtension
{
    #region Setup

    /// <summary>
    /// The mod's Workshop page.
    /// </summary>
    public const string WorkshopUrl = "https://steamcommunity.com/sharedfiles/filedetails/?id=3848783775";

    /// <summary>
    /// The Meitou Discord's invite.
    /// </summary>
    public const string DiscordUrl = "https://discord.gg/AyWMqaPn9z";

    /// <summary>
    /// The window's title: the mod's name, so the player knows which mod speaks.
    /// </summary>
    public const string Title = "Bathhouse";

    /// <summary>
    /// The message.
    /// </summary>
    public static readonly string Message = ModText.Mark("Thanks so much for trying my first mod. Hitting 1,000 subscribers feels really cool! "
        + "If you would be so kind as to leave a review for the mod on Steam that would make my day. "
        + "Let me know if you have suggestions in the comments or on Discord.");

    /// <summary>
    /// The links under the message: what each leads to, and its address.
    /// </summary>
    public static readonly (string Head, string Url)[] Links =
    [
        (ModText.Mark("Steam Workshop Page"), WorkshopUrl),
        (ModText.Mark("Meitou Client Discord"), DiscordUrl),
    ];

    /// <summary>
    /// Adds the window to the mod, after <see cref="WhatsNewWindow.Add"/>: <paramref name="settings"/> is the group holding the hidden
    /// <see cref="BathhouseSettings.ThanksSeen"/>; <paramref name="ready"/> says when a world is ready. During <see cref="IMod.Initialize"/>.
    /// </summary>
    internal static ThanksWindow Add(ModContext context, ModSettingsGroup settings, WhatsNewWindow whatsNew, Func<bool> ready)
    {
        var mark = settings.Settings.FirstOrDefault(s => s.Key == nameof(BathhouseSettings.ThanksSeen))
            ?? throw new InvalidOperationException($"{context.Id}: its settings need a hidden bool {nameof(BathhouseSettings.ThanksSeen)}.");
        var window = new ThanksWindow(() => mark.Get() is true, () => mark.Set(true), ready, () => whatsNew.Shown.Count > 0);
        context.AddUi(window);
        return window;
    }

    public string Id => SlotName;

    #endregion

    #region State

    /// <summary>
    /// The shared slot's holder name for this window (another mod's window waits while it is open).
    /// </summary>
    public const string SlotName = BathhouseMod.Id + ".thanks";

    /// <summary>
    /// The shared window slot.
    /// </summary>
    readonly (Func<string?> Get, Action<string?> Set) _slot = slot ?? (
        () => AppDomain.CurrentDomain.GetData(WhatsNewWindow.OpenSlot) as string,
        holder => AppDomain.CurrentDomain.SetData(WhatsNewWindow.OpenSlot, holder));

    /// <summary>
    /// Whether the window is open now.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// Opens the window once a world is ready, the player has not closed it before, and no What's new window is waiting or open.
    /// </summary>
    public void Decide()
    {
        if (IsOpen || seen() || !ready() || waiting()) return;
        if (_slot.Get() is { } holder && holder != SlotName) return;

        _slot.Set(SlotName);
        IsOpen = true;
    }

    /// <summary>
    /// Closes the window for good and frees the shared slot.
    /// </summary>
    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        keep();
        if (_slot.Get() == SlotName) _slot.Set(null);
    }

    /// <summary>
    /// Opens the link <paramref name="url"/> in the system's browser; nothing on a host without one.
    /// </summary>
    static void Browse(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception)
        {
        }
    }

    #endregion

    #region Window

    /// <summary>
    /// The window's width and inner margin, the height of a row of the message, and the room a link's heading and its address take, in design
    /// units (<see cref="Zoom"/>).
    /// </summary>
    const float Width = 620, Margin = 20, Row = 24, LinkRow = 26;

    /// <summary>
    /// The tallest the window gets in any language, design units: what has to fit the screen.
    /// </summary>
    public const float MostHeight = 400;

    /// <summary>
    /// The title's text scale; the rest is at 1.
    /// </summary>
    const float TitleScale = 1.15f;

    /// <summary>
    /// The width the design reckons for an average character, design units.
    /// </summary>
    const float CharWidth = 7.2f;

    /// <summary>
    /// A sentence of everyday text, measured to tell how wide the player's text is drawn.
    /// </summary>
    const string Sample = "Let me know if you have suggestions in the comments.";

    /// <summary>
    /// The registered styles and actions.
    /// </summary>
    string _dim = "", _panel = "", _title = "", _text = "", _head = "", _link = "", _line = "", _x = "", _close = "", _open = "", _block = "";

    /// <summary>
    /// Registers the styles, the actions, Esc and the control, on the overlay's Popup layer.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        var blue = new Vector4(0.5f, 0.75f, 1, 1);
        _dim = registration.RegisterStyle("thanks-dim", new UiStyle { Background = new Vector4(0, 0, 0, 0.45f) });
        _panel = registration.RegisterStyle("thanks-panel", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.97f) });
        _title = registration.RegisterStyle("thanks-title", Label(new Vector4(0.95f, 0.85f, 0.55f, 1)));
        _text = registration.RegisterStyle("thanks-text", Label(new Vector4(0.92f, 0.92f, 0.88f, 1)));
        _head = registration.RegisterStyle("thanks-head", Label(new Vector4(0.85f, 0.75f, 0.5f, 1)));
        _link = registration.RegisterStyle("thanks-link", Label(blue) with { Hover = new Vector4(0.5f, 0.75f, 1, 0.2f) });
        _line = registration.RegisterStyle("thanks-line", new UiStyle { Background = blue });
        _x = registration.RegisterStyle("thanks-x", new UiStyle
        {
            Background = new Vector4(0.24f, 0.21f, 0.16f, 1),
            Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
            Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
            TextAlign = "Center",
        });
        _close = registration.RegisterAction("thanks-close", _ => Close());
        _open = registration.RegisterAction("thanks-open", context => (browse ?? Browse)(context.Argument));
        _block = registration.RegisterAction("thanks-block", _ => { });
        registration.AddKeyInput(Key);
        string control = registration.RegisterControl("thanks", Frame);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 31);
    }

    /// <summary>
    /// A label style in <paramref name="colour"/>.
    /// </summary>
    static UiStyle Label(Vector4 colour) => new() { Text = colour, TextAlign = "Left VCenter" };

    /// <summary>
    /// Esc closes the window while it is open.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || !IsOpen) return false;

        Close();
        return true;
    }

    /// <summary>
    /// The window this frame: first, whether to open it.
    /// </summary>
    UiNode Frame(UiFrameContext frame)
    {
        Decide();
        if (!IsOpen) return new UiNode("thanks") { Visible = false };

        return Build(frame.Viewport.Width, frame.Viewport.Height, (text, scale) => frame.Measure(text, scale: scale).X, ModText.Get(Message));
    }

    /// <summary>
    /// The window on a <paramref name="screenWidth"/> by <paramref name="screenHeight"/> pixel screen whose text is as wide as
    /// <paramref name="measure"/> gives for a text and its scale (0: not known): a dim backdrop that keeps clicks from the game, under the panel
    /// with the title, the <paramref name="message"/> and the links.
    /// </summary>
    public UiNode Build(float screenWidth, float screenHeight, Func<string, float, float> measure, string message)
    {
        var root = new UiNode("thanks") { Pickable = false, Layer = UiOverlayLayer.Popup };
        root.Children.Add(new UiNode("thanks-backdrop", UiNodeKind.Button) { Style = _dim, Action = _block });

        var zoom = Zoom.Of(screenWidth, screenHeight, measure);
        List<UiNode> nodes =
        [
            Text(zoom, "thanks-title", Title, 14, 30, _title, TitleScale),
            new("thanks-x", UiNodeKind.Button)
            {
                Placement = zoom.At(Width - Margin - 30, 14, 30, 30), Style = _x, Text = "X", TextScale = zoom.Text, Action = _close,
            },
        ];
        float y = AddMessage(nodes, zoom, message, 60);
        foreach (var (head, url) in Links) y = AddLink(nodes, zoom, head, url, y + 12);

        var panel = new UiNode("thanks-panel") { Placement = zoom.Centred(Width, y + Margin), Style = _panel };
        panel.Children.AddRange(nodes);
        root.Children.Add(panel);
        return root;
    }

    /// <summary>
    /// Adds the rows of <paramref name="message"/> from <paramref name="y"/>; the y under them.
    /// </summary>
    float AddMessage(List<UiNode> nodes, Zoom zoom, string message, float y)
    {
        foreach (string row in Wrap(message, zoom.WidthOf, Width - Margin * 2))
        {
            nodes.Add(Text(zoom, $"thanks-row{nodes.Count}", row, y, Row, _text));
            y += Row;
        }

        return y;
    }

    /// <summary>
    /// Adds a link from <paramref name="y"/>: its heading, then its address, underlined, which opens it when clicked. The y under them.
    /// </summary>
    float AddLink(List<UiNode> nodes, Zoom zoom, string head, string url, float y)
    {
        nodes.Add(Text(zoom, $"thanks-head{nodes.Count}", ModText.Get(head), y, LinkRow, _head));
        y += LinkRow;
        float width = Math.Min(zoom.WidthOf(url), Width - Margin * 2);
        nodes.Add(new UiNode($"thanks-link{nodes.Count}", UiNodeKind.Button)
        {
            Placement = zoom.At(Margin, y, width, LinkRow), Style = _link, Text = url, TextScale = zoom.Text, Action = _open, Argument = url,
        });
        nodes.Add(new UiNode($"thanks-line{nodes.Count}")
        {
            Placement = zoom.At(Margin, y + LinkRow - 3, width, 1), Style = _line, Pickable = false,
        });
        return y + LinkRow;
    }

    /// <summary>
    /// A row of text across the window.
    /// </summary>
    static UiNode Text(Zoom zoom, string id, string text, float top, float height, string style, float scale = 1) =>
        new(id, UiNodeKind.Label)
        {
            Placement = zoom.At(Margin, top, Width - Margin * 2, height), Style = style, Text = text, TextScale = zoom.Text * scale,
        };

    /// <summary>
    /// <paramref name="text"/> in rows at most <paramref name="most"/> wide by <paramref name="width"/>, broken at spaces and, in a script written
    /// without them, between characters (never before closing punctuation). A word wider than a row gets a row of its own.
    /// </summary>
    public static IReadOnlyList<string> Wrap(string text, Func<string, float> width, float most)
    {
        var rows = new List<string>();
        string row = "";
        foreach (string piece in Pieces(text))
        {
            string longer = row + piece;
            if (row.Length > 0 && width(longer.TrimEnd()) > most)
            {
                rows.Add(row.TrimEnd());
                longer = piece;
            }

            row = longer;
        }

        if (row.Length > 0) rows.Add(row.TrimEnd());
        return rows;
    }

    /// <summary>
    /// The pieces of <paramref name="text"/> a row may end after: a word with its space, or a character of Chinese or Japanese with the punctuation
    /// that closes it.
    /// </summary>
    static IEnumerable<string> Pieces(string text)
    {
        var piece = new StringBuilder();
        for (int k = 0; k < text.Length; k++)
        {
            piece.Append(text[k]);
            bool last = k == text.Length - 1;
            bool mayBreak = last || (text[k] == ' ' || Unspaced(text[k]) || Unspaced(text[k + 1])) && !Closes(text[k + 1]);
            if (!mayBreak) continue;

            yield return piece.ToString();
            piece.Clear();
        }
    }

    /// <summary>
    /// Whether <paramref name="c"/> belongs to a script written without spaces (kana, Chinese characters, their punctuation and full-width forms).
    /// </summary>
    static bool Unspaced(char c) => c is >= '\u3000' and <= '\u30FF' or >= '\u4E00' and <= '\u9FFF' or >= '\uFF00' and <= '\uFFEF';

    /// <summary>
    /// Whether <paramref name="c"/> may not start a row: a space, closing punctuation, a small kana or the long vowel mark.
    /// </summary>
    static bool Closes(char c) => " 、。，．！？：；）」』】ーっゃゅょッャュョァィゥェォ,.!?:;)".Contains(c);

    /// <summary>
    /// The window's size on a screen: a mod window's places are pixels, while the game draws text at the screen's size, so the window grows with the
    /// player's text, and never past the screen.
    /// </summary>
    /// <param name="Scale">Screen pixels per design unit.</param>
    /// <param name="Text">The share of its usual size the text is drawn at: 1, or less where the screen holds no more.</param>
    /// <param name="Measure">A text's width in pixels at a text scale; 0 where the text cannot be measured.</param>
    readonly record struct Zoom(float Scale, float Text, Func<string, float, float> Measure)
    {
        /// <summary>
        /// The size on a <paramref name="screenWidth"/> by <paramref name="screenHeight"/> pixel screen.
        /// </summary>
        public static Zoom Of(float screenWidth, float screenHeight, Func<string, float, float> measure)
        {
            float wanted = measure(Sample, 1) / (Sample.Length * CharWidth);
            if (!(wanted > 0)) wanted = screenHeight / 1080;
            wanted = Math.Clamp(wanted, 1, 4);

            float fit = Math.Min(screenWidth * 0.96f / Width, screenHeight * 0.96f / MostHeight);
            float scale = Math.Min(wanted, fit);
            return new Zoom(scale, scale / wanted, measure);
        }

        /// <summary>
        /// The width of <paramref name="text"/>, design units: as measured, else by the design's average character.
        /// </summary>
        public float WidthOf(string text)
        {
            float measured = Measure(text, Text);
            return measured > 0 ? measured / Scale : text.Sum(c => Unspaced(c) ? 2 * CharWidth : CharWidth);
        }

        /// <summary>
        /// A place in the window, from design units.
        /// </summary>
        public UiPlacement At(float left, float top, float width, float height) =>
            new(width * Scale, height * Scale, Left: left * Scale, Top: top * Scale);

        /// <summary>
        /// The place of a window <paramref name="width"/> by <paramref name="height"/> design units in the middle of the screen.
        /// </summary>
        public UiPlacement Centred(float width, float height) =>
            new(width * Scale, height * Scale, Left: new UiLength(-width * Scale / 2, 0.5f), Top: new UiLength(-height * Scale / 2, 0.5f));
    }

    #endregion
}
