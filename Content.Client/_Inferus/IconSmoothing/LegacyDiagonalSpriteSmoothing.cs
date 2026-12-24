using Content.Client.IconSmoothing;
using Content.Client.IconSmoothing.Smoothings;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using static Robust.Client.GameObjects.SpriteComponent;

namespace Content.Client._Inferus.IconSmoothing;

/// <summary>
/// Diagonal smoothing for sprite sets made with Bay-12 rotation in mind
/// </summary>
public sealed partial class LegacyDiagonalSpriteSmoothing : CornerSpriteSmoothing
{
    public override void InitializeStates(Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        sprite.LayerMapSet(entity.AsNullable(), LayerKey,
            sprite.AddRsiLayer(entity.AsNullable(), Base + "0", index: Index));
    }

    public override IEnumerable<SpriteLayer> EnumerateStates(HashSet<string>?[] layers, Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        var xform = IoCManager.Resolve<IEntityManager>().GetComponent<TransformComponent>(entity);

        var quadrant = (((int)Math.Round(xform.LocalRotation.Theta / Math.PI * 2.0)) % 4 + 4) % 4;
        var shift = (8 - 2 * quadrant) % 8;

        var match = true;
        for (var d = 0; d < 3; d++)
        {
            var i = (2 + d + shift) % 8;
            if (layers[i] is not { } keys || !keys.Overlaps(Mask))
            {
                match = false;
                break;
            }
        }

        yield return new SpriteLayer(LayerKey, match ? Base + "1" : Base + "0");
    }
}
