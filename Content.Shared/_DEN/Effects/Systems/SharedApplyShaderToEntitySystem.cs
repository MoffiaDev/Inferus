using Content.Shared._DEN.Effects.Components;

namespace Content.Shared._DEN.Effects.Systems;

public abstract partial class SharedApplyShaderToEntitySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ApplyShaderToEntityComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ApplyShaderToEntityComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ApplyShaderToEntityComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ApplyShaderToEntityComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnMapInit(Entity<ApplyShaderToEntityComponent> entity, ref MapInitEvent args)
    {
        RefreshShader(entity);
    }

    private void OnStartup(EntityUid uid, ApplyShaderToEntityComponent component, ComponentStartup args)
    {
        RefreshShader((uid, component));
    }

    private void OnShutdown(EntityUid uid, ApplyShaderToEntityComponent component, ComponentShutdown args)
    {
        if (Terminating(uid))
            return;

        component.Enabled = false;
        RefreshShader((uid, component));
    }
    private void OnHandleState(Entity<ApplyShaderToEntityComponent> entity, ref AfterAutoHandleStateEvent args)
    {
        if (entity.Comp.LifeStage < ComponentLifeStage.Running ||
            !Initialized(entity) ||
            Terminating(entity))
            return;

        RefreshShader(entity);
    }
    public virtual void RefreshShader(Entity<ApplyShaderToEntityComponent> entity) { }
}
