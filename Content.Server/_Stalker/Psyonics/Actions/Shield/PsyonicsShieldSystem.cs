using Content.Shared._Stalker.Psyonics;
using Content.Shared._Stalker.Psyonics.Actions;
using Content.Shared._Stalker.Psyonics.Actions.Shield;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Robust.Shared.Timing;

namespace Content.Server._Stalker.Psyonics.Actions.Shield;
public sealed partial class PsyonicsShieldSystem : BasePsyonicsActionSystem<PsyonicsActionShieldComponent, PsyonicsActionShieldEvent>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PsyonicsSystem _psy = default!;
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PsyonicsActionShieldComponent, DamageModifyEvent>(OnDamageModified);
    }
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PsyonicsActionShieldComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.IsActive)
                continue;
            var newPeriodStartsAt = comp.LastDecay + TimeSpan.FromSeconds(comp.PeriodSeconds);
            if (_timing.CurTime > newPeriodStartsAt)
            {
                comp.LastDecay = _timing.CurTime;

                if (TryComp<PsyonicsComponent>(uid, out var psyComponent))
                {
                    var remaining = _psy.RemovePsy((uid, psyComponent), comp.PricePerPeriod);
                    if (remaining <= 0)
                    {
                        comp.IsActive = false;
                        UpdateAppearance(uid, comp);
                    }
                }
                else
                {
                    comp.IsActive = false;
                    UpdateAppearance(uid, comp);
                }
            }
        }
    }
    private void OnDamageModified(EntityUid uid, PsyonicsActionShieldComponent component, DamageModifyEvent args)
    {
        if (args.IgnoreResistors.Contains(uid))
            return;

        if (!component.IsActive)
            return;
        var initialHealth = component.Health;
        var remainingDamage = new DamageSpecifier();
        var totalDamage = FixedPoint2.Zero;

        foreach (var (damageType, damageValue) in args.Damage.DamageDict)
        {
            if (component.IgnoredDamageTypes.Contains(damageType) || damageValue <= 0)
            {
                remainingDamage.DamageDict[damageType] = damageValue;
                continue;
            }

            totalDamage += damageValue;

            if (component.Health > 0)
            {
                var absorbedDamage = FixedPoint2.Min(component.Health, damageValue);
                component.Health -= absorbedDamage;

                if (damageValue > absorbedDamage)
                {
                    remainingDamage.DamageDict[damageType] = damageValue - absorbedDamage;
                }
            }
            else
            {
                remainingDamage.DamageDict[damageType] = damageValue;
            }
        }

        args.Damage = remainingDamage;

        component.Health = FixedPoint2.Max(component.Health, 0);

        // Deactivate the shield if it's depleted
        if (component.Health == 0 && totalDamage > 0)
        {
            component.IsActive = false;
        }

        if (component.Health != initialHealth)
            UpdateAppearance(uid, component);
    }

    [Dependency] private SharedAppearanceSystem _appearance = default!;
    protected override void OnAction(Entity<PsyonicsActionShieldComponent> entity, ref PsyonicsActionShieldEvent args)
    {
        if (entity.Comp.IsActive)
        {
            entity.Comp.IsActive = false;
            UpdateAppearance(entity.Owner, entity.Comp);
            args.Handled = true;
            return;
        }

        base.OnAction(entity, ref args);

        if (!TryComp(entity.Owner, out AppearanceComponent? appearance))
            return;

        entity.Comp.Health = entity.Comp.Health > 0 ? entity.Comp.Health : entity.Comp.MaxHealth;
        entity.Comp.IsActive = true;

        UpdateAppearance(entity.Owner, entity.Comp);
        args.Handled = true;
    }

    public void UpdateAppearance(EntityUid uid, PsyonicsActionShieldComponent? shield = null)
    {
        if (!TryComp(uid, out AppearanceComponent? appearance))
            return;
        if (!Resolve(uid, ref shield, ref appearance))
            return;

        _appearance.SetData(uid, ShieldVisuals.HasShield, shield.IsActive, appearance);
        var ratio = shield.MaxHealth > 0 ? shield.Health / shield.MaxHealth : FixedPoint2.Zero;
        _appearance.SetData(uid, ShieldVisuals.ShieldHealth, ratio.Float(), appearance);
    }
}
