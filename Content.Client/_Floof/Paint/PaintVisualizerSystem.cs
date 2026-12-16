using Content.Shared._Floof.Paint;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using static Robust.Client.GameObjects.SpriteComponent;

namespace Content.Client._Floof.Paint;

public sealed partial class ColorPaintedVisualizerSystem : VisualizerSystem<ColorPaintedComponent>
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ColorPaintedComponent, HeldVisualsUpdatedEvent>(OnHeldVisualsUpdated);
        SubscribeLocalEvent<ColorPaintedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ColorPaintedComponent, EquipmentVisualsUpdatedEvent>(OnEquipmentVisualsUpdated);
    }

    protected override void OnAppearanceChange(EntityUid uid, ColorPaintedComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null
            || !_appearance.TryGetData(uid, PaintVisuals.Painted, out bool isPainted)
            || !isPainted)
            return;

        var shader = _protoMan.Index<ShaderPrototype>(component.ShaderName).Instance();
        foreach (var spriteLayer in args.Sprite.AllLayers)
        {
            if (spriteLayer is not Layer layer)
                continue;

            if (layer.Shader == null || layer.ShaderPrototype == component.ShaderName)
            {
                layer.Shader = shader;
                layer.ShaderPrototype = component.ShaderName;
                layer.Color = component.Color;
            }
        }
    }

    private void OnShutdown(EntityUid uid, ColorPaintedComponent component, ref ComponentShutdown args)
    {
        if (Terminating(uid) || !TryComp(uid, out SpriteComponent? sprite))
            return;

        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is not Layer layer || layer.ShaderPrototype != component.ShaderName)
                continue;

            layer.Shader = null;
            layer.ShaderPrototype = null;
            if (layer.Color == component.Color)
                layer.Color = component.BeforeColor != default ? component.BeforeColor : Color.White;
        }
    }

    private void OnHeldVisualsUpdated(EntityUid uid, ColorPaintedComponent component, HeldVisualsUpdatedEvent args) =>
        UpdateVisuals(component, args);

    private void OnEquipmentVisualsUpdated(EntityUid uid, ColorPaintedComponent component, EquipmentVisualsUpdatedEvent args) =>
        UpdateVisuals(component, args);

    private void UpdateVisuals(ColorPaintedComponent component, EntityEventArgs args)
    {
        var layers = new HashSet<string>();
        var entity = EntityUid.Invalid;

        switch (args)
        {
            case HeldVisualsUpdatedEvent held:
                layers = held.RevealedLayers;
                entity = held.User;
                break;
            case EquipmentVisualsUpdatedEvent equipment:
                layers = equipment.RevealedLayers;
                entity = equipment.Equipee;
                break;
        }

        if (layers.Count == 0 || !TryComp(entity, out SpriteComponent? sprite))
            return;

        foreach (var revealed in layers)
        {
            if (!sprite.LayerMapTryGet(revealed, out var layer) || !sprite.TryGetLayer(layer, out var layerDatum))
                continue;

            if (!string.IsNullOrEmpty(component.ShaderName) && layerDatum.Shader is null)
                sprite.LayerSetShader(layer, component.ShaderName);
            sprite.LayerSetColor(layer, component.Color);
        }
    }
}
