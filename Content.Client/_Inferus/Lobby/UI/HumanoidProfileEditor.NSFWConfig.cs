using Content.Client._Inferus.Lobby.UI;
using Content.Shared._Inferus.Ejaculation;

// ReSharper disable once CheckNamespace
namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private NSFWConfig? _nsfwConfig;

    private void InitializeNSFWEditor()
    {
        if (_nsfwConfig is not null) return;
        _nsfwConfig = new NSFWConfig();
        TabContainer.AddChild(_nsfwConfig);
        TabContainer.SetTabTitle(TabContainer.ChildCount - 1, Loc.GetString("humanoid-profile-editor-nsfw-tab"));
        
        _nsfwConfig.OnEjaculationEnabledChanged += v =>
        {
            Profile = Profile?.WithEjaculationEnabled(v);
            SetDirty();
        };
        _nsfwConfig.OnEjaculationProportionChanged += v =>
        {
            Profile = Profile?.WithEjaculationProportion(v);
            SetDirty();
        };
        _nsfwConfig.OnEjaculationReagentChanged += v =>
        {
            Profile = Profile?.WithEjaculationReagent(v);
            SetDirty();
        };
        _nsfwConfig.OnEjaculationCapacityChanged += v =>
        {
            Profile = Profile?.WithEjaculationCapacity(v);
            SetDirty();
        };
        _nsfwConfig.OnEjaculationRecoveryChanged += v =>
        {
            Profile = Profile?.WithEjaculationRecovery(v);
            SetDirty();
        };
    }

    private void UpdateNSFWControls()
    {
        _nsfwConfig?.SetEjaculationProportion((float) (Profile?.EjaculationProportion ?? EjaculationSystem.DefaultProportion));
        _nsfwConfig?.SetEjaculationRecovery((float) (Profile?.EjaculationRecovery ?? EjaculationSystem.DefaultRecovery));
        _nsfwConfig?.SetEjaculationCapacity((float) (Profile?.EjaculationCapacity ?? EjaculationSystem.DefaultCapacity));
        _nsfwConfig?.SetEjaculationReagent(Profile?.EjaculationReagent ?? EjaculationReagentType.Cum);
        _nsfwConfig?.SetEjaculationEnabled(Profile?.EjaculationEnabled ?? false);
    }
}