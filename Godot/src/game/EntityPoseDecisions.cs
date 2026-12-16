namespace Refii.Game;

using Refii.Host;

/// <summary>What the host does to a live entity node when its stated draw range changes.</summary>
internal enum DrawRangeAction
{
    /// <summary>Nothing to do: a new record, no Range bit, or no node.</summary>
    None,

    /// <summary>Restamp the node's range only; it is not rigged yet, and the rig applies it.</summary>
    Restamp,

    /// <summary>Restamp, apply to the node and sync its shadow proxy.</summary>
    Apply,

    /// <summary>The range went away: drop the stamp and the visibility range, sync the proxy.</summary>
    Clear,
}

/// <summary>
/// The pure decisions behind distant characters gliding, kept free of Godot nodes so they test
/// without the engine. Zones are deliberately not inputs: whether an entity is indoors never
/// decides whether a drawn rig is posed.
/// </summary>
internal static class EntityPoseDecisions
{
    /// <summary>
    /// Whether one view's eye is close enough to want this rig posed. Distance only, on purpose:
    /// an indoor/outdoor zone boundary used to veto the pose without hiding the mesh, so a
    /// character still drawn at the edge of the pose radius stopped animating and slid. Real
    /// occlusion is the visibility oracle's job, which hides the mesh and the pose together.
    /// </summary>
    public static bool ViewReachesPose(float eyeDistanceSq, float reach) =>
        float.IsPositiveInfinity(reach) || eyeDistanceSq <= reach * reach;

    /// <summary>
    /// What a delta's Range bit asks of the live node. The node keeps the old range's
    /// VisibilityRangeEnd otherwise, so pose reach would follow the new range while the mesh
    /// kept the old one.
    /// </summary>
    public static DrawRangeAction DrawRangeActionFor(bool isNew, byte changeMask, bool hasRange, bool hasNode, bool unrigged)
    {
        if (isNew || (changeMask & (byte)HostBridge.EntityChangeMask.Range) == 0 || !hasNode)
        {
            return DrawRangeAction.None;
        }

        if (!hasRange)
        {
            return DrawRangeAction.Clear;
        }

        return unrigged ? DrawRangeAction.Restamp : DrawRangeAction.Apply;
    }
}
