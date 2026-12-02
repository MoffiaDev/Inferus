namespace Content.Shared.Medical.HealthAnalyzer;

// Inferus: lets health analyzers that live inside a body, like sawian chips, scan without being held
public abstract partial class HealthAnalyzerSystem
{
    /// <summary>
    /// Starts scanning <paramref name="target"/> straight away, with no do-after, and opens the analyzer window for <paramref name="user"/>.
    /// </summary>
    public void StartScan(Entity<HealthAnalyzerComponent> analyzer, EntityUid target, EntityUid user)
    {
        if (!analyzer.Comp.Silent)
            _audio.PlayPredicted(analyzer.Comp.ScanningEndSound, analyzer, user);

        BeginAnalyzingEntity(analyzer, target);
        OpenUserInterface(user, analyzer);
    }

    /// <summary>
    /// Stops the analyzer scanning, leaving its window blank.
    /// </summary>
    public void StopScan(Entity<HealthAnalyzerComponent> analyzer)
    {
        StopAnalyzingEntity(analyzer);
    }
}
