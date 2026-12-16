using Content.Shared.Inventory;
using Content.Shared.Whitelist;

namespace Content.Shared._Floof.Paint;

public abstract partial class SharedColorPaintSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedAppearanceSystem _appearanceSystem = default!;
    [Dependency] private InventorySystem _inventory = default!;

    public void Paint(EntityUid target, Color color)
    {
        Paint(null, null, target, color);
    }

    public void Paint(EntityWhitelist? whitelist, EntityWhitelist? blacklist, EntityUid target, Color color)
    {
        if (_whitelist.IsWhitelistFail(whitelist, target)
            || _whitelist.IsWhitelistPass(blacklist, target))
            return;

        SetColor(target, color);
        EnsureComp<AppearanceComponent>(target);
        if (_inventory.TryGetSlots(target, out var slots))
        {
            foreach (var slot in slots)
            {
                if (!_inventory.TryGetSlotEntity(target, slot.Name, out var item)
                    || _whitelist.IsWhitelistFail(whitelist, item.Value)
                    || _whitelist.IsWhitelistPass(blacklist, item.Value))
                    continue;

                SetColor(item.Value, color);
                EnsureComp<AppearanceComponent>(item.Value);
                _appearanceSystem.SetData(item.Value, PaintVisuals.Painted, true);
            }
        }

        _appearanceSystem.SetData(target, PaintVisuals.Painted, true);
    }

    public void ClearPaint(EntityUid target)
    {
        if (target is not { Valid: true } || !TryComp<ColorPaintedComponent>(target, out var paint))
            return;

        if (_inventory.TryGetSlots(target, out var slots))
        {
            foreach (var slot in slots)
            {
                if (_inventory.TryGetSlotEntity(target, slot.Name, out var item))
                    ClearPaint(item.Value);
            }
        }

        paint.Enabled = false;
        _appearanceSystem.RemoveData(target, PaintVisuals.Painted);
        RemComp(target, paint);
    }

    private void SetColor(EntityUid target, Color color)
    {
        var paint = EnsureComp<ColorPaintedComponent>(target);
        paint.Color = color;
        paint.Enabled = true;
        Dirty(target, paint);
    }

    public static Color ClampBrightness(Color color, float min, float max)
    {
        var hsl = Color.ToHsl(color);
        return Color.FromHsl(hsl with { Z = Math.Clamp(hsl.Z, min, max) });
    }
}
