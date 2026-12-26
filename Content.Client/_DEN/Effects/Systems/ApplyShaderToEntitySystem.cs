using System.Diagnostics.CodeAnalysis;
using Content.Client.Graphics;
using Content.Shared._DEN.Effects.Components;
using Content.Shared._DEN.Effects.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._DEN.Effects.Systems;

public sealed partial class ApplyShaderToEntitySystem : SharedApplyShaderToEntitySystem
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SpriteSystem _spriteSystem = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private TransformSystem _transformSystem = default!;

    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ApplyShaderToEntityComponent, BeforePostShaderRenderEvent>(OnShaderRender);

        _sawmill = _logManager.GetSawmill("ApplyShaderToEntity");
    }

    public override void RefreshShader(Entity<ApplyShaderToEntityComponent> entity)
    {
        // no sprite? no post shaders to remove, and nothing to apply shaders to
        if (!TryComp<SpriteComponent>(entity, out var sprite))
            return;

        if (!entity.Comp.Enabled)
        {
            _spriteSystem.RemovePostShader((entity, sprite), ContentPostShaderIds.ApplyShaderToEntity); // this does nothing if RefreshShader is called on our entity before it ever had a shader applied.
            _sawmill.Debug($"Removed PostShader on {ToPrettyString(entity)}");
            return;
        }

        if (!TryGetShaderProto(entity, out var shaderProto))
            return;

        ShaderInstance shader = shaderProto.InstanceUnique();

        var noiseSprite = new SpriteSpecifier.Texture(entity.Comp.NoiseTexturePath);
        shader.SetParameter("noise_texture", _spriteSystem.Frame0(noiseSprite)); // we don't need to set this OnShaderRender since it's completely static and never changes.

        if (entity.Comp.Enabled)
        {
            _spriteSystem.SetPostShader((entity, sprite), new SpriteComponent.PostShaderArgs(ContentPostShaderIds.ApplyShaderToEntity, shader)
            {
                GetScreenTexture = entity.Comp.PassScreenTexture,
                RaiseShaderEvent = true,
                Before = entity.Comp.ApplyBeforeOutlines ? ContentPostShaderIds.BeforeOutlines : null, // using null instead of default here because absence of a value is meaningful
                After = entity.Comp.ApplyBeforeOutlines ? null : ContentPostShaderIds.BeforeOutlines
            });
            _sawmill.Debug($"Set PostShader on {ToPrettyString(entity)} to \"{entity.Comp.ShaderPrototypeId}\"");
        }
    }
    private bool TryGetShaderProto(Entity<ApplyShaderToEntityComponent> entity, [NotNullWhen(true)] out ShaderPrototype? shaderProto)
    {
        shaderProto = null;

        if (entity.Comp.ShaderPrototypeId is null)
        {
            _sawmill.Error($"Shader prototype on {ToPrettyString(entity)} was null."); // this should generally never happen
            return false;
        }

        if (!_prototypeManager.TryIndex<ShaderPrototype>(entity.Comp.ShaderPrototypeId, out shaderProto))
        {
            // we want to avoid printing an error for an empty component that hasn't yet been filled with data.
            // this will not give you an error (and it should) in the very specific circumstance where you set the field to be an empty string on the component in the entity prototype, and then proceed to spawn it in
            // one could add a test to check for this if it somehow becomes an issue
            // if you know how to resolve this in a better way, please tell me, because I don't like this solution myself
            if (!(entity.Comp.ShaderPrototypeId == "" && entity.Comp.LifeStage == ComponentLifeStage.Starting))
                _sawmill.Error($"Did not find specified shader prototype: \"{entity.Comp.ShaderPrototypeId}\" on {ToPrettyString(entity)}");

            return false;
        }

        return true;
    }
    private void OnShaderRender(EntityUid uid, ApplyShaderToEntityComponent component, BeforePostShaderRenderEvent args)
    {
        if (args.Id != ContentPostShaderIds.ApplyShaderToEntity || // do not modify shaders that do not belong to us
            !uid.IsValid() // generally shouldn't happen, but a null dereference on the client is kind of nasty
        ) return;

        var worldPos = _transformSystem.GetWorldPosition(uid);

        args.Shader.SetParameter("world_pos", worldPos);

        foreach (var parameter in component.ShaderParameters)
        {
            args.Shader.SetParameter(parameter.Key, parameter.Value);
        }
    }
}
