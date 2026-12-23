using Robust.Shared.GameStates;

namespace Content.Shared._Inferus.Mobs.Components;

/// <summary>
/// Marks a mob whose eyes should render unshaded (glowing) on the client.
/// Applied by the Anomaly spawn routing to characters jobbed as Anomaly,
/// who spawn in "The Dark" where unshaded eyes stay visible in the darkness.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AnomalyGlowEyesComponent : Component;
