using Content.Shared._Inferus.Treatment;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// Makes the control for each kind of treatment minigame. The bound user interface and the guidebook demos both use this,
/// so a new minigame only has to be added here to work in game and in the guidebook.
/// </summary>
public static class TreatmentMinigameControls
{
    public static ViewportMinigameControl Create(TreatmentMinigameKind kind)
    {
        return kind switch
        {
            TreatmentMinigameKind.Ointment => new OintmentMinigameControl(),
            _ => new GauzeMinigameControl(),
        };
    }
}
