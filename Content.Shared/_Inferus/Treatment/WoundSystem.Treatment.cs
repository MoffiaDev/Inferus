using System.Linq;
using Content.Shared._Shitmed.Surgery.Wounds.Components;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Shitmed.Surgery.Wounds.Systems;

/// <summary>
/// Inferus - healing a single limb, used by treatment minigames so a dressing or ointment only treats the part it is put on
/// </summary>
public sealed partial class WoundSystem
{
    /// <summary>
    /// Finds the limb of a wound body in the given organ category, like "ArmLeft" or "Torso"
    /// </summary>
    public Entity<OrganComponent, WoundableComponent>? FindWoundable(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        foreach (var woundable in _body.EnumerateOrgans<WoundableComponent>(body))
        {
            if (woundable.Comp1.Category == category)
                return woundable;
        }

        return null;
    }

    /// <summary>
    /// Whether the healing in the specifier would do anything to this limb. Damage types that never make wounds,
    /// like bloodloss, are kept on the body, so they count wherever the treatment is put.
    /// </summary>
    public bool WoundableHasHealable(Entity<WoundDamageModelComponent> body, Entity<OrganComponent, WoundableComponent> limb, DamageSpecifier healing)
    {
        foreach (var (type, value) in healing.DamageDict)
        {
            if (value >= 0)
                continue;

            if (!IsWoundPrototypeValid(type) || IsTorso(limb))
            {
                if (body.Comp.BodyDamage.DamageDict.GetValueOrDefault(type) > 0)
                    return true;

                if (!IsWoundPrototypeValid(type))
                    continue;
            }

            foreach (var wound in GetWoundableWounds(limb, limb.Comp2))
            {
                if (!wound.Comp.IsScar && wound.Comp.CanBeHealed && (string) wound.Comp.DamageType == type && wound.Comp.WoundSeverityPoint > 0)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Heals the wounds on one limb by the negative values of the specifier, and nothing on any other limb.
    /// Damage types that never make wounds come off the body, and the torso also takes what is left over from the body,
    /// since that is where damage that did not fit on a limb ends up. Returns how much was healed, as negative values.
    /// </summary>
    public DamageSpecifier HealWoundable(
        Entity<WoundDamageModelComponent> body,
        Entity<OrganComponent, WoundableComponent> limb,
        DamageSpecifier healing,
        EntityUid? origin = null)
    {
        var healed = new DamageSpecifier();

        // Wounds are server authoritative, same as in OnDamageDealt
        if (_net.IsClient)
            return healed;

        var torso = IsTorso(limb);
        var bodyDamage = body.Comp.BodyDamage.DamageDict;

        foreach (var (type, value) in healing.DamageDict)
        {
            if (value >= 0)
                continue;

            var remaining = -value;
            var woundType = IsWoundPrototypeValid(type);

            if (woundType)
            {
                foreach (var wound in GetWoundableWounds(limb, limb.Comp2).ToList())
                {
                    if (remaining <= 0)
                        break;

                    if (wound.Comp.IsScar || !wound.Comp.CanBeHealed || (string) wound.Comp.DamageType != type)
                        continue;

                    var taken = FixedPoint2.Min(wound.Comp.WoundSeverityPoint, remaining);
                    if (taken <= 0)
                        continue;

                    ApplyWoundSeverity(wound, -taken, wound.Comp, limb.Comp2);
                    remaining -= taken;
                }
            }

            if (remaining > 0 && (!woundType || torso) && bodyDamage.TryGetValue(type, out var leftover) && leftover > 0)
            {
                var taken = FixedPoint2.Min(leftover, remaining);
                bodyDamage[type] = leftover - taken;
                remaining -= taken;
            }

            var done = -value - remaining;
            if (done > 0)
                healed.DamageDict[type] = -done;
        }

        UpdateWoundableIntegrity(limb, limb.Comp2);
        CheckWoundableSeverityThresholds(limb, limb.Comp2);

        var woundables = _body.EnumerateOrgans<WoundableComponent>(body.Owner).ToList();
        SyncBodyDamage(body, woundables, origin, false);
        return healed;
    }

    private static bool IsTorso(Entity<OrganComponent, WoundableComponent> limb)
    {
        return limb.Comp1.Category == TorsoCategory;
    }
}
