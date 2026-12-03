using Robust.Shared.Utility;

namespace Content.Shared._Inferus.Examine;

/// <summary>
/// Raised on an examiner when <see cref="Content.Shared.Examine.ExamineSystemShared.GetExamineText"/> is asked for what they see of a target.
/// Set <see cref="Message"/> to replace the whole examine text for that viewer alone.
/// </summary>
/// <param name="Target">The entity being examined.</param>
/// <param name="Message">The text the examiner sees instead, or null to leave the examine alone.</param>
[ByRefEvent]
public record struct ExamineObscuredEvent(EntityUid Target, FormattedMessage? Message = null);
