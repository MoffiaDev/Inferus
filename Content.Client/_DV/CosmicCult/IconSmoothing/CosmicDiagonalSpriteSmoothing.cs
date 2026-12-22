using Content.Client.IconSmoothing;
using Content.Client.IconSmoothing.Smoothings;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using static Robust.Client.GameObjects.SpriteComponent;

namespace Content.Client._DV.CosmicCult.IconSmoothing;

/// <summary>
/// Inferus - port of OmuStation's Diagonal IconSmooth mode for the Cosmic Cult tileset.
/// Omu checked the east/north-east/north neighbours rotated by the entity's LocalRotation;
/// Inferus' sealed DiagonalSpriteSmoothing instead checks a fixed south/south-east/east
/// quadrant, which is the same three directions rotated by 90 degrees. Rotating the check
/// by the entity's facing reproduces Omu's behaviour for the diagonally-placed malign panes.
/// </summary>
public sealed partial class CosmicDiagonalSpriteSmoothing : CornerSpriteSmoothing
{
    public override void InitializeStates(Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        sprite.LayerMapSet(entity.AsNullable(), LayerKey,
            sprite.AddRsiLayer(entity.AsNullable(), Base + "0", index: Index));
    }

    public override IEnumerable<SpriteLayer> EnumerateStates(HashSet<string>?[] layers, Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        var xform = IoCManager.Resolve<IEntityManager>().GetComponent<TransformComponent>(entity);

        // Positive rotation is clockwise; each clockwise quadrant shifts the checked
        // directions two index steps counter-clockwise. Unrotated, Omu checked
        // east/north-east/north = direction indices 2/3/4.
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