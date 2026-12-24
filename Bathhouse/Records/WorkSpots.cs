using System.Numerics;
using Meitou.Simulation.Construction;

namespace Bathhouse.Records;

/// <summary>
/// Where people stand to work or use a piece (docs/bathhouse.md "Work spots"): in front of it (its local +Z, the side its model faces,
/// docs/structures.md), <see cref="Clearance"/> past its front face. The machines' operators stand there (a use node on the machine), and so do
/// staff taking or putting goods and bathers stepping into a tub. The check-in counter's clerk stands on its other side (<see cref="Behind"/>).
/// </summary>
public static class WorkSpots
{
    /// <summary>
    /// Ground units (0.1 m) between a piece's front face and where a person stands: room for a body, so nobody stands inside the model.
    /// </summary>
    public const float Clearance = 6;

    /// <summary>
    /// How near its use node a machine's operator works (the functionality's <c>use range</c>; the game's Textiles has 40): close, so the operator
    /// walks up to the spot instead of stopping anywhere within reach of it.
    /// </summary>
    public const float OperatorReach = 10;

    /// <summary>
    /// Ground units each front use node sits beside the work spot, across the piece's front (local X): the game takes a machine's position marker
    /// from its use nodes only when it has two or more, and with fewer works it from its origin, inside the model (docs/bathhouse.md "Work spots").
    /// </summary>
    const float NodeSpread = 3;

    /// <summary>
    /// A front spot for a piece without a measured face: 15 units out.
    /// </summary>
    const float Unmeasured = 15;

    /// <summary>
    /// Each piece's front face, in ground units from its origin along local +Z: its own model's extent at its finished height (the structure
    /// import scales the model to the .json <c>height</c> and centres it).
    /// </summary>
    static readonly Dictionary<string, float> Faces = new()
    {
        [Ids.SmallTub] = 6.3f,
        [Ids.MediumTub] = 6.7f,
        [Ids.LargeTub] = 13.0f,
        [Ids.OilBath] = 9.2f,
        [Ids.BloodBath] = 6.2f,
        [Ids.MassageStation] = 3.3f,
        [Ids.Counter] = 5.2f,
        [Ids.Lockers] = 3.8f,
        [Ids.Hamper] = 3.9f,
        [Ids.RobeHamper] = 5.4f,
        [Ids.RobeRack] = 3.9f,
        [Ids.TowelRack] = 2.7f,
        [Ids.SoapShelf] = 2.6f,
        [Ids.TeaTable] = 8.7f,
        [Ids.TeaShelf] = 3.0f,
        [Ids.TeawareShelf] = 2.4f,
        [Ids.TeaSetCabinet] = 3.2f,
        [Ids.UsedTeaRack] = 2.7f,
        [Ids.TowelLoom] = 11.2f,
        [Ids.SoapPress] = 5.4f,
        [Ids.TeaDryer] = 5.6f,
        [Ids.Kiln] = 10.7f,
        [Ids.WashingMachine] = 4.6f,
        [Ids.TeaBench] = 4.5f,
        [Ids.Cistern] = 5.0f,
    };

    /// <summary>
    /// A front use node's turn about Y, in radians: -90 degrees, as the game's own front nodes are (the Shop Counter's and the Cooking Stove's at
    /// local +Z), so the node's marker (its local -X) points back at the piece. The build ghost draws it as the green arrow.
    /// </summary>
    public const float NodeYaw = -MathF.PI / 2;

    /// <summary>
    /// The turn of a use node behind a piece, the other way round from <see cref="NodeYaw"/>, so its marker points at the piece from there.
    /// </summary>
    public const float BehindYaw = -NodeYaw;

    /// <summary>
    /// The pieces with a measured front.
    /// </summary>
    public static IEnumerable<string> Pieces => Faces.Keys;

    /// <summary>
    /// Whether a piece has a measured front, so a work spot and a use node of its own.
    /// </summary>
    public static bool Measured(string record) => Faces.ContainsKey(record);

    /// <summary>
    /// How far in front of its origin a piece's spot is.
    /// </summary>
    public static float Out(string record) => Faces.TryGetValue(record, out float face) ? face + Clearance : Unmeasured;

    /// <summary>
    /// The piece's spot in its own frame.
    /// </summary>
    public static Vector3 Local(string record) => new(0, 0, Out(record));

    /// <summary>
    /// The piece's two front use nodes in its own frame: either side of its spot.
    /// </summary>
    public static Vector3[] Nodes(string record) => [Local(record) - new Vector3(NodeSpread, 0, 0), Local(record) + new Vector3(NodeSpread, 0, 0)];

    /// <summary>
    /// The spot behind a piece in its own frame: as far out as its front spot, since a model's origin is its middle.
    /// </summary>
    public static Vector3 LocalBehind(string record) => -Local(record);

    /// <summary>
    /// Every use node a piece gets, in its own frame, with its turn about Y: the two in front, and the check-in counter's behind it where its clerk
    /// stands. The build ghost draws each as a green marker and hides one that is blocked, so a counter too near a wall shows no clerk's spot.
    /// </summary>
    public static IEnumerable<(Vector3 At, float Yaw)> UseNodes(string record)
    {
        foreach (var at in Nodes(record)) yield return (at, NodeYaw);

        if (record == Ids.Counter) yield return (LocalBehind(record), BehindYaw);
    }

    /// <summary>
    /// The spot behind a piece in the world: where the check-in counter's clerk stands.
    /// </summary>
    public static Vector3 Behind(BuildSite site) => site.Position + Vector3.Transform(LocalBehind(site.Record), site.Rotation);

    /// <summary>
    /// The piece's spot in the world.
    /// </summary>
    public static Vector3 Front(BuildSite site) => site.Position + Vector3.Transform(Local(site.Record), site.Rotation);
}
