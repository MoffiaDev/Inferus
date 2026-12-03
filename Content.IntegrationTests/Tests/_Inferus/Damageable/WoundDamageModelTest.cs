// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._Shitmed.Surgery.Wounds;
using Content.Shared._Shitmed.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Surgery.Wounds.Systems;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Inferus.Damageable;

[TestFixture]
[TestOf(typeof(WoundSystem))]
[TestOf(typeof(WoundDamageModelComponent))]
public sealed class WoundDamageModelTest : GameTest
{
    private const string HumanId = "MobHuman";

    // Damage types that have a wound prototype, and one that does not
    private const string WoundedType = "Slash";
    private const string BodyOnlyType = "Asphyxiation";
    private const string HeavyType = "Blunt";
    private const string ShockType = "OrganShock";

    [SidedDependency(Side.Server)] private readonly DamageableSystem _damageable = default!;
    [SidedDependency(Side.Server)] private readonly WoundSystem _wounds = default!;
    [SidedDependency(Side.Server)] private readonly BodySystem _body = default!;

    /// <summary>
    /// An attacker that always aims at the chest. Without one, a hit lands on a random limb, which makes the results depend on chance.
    /// </summary>
    private EntityUid ChestAttacker()
    {
        var attacker = SEntMan.Spawn();
        SEntMan.AddComponent<TargetingComponent>(attacker);
        return attacker;
    }
    /// <summary>
    /// The integrity the torso has to lose before it is mangled, so a test can deal exactly that much.
    /// </summary>
    private FixedPoint2 TorsoIntegrity(EntityUid body)
    {
        return _body.EnumerateOrgans<WoundableComponent>(body)
            .First(limb => limb.Comp1.Category?.Id == "Torso").Comp2.IntegrityCap;
    }
    private string Describe(EntityUid body)
    {
        var limbs = _body.EnumerateOrgans<WoundableComponent>(body).Select(limb =>
            $"{limb.Comp1.Category?.Id}: {limb.Comp2.WoundableSeverity} {limb.Comp2.WoundableIntegrity}/{limb.Comp2.IntegrityCap} wounds={_wounds.GetWoundableWounds(limb.Owner, limb.Comp2).Count()}");
        return $"shock={Shock(body)}; " + string.Join(" | ", limbs);
    }
    private DamageSpecifier Spec(string type, FixedPoint2 amount)
    {
        return new DamageSpecifier(SProtoMan.Index<DamageTypePrototype>(type), amount);
    }

    private List<Entity<WoundComponent>> WoundsOf(EntityUid body)
    {
        return _body.EnumerateOrgans<WoundableComponent>(body)
            .SelectMany(limb => _wounds.GetWoundableWounds(limb.Owner, limb.Comp2))
            .ToList();
    }

    private FixedPoint2 Shock(EntityUid body)
    {
#pragma warning disable CS0618 // GetAllDamage is obsolete, but it is how the tracked damage per type is read
        return _damageable.GetAllDamage(body).DamageDict.GetValueOrDefault(ShockType);
#pragma warning restore CS0618
    }

    /// <summary>
    /// A wound prototype's ID has to be "Wound" followed by the damage type it represents, WoundSystem looks wounds up that way
    /// </summary>
    [Test]
    public async Task WoundPrototypesMatchDamageTypes()
    {
        await Server.WaitAssertion(() =>
        {
            var factory = SEntMan.ComponentFactory;
            var checkedAny = false;

            foreach (var proto in SProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (proto.Abstract
                    || !proto.ID.StartsWith("Wound")
                    || !proto.TryComp<WoundComponent>(out var wound, factory))
                    continue;

                checkedAny = true;
                var expected = proto.ID["Wound".Length..];

                Assert.Multiple(() =>
                {
                    Assert.That(SProtoMan.HasIndex<DamageTypePrototype>(expected), Is.True,
                        $"{proto.ID} has no matching damage type {expected}.");
                    Assert.That(wound.DamageType.Id, Is.EqualTo(expected),
                        $"{proto.ID} should be a wound of damage type {expected}.");
                });
            }

            Assert.That(checkedAny, Is.True, "No wound prototypes were found.");
        });
    }

    [Test]
    public async Task WoundTypeDamageBecomesWound()
    {
        await CreateTestMap();
        var human = await SpawnAtPosition(HumanId, TestMap.GridCoords);

        try
        {
            await Server.WaitAssertion(() =>
            {
                Assert.That(SEntMan.HasComponent<WoundDamageModelComponent>(human), Is.True,
                    $"{HumanId} is expected to use the wound damage model.");

                _damageable.ChangeDamage(human, Spec(WoundedType, 5), ignoreResistances: true);

                var wounds = WoundsOf(human);
                Assert.Multiple(() =>
                {
                    Assert.That(wounds.Select(w => w.Comp.DamageType.Id), Does.Contain(WoundedType));
                    Assert.That(wounds.Aggregate(FixedPoint2.Zero, (sum, w) => sum + w.Comp.WoundSeverityPoint),
                        Is.EqualTo(FixedPoint2.New(5)), "The wounds should hold exactly the damage that was dealt.");
                    Assert.That(_damageable.GetTotalDamage(human), Is.EqualTo(FixedPoint2.New(5)),
                        "A small hit must not add shock damage.");
                });
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.DeleteEntity(TestMap.MapUid));
        }
    }

    [Test]
    public async Task TypeWithoutWoundStaysBodyDamage()
    {
        await CreateTestMap();
        var human = await SpawnAtPosition(HumanId, TestMap.GridCoords);

        try
        {
            await Server.WaitAssertion(() =>
            {
                _damageable.ChangeDamage(human, Spec(BodyOnlyType, 30), ignoreResistances: true);

                var model = SEntMan.GetComponent<WoundDamageModelComponent>(human);
                Assert.Multiple(() =>
                {
                    Assert.That(WoundsOf(human), Is.Empty, $"{BodyOnlyType} has no wound prototype, it must not create wounds.");
                    Assert.That(model.BodyDamage.DamageDict.GetValueOrDefault(BodyOnlyType), Is.EqualTo(FixedPoint2.New(30)));
                    Assert.That(_damageable.GetTotalDamage(human), Is.EqualTo(FixedPoint2.New(30)),
                        "Body damage is not multiplied by shock, the total is exactly what was dealt.");
                });

                // Healing takes it back off the body damage.
                _damageable.ChangeDamage(human, Spec(BodyOnlyType, -30), ignoreResistances: true);
                Assert.That(_damageable.GetTotalDamage(human), Is.EqualTo(FixedPoint2.Zero));
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.DeleteEntity(TestMap.MapUid));
        }
    }

    [Test]
    public async Task HealingRemovesWounds()
    {
        await CreateTestMap();
        var human = await SpawnAtPosition(HumanId, TestMap.GridCoords);

        try
        {
            await Server.WaitAssertion(() =>
            {
                _damageable.ChangeDamage(human, Spec(WoundedType, 5), ignoreResistances: true, origin: ChestAttacker());
                Assert.That(WoundsOf(human), Is.Not.Empty);

                // Heal more than was dealt: the wound severity is scaled by the limb's severity multipliers, and the limb is random, so healing exactly 5 can leave a sliver.
                _damageable.ChangeDamage(human, Spec(WoundedType, -50), ignoreResistances: true);

                Assert.Multiple(() =>
                {
                    Assert.That(WoundsOf(human), Is.Empty, "A fully healed wound should be gone.");
                    Assert.That(_damageable.GetTotalDamage(human), Is.EqualTo(FixedPoint2.Zero));
                });
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.DeleteEntity(TestMap.MapUid));
        }
    }

    /// <summary>
    /// Mangled limbs add shock damage on top of the wound damage, so the total ends up higher than what was dealt.
    /// Treating the limb takes the shock away again, because it is worked out from the limbs on every sync.
    /// </summary>
    [Test]
    public async Task MangledLimbsAddShockUntilHealed()
    {
        await CreateTestMap();
        var human = await SpawnAtPosition(HumanId, TestMap.GridCoords);

        try
        {
            await Server.WaitAssertion(() =>
            {
                _damageable.ChangeDamage(human, Spec(HeavyType, TorsoIntegrity(human)), ignoreResistances: true, origin: ChestAttacker());

                Assert.Multiple(() =>
                {
                    Assert.That(Shock(human), Is.GreaterThan(FixedPoint2.Zero), "Heavy damage should have mangled a limb and added shock.");
                    Assert.That(_damageable.GetTotalDamage(human), Is.GreaterThan(TorsoIntegrity(human)),
                        "The total should be the damage dealt plus the shock.");
                });

                var before = Describe(human);
                var shockBefore = Shock(human);
                _damageable.ChangeDamage(human, Spec(HeavyType, -1000), ignoreResistances: true);

                Assert.That(_body.EnumerateOrgans<WoundableComponent>(human).All(limb => limb.Comp2.WoundableSeverity == WoundableSeverity.Healthy),
                    Is.True, $"Every limb should be healthy again. Before: {before}. After: {Describe(human)}");

                // Only the shock that comes from the limbs goes away, organs that failed stay failed until they are treated.
                Assert.That(Shock(human), Is.LessThan(shockBefore),
                    $"Healing the limbs should take their shock away. Before: {before}. After: {Describe(human)}");
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.DeleteEntity(TestMap.MapUid));
        }
    }
}
