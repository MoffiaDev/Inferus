using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.NullSpace;

/// <summary>
/// Relayed by the server when an entity phases into or out of nullspace.
/// The visibility system culls the phased entity from other clients' views, so observers never
/// see its component events; this event lets every client play the phase effect at its position.
/// </summary>
[Serializable, NetSerializable]
public sealed class NullSpacePhaseEffectEvent : EntityEventArgs
{
    /// <summary>The entity that phased.</summary>
    public readonly NetEntity Phasee;

    /// <summary>Prototype of the phasee, for clients that have the entity culled and must duplicate it.</summary>
    public readonly EntProtoId? Prototype;

    /// <summary>Parent of the phasee's coordinates (typically its grid), so clients can rebuild exact coordinates.</summary>
    public readonly NetEntity CoordinatesParent;

    /// <summary>Position of the phasee within <see cref="CoordinatesParent"/>.</summary>
    public readonly Vector2 LocalPosition;

    /// <summary>World position of the phasee, used for the shockwave.</summary>
    public readonly Vector2 WorldPosition;

    /// <summary>Radians the phasee was facing.</summary>
    public readonly float Rotation;

    public NullSpacePhaseEffectEvent(
        NetEntity phasee,
        EntProtoId? prototype,
        NetEntity coordinatesParent,
        Vector2 localPosition,
        Vector2 worldPosition,
        float rotation)
    {
        Phasee = phasee;
        Prototype = prototype;
        CoordinatesParent = coordinatesParent;
        LocalPosition = localPosition;
        WorldPosition = worldPosition;
        Rotation = rotation;
    }
}