namespace Content.Server._Inferus.StationEvents;

/// <summary>
/// Broadcast when an ion storm hits a station.
/// </summary>
/// <param name="Station">The station the storm targets.</param>
[ByRefEvent]
public readonly record struct IonStormStartedEvent(EntityUid Station);
