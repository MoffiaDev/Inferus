using Content.Shared._CD.Records;
using Robust.Shared.Serialization;

namespace Content.Shared._Inferus.Records;

/// <summary>
/// used by record consoles to add a new entry to the selected character record
/// </summary>
[Serializable, NetSerializable]
public sealed class CharacterRecordEntryAddMsg : BoundUserInterfaceMessage
{
    public readonly string Title;
    public readonly string Involved;
    public readonly string Description;
    public readonly RecordConsoleType Category;

    public CharacterRecordEntryAddMsg(string title, string involved, string description, RecordConsoleType category)
    {
        Title = title;
        Involved = involved;
        Description = description;
        Category = category;
    }
}

/// <summary>
/// used by record consoles to edit an existing entry of the selected character record,
/// by index into the console's category list
/// </summary>
[Serializable, NetSerializable]
public sealed class CharacterRecordEntryEditMsg : BoundUserInterfaceMessage
{
    public readonly int EntryIndex;
    public readonly string Title;
    public readonly string Involved;
    public readonly string Description;
    public readonly RecordConsoleType Category;

    public CharacterRecordEntryEditMsg(int entryIndex, string title, string involved, string description, RecordConsoleType category)
    {
        EntryIndex = entryIndex;
        Title = title;
        Involved = involved;
        Description = description;
        Category = category;
    }
}
