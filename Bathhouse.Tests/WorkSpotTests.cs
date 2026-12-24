using System.Numerics;
using System.Text.Json;
using Bathhouse.Records;
using Meitou.Simulation.Construction;

namespace Bathhouse.Tests;

/// <summary>
/// The pieces' work spots and use nodes against their own models in <c>Bathhouse/Structures</c> (docs/bathhouse.md "Work spots"): every piece
/// people take goods from, put goods in, operate or soak in has a measured front, and that front is the model's own, so its spot and nodes stand
/// clear of the model where people can reach them.
/// </summary>
public sealed class WorkSpotTests
{
    /// <summary>
    /// The pieces with a model of their own that nobody works at or uses from a spot: ornaments, the boiler (lit from its panel), the review board,
    /// and the massage bed (it keeps its stand-in's own use nodes).
    /// </summary>
    static readonly HashSet<string> Unworked =
    [
        Ids.Statue, Ids.ZenGarden, Ids.TeaDisplay, Ids.ReviewBoard, Ids.MonkeyWallArt, Ids.OkranDiorama, Ids.BonedogStatue, Ids.GorilloStatue,
        Ids.Boiler, Ids.MassageBed,
    ];

    /// <summary>
    /// How far (ground units) a measured face may fall short of its model's front before the spot counts as inside the model's reach.
    /// </summary>
    const float Slack = 0.05f;

    /// <summary>
    /// The pieces with a model of their own, each with its look's structure name.
    /// </summary>
    public static TheoryData<string, string> ModelledPieces()
    {
        var names = StructureNames();
        var data = new TheoryData<string, string>();
        foreach (var piece in AllIds())
        {
            if (Ids.LookOf(piece) is { } look) data.Add(piece, names[Block(look)]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ModelledPieces))]
    public void Every_worked_piece_has_a_measured_front(string piece, string model)
    {
        if (Unworked.Contains(piece)) return;

        Assert.True(WorkSpots.Measured(piece), $"{piece} ({model}) has no measured front, so its spot is guessed and it has no use nodes");
    }

    [Theory]
    [MemberData(nameof(ModelledPieces))]
    public void A_measured_front_reaches_its_models_front(string piece, string model)
    {
        if (!WorkSpots.Measured(piece)) return;

        float front = ModelFront(model);
        float face = WorkSpots.Out(piece) - WorkSpots.Clearance;

        Assert.True(face >= front - Slack, $"{piece}: face {face} is short of {model}'s front {front:0.00}; its spot would stand in the model");
        Assert.All(WorkSpots.Nodes(piece), node => Assert.True(node.Z >= front + WorkSpots.Clearance - Slack, $"{piece}: a node is inside reach"));
    }

    [Fact]
    public void Every_use_nodes_marker_points_at_its_piece()
    {
        foreach (var piece in WorkSpots.Pieces)
        {
            Assert.All(WorkSpots.UseNodes(piece), node =>
            {
                // The build ghost's green marker points along the node's local -X.
                var marker = Vector3.Transform(-Vector3.UnitX, Quaternion.CreateFromAxisAngle(Vector3.UnitY, node.Yaw));
                Assert.True(marker.Z * node.At.Z < -0.99f * MathF.Abs(node.At.Z), $"{piece}: the marker at {node.At} points along {marker}");
            });
        }
    }

    [Fact]
    public void Only_the_counter_has_a_use_node_behind_it_where_its_clerk_stands_clear_of_the_model()
    {
        foreach (var piece in WorkSpots.Pieces.Where(p => p != Ids.Counter)) Assert.DoesNotContain(WorkSpots.UseNodes(piece), node => node.At.Z < 0);

        var spot = Assert.Single(WorkSpots.UseNodes(Ids.Counter), node => node.At.Z < 0).At;
        string model = StructureNames()[Block(Ids.LookOf(Ids.Counter)!)];
        var counter = new BuildSite { Id = "counter", Record = Ids.Counter, Materials = [], Position = new Vector3(100, 0, 50) };
        Assert.Equal(counter.Position + spot, WorkSpots.Behind(counter));
        Assert.True(-spot.Z >= ModelFront(model) + WorkSpots.Clearance - Slack, $"the clerk at {spot} stands in reach of {model}");
    }

    [Fact]
    public void Every_measured_piece_has_a_model()
    {
        foreach (var piece in WorkSpots.Pieces) Assert.NotNull(Ids.LookOf(piece));
    }

    /// <summary>
    /// A model's front in ground units from its centre along +Z at its finished height: half its depth, as the structure import scales the model
    /// evenly to the .json <c>height</c> and centres it (docs/structures.md).
    /// </summary>
    static float ModelFront(string model)
    {
        var (min, max) = Bounds(Path.Combine(StructuresDir(), model + ".glb"));
        float scale = Height(model) is { } height ? height / (max[1] - min[1]) : 1;
        return 10 * scale * (max[2] - min[2]) / 2;
    }

    /// <summary>
    /// The model's finished height in metres from its .json, null when it keeps its own size.
    /// </summary>
    static float? Height(string model)
    {
        string path = Path.Combine(StructuresDir(), model + ".json");
        if (!File.Exists(path)) return null;

        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var json = JsonDocument.Parse(File.ReadAllText(path), options);
        return json.RootElement.TryGetProperty("height", out var height) ? height.GetSingle() : null;
    }

    /// <summary>
    /// The bounds of every mesh primitive's positions in a .glb (the accessors' min and max; the models carry no node transforms).
    /// </summary>
    static (float[] Min, float[] Max) Bounds(string glb)
    {
        using var json = JsonDocument.Parse(GlbJson(glb));
        var accessors = json.RootElement.GetProperty("accessors");
        float[] min = [float.MaxValue, float.MaxValue, float.MaxValue], max = [float.MinValue, float.MinValue, float.MinValue];

        foreach (var mesh in json.RootElement.GetProperty("meshes").EnumerateArray())
        {
            foreach (var primitive in mesh.GetProperty("primitives").EnumerateArray())
            {
                var accessor = accessors[primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                Widen(min, accessor.GetProperty("min"), Math.Min);
                Widen(max, accessor.GetProperty("max"), Math.Max);
            }
        }

        return (min, max);
    }

    /// <summary>
    /// Folds an accessor's min or max into <paramref name="bound"/>.
    /// </summary>
    static void Widen(float[] bound, JsonElement values, Func<float, float, float> pick)
    {
        for (int axis = 0; axis < 3; axis++) bound[axis] = pick(bound[axis], values[axis].GetSingle());
    }

    /// <summary>
    /// A .glb's JSON chunk: after the 12-byte header, the first chunk's length, its type, then the text.
    /// </summary>
    static string GlbJson(string glb)
    {
        byte[] bytes = File.ReadAllBytes(glb);
        int length = BitConverter.ToInt32(bytes, 12);
        return System.Text.Encoding.UTF8.GetString(bytes, 20, length);
    }

    /// <summary>
    /// The structure names by block (<c>Structures/ids.json</c>).
    /// </summary>
    static Dictionary<int, string> StructureNames()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(StructuresDir(), "ids.json")));
        return json.RootElement.GetProperty("blocks").EnumerateObject().ToDictionary(b => b.Value.GetInt32(), b => b.Name);
    }

    /// <summary>
    /// Every record id the mod names (<see cref="Ids"/>' string constants).
    /// </summary>
    static IEnumerable<string> AllIds() =>
        typeof(Ids).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Distinct();

    /// <summary>
    /// A look record's structure block: its number is 900000 plus 100 per block.
    /// </summary>
    static int Block(string look) => (int.Parse(look[..look.IndexOf('-')]) - 900000) / 100;

    /// <summary>
    /// <c>Bathhouse/Structures</c>, found from the test's folder upward.
    /// </summary>
    static string StructuresDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "Bathhouse", "Structures");
            if (Directory.Exists(path)) return path;
        }

        throw new DirectoryNotFoundException("Bathhouse/Structures");
    }
}
