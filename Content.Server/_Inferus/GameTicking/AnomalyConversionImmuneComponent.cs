namespace Content.Server._Inferus.GameTicking;

/// <summary>
/// Marks an entity that cosmic cultists and revolutionaries cannot convert.
/// Applied only to anomalies by the spawn routing, so the conversion-blocked popup
/// and the conversion blocks stay anomaly-exclusive instead of hooking the generic
/// AntagImmuneComponent that other mobs carry too.
/// </summary>
[RegisterComponent]
public sealed partial class AnomalyConversionImmuneComponent : Component;