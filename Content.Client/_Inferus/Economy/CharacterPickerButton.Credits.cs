using Robust.Shared.Localization;

namespace Content.Client.Lobby.UI;

/// <summary>
/// Inferus - the credits line appended to a lobby character's name and job.
/// </summary>
public sealed partial class CharacterPickerButton
{
    /// <summary>
    /// Appends the character's credit balance under its name. Called once per button; the list
    /// is rebuilt when balances refresh.
    /// </summary>
    public void SetCharacterCredits(int credits)
    {
        DescriptionLabel.Text += "\n" + Loc.GetString("inferus-economy-character-credits", ("credits", credits));
    }
}