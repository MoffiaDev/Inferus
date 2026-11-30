using Robust.Shared.Serialization;

namespace Content.Shared._Inferus.Treatment;

[Serializable, NetSerializable]
public enum TreatmentMinigameUiKey : byte
{
    Key,
}

/// <summary>
/// Shake is how far the hand drifts from the cursor, in pixels, the server sends it again while the user is in pain
/// </summary>
[Serializable, NetSerializable]
public sealed class TreatmentMinigameState(float shake, float pain, float alertness, float limbScale, int stackCount = 1) : BoundUserInterfaceState
{
    public readonly float Shake = shake;

    /// <summary>How much pain the user is in, 0 is none and 1 is the most there is</summary>
    public readonly float Pain = pain;

    /// <summary>How awake the user is, 1 is normal and 0 is about to pass out</summary>
    public readonly float Alertness = alertness;

    /// <summary>How big the limb being treated is, 1 is normal</summary>
    public readonly float LimbScale = limbScale;

    /// <summary>How many are left in the stack of the treatment item</summary>
    public readonly int StackCount = stackCount;
}

/// <summary>
/// Sent by the client every time one step of a treatment is done, a full lap of gauze around the limb or a set of burns covered in ointment.
/// The server uses up one of the stack and heals for each
/// </summary>
[Serializable, NetSerializable]
public sealed class TreatmentLapMessage : BoundUserInterfaceMessage;
