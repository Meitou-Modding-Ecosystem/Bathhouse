using Bathhouse.Bathing;
using Meitou.Simulation;

namespace Bathhouse.Network;

/// <summary>
/// Publishes <see cref="BathhouseView"/> with each snapshot (docs/bathhouse.md "Multiplayer"): the view the system built at its last check, the
/// same object until the next one.
/// </summary>
public sealed class ViewSource(Func<BathhouseSystem?> system) : ISnapshotSource
{
    public object? Publish(World world) => system()?.Published ?? BathhouseView.Empty;
}

/// <summary>
/// The view the interface reads (docs/bathhouse.md "Multiplayer"): taken from the shown snapshot once a frame, on the host and on a joined player's
/// game alike, with the faction its viewer plays.
/// </summary>
public sealed class ViewFeed
{
    /// <summary>
    /// The view of the snapshot shown now (<see cref="BathhouseView.Empty"/> before a world runs).
    /// </summary>
    public BathhouseView Current { get; private set; } = BathhouseView.Empty;

    /// <summary>
    /// The faction the viewer plays (-1 before a game starts for it).
    /// </summary>
    public int Faction { get; private set; } = -1;

    /// <summary>
    /// Whether a world runs (its view has arrived).
    /// </summary>
    public bool Running => !ReferenceEquals(Current, BathhouseView.Empty);

    /// <summary>
    /// The viewer's own business.
    /// </summary>
    public BusinessView Mine => Current.Business(Faction);

    /// <summary>
    /// Takes the view and the viewer's faction out of <paramref name="snapshot"/>.
    /// </summary>
    public void Take(WorldSnapshot? snapshot)
    {
        Current = snapshot?.Extra<BathhouseView>() ?? BathhouseView.Empty;
        Faction = snapshot?.Viewer.Faction ?? -1;
    }
}
