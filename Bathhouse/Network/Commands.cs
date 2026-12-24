using Bathhouse.Bathing;
using Bathhouse.Customers;
using Bathhouse.Staffing;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;

namespace Bathhouse.Network;

/// <summary>
/// The bathhouse's commands across machines (docs/bathhouse.md "Multiplayer"): each command type's codec and the check a server runs on one a
/// joined player sends. A player may switch, price or staff only their own faction's pieces, and change only their own faction's business; a
/// service or staff role the mod does not have is refused (it would index past the price list or give another job type).
/// </summary>
public static class Commands
{
    /// <summary>
    /// The most characters a seat's selection may send at once: more than any squad.
    /// </summary>
    public const int MaxCharacters = 256;

    /// <summary>
    /// Registers every command type of the mod.
    /// </summary>
    public static void Register(ModContext context) => Register(new ContextSink(context));

    /// <summary>
    /// Hands every command type of the mod to <paramref name="sink"/>.
    /// </summary>
    public static void Register(ICommandSink sink)
    {
        Pieces(sink);
        Business(sink);
        sink.Add("send-customers", Codec<SendCustomersCommand>.Of(WriteSend, ReadSend), static (_, c) => c.Seat == 0);
    }

    #region Pieces

    /// <summary>
    /// The piece panels' buttons: each names a piece the sender's faction owns.
    /// </summary>
    static void Pieces(ICommandSink sink)
    {
        sink.Add("bathe", Codec<BatheCommand>.Of(static (w, c) => w.Write(c.Tub), static (r, t) => new BatheCommand(r.ReadString()) { Tick = t }),
            static (world, c) => OwnsSite(world, c, c.Tub));
        sink.Add("open-piece", Codec<OpenPieceCommand>.Of(WriteOpenPiece, ReadOpenPiece), static (world, c) => OwnsSite(world, c, c.Site));
        sink.Add("assign-staff", Codec<AssignStaffCommand>.Of(WriteAssign, ReadAssign),
            static (world, c) => Enum.IsDefined(c.Role) && OwnsSite(world, c, c.Site));
        sink.Add("keep-debuff", Codec<KeepDebuffCommand>.Of(WriteKeep, ReadKeep), static (world, c) => Plays(world, c));
    }

    static void WriteOpenPiece(BinaryWriter w, OpenPieceCommand c)
    {
        w.Write(c.Site);
        w.Write(c.Open);
    }

    static OpenPieceCommand ReadOpenPiece(BinaryReader r, long tick) => new(r.ReadString(), r.ReadBoolean()) { Tick = tick };

    static void WriteAssign(BinaryWriter w, AssignStaffCommand c)
    {
        w.Write(c.Site);
        w.Write((int)c.Role);
    }

    static AssignStaffCommand ReadAssign(BinaryReader r, long tick) => new(r.ReadString(), (StaffRole)r.ReadInt32()) { Tick = tick };

    static void WriteKeep(BinaryWriter w, KeepDebuffCommand c)
    {
        w.Write(c.Effect);
        w.Write(c.Keep);
    }

    static KeepDebuffCommand ReadKeep(BinaryReader r, long tick) => new(r.ReadString(), r.ReadBoolean()) { Tick = tick };

    #endregion

    #region Business

    /// <summary>
    /// The ledger's and the review board's switches: each changes the sender's own faction's business.
    /// </summary>
    static void Business(ICommandSink sink)
    {
        sink.Add("open", Codec<OpenCommand>.Of(static (w, c) => w.Write(c.Open), static (r, t) => new OpenCommand(r.ReadBoolean()) { Tick = t }),
            static (world, c) => Plays(world, c));
        sink.Add("group-limit", Codec<GroupLimitCommand>.Of(static (w, c) => w.Write(c.Most),
            static (r, t) => new GroupLimitCommand(r.ReadInt32()) { Tick = t }), static (world, c) => Plays(world, c));
        sink.Add("price", Codec<PriceCommand>.Of(WritePrice, ReadPrice),
            static (world, c) => Enum.IsDefined(c.Service) && Plays(world, c));
    }

    static void WritePrice(BinaryWriter w, PriceCommand c)
    {
        w.Write((int)c.Service);
        w.Write(c.Percent);
    }

    static PriceCommand ReadPrice(BinaryReader r, long tick) => new((Service)r.ReadInt32(), r.ReadInt32()) { Tick = tick };

    static void WriteSend(BinaryWriter w, SendCustomersCommand c)
    {
        w.Write(c.Kind);
        w.Write(c.Tea);
    }

    static SendCustomersCommand ReadSend(BinaryReader r, long tick) => new(r.ReadString(), r.ReadBoolean()) { Tick = tick };

    #endregion

    #region Checks

    /// <summary>
    /// The faction of the seat <paramref name="command"/> came from, or -1.
    /// </summary>
    public static int SeatFaction(World world, SimCommand command) =>
        world.Players.SeatOf(command) is { Faction.Index: >= 0 and var faction } ? faction : -1;

    /// <summary>
    /// The faction a command acts for: its seat's, else the host's (a command of the world's own).
    /// </summary>
    public static int FactionOf(World world, SimCommand command) => SeatFaction(world, command) is >= 0 and var f ? f : world.Player.Faction;

    /// <summary>
    /// The characters a command sends: its seat's selection (a copy, at most <see cref="MaxCharacters"/>), else the host's.
    /// </summary>
    public static IReadOnlyList<CharacterId> SelectionOf(World world, SimCommand command) =>
        [.. (world.Players.SeatOf(command)?.Selection ?? world.Player.Selection).Take(MaxCharacters)];

    /// <summary>
    /// Whether the sender plays a faction.
    /// </summary>
    public static bool Plays(World world, SimCommand command) => SeatFaction(world, command) >= 0;

    /// <summary>
    /// Whether the building <paramref name="site"/> belongs to the sender's faction.
    /// </summary>
    public static bool OwnsSite(World world, SimCommand command, string site) =>
        SeatFaction(world, command) is >= 0 and var faction && world.Buildings.Find(site) is { } building && building.Owner == faction;

    #endregion
}

/// <summary>
/// Where the mod's command types go: the mod's context in the game, a list in the tests.
/// </summary>
public interface ICommandSink
{
    /// <summary>
    /// Takes the command type <typeparamref name="T"/> by <paramref name="name"/>, with its codec and its check.
    /// </summary>
    void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand;
}

/// <summary>
/// Registers command types with the mod's context.
/// </summary>
sealed class ContextSink(ModContext context) : ICommandSink
{
    public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
        context.RegisterCommand(name, codec, allow);
}

/// <summary>
/// A command codec from a writer and a reader.
/// </summary>
public sealed class Codec<T>(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) : ICommandCodec<T> where T : SimCommand
{
    /// <summary>
    /// The codec of <paramref name="write"/> and <paramref name="read"/>.
    /// </summary>
    public static Codec<T> Of(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) => new(write, read);

    public void Write(BinaryWriter writer, T command) => write(writer, command);

    public T Read(BinaryReader reader, long tick) => read(reader, tick);
}
