namespace Content.Shared._Inferus.Implants;

/// <summary>
/// Raised on a permanent implant when an implanter tries, and fails, to draw it out.
/// </summary>
/// <param name="Target">The entity the implant is in.</param>
/// <param name="User">Who is using the implanter.</param>
[ByRefEvent]
public readonly record struct PermanentImplantDrawAttemptEvent(EntityUid Target, EntityUid User);
