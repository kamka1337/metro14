using Content.Shared._Metro.Stamina;
using Content.Shared.Alert;
using Content.Shared.Damage.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Rounding;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Server._Metro.Stamina;

/// <summary>
/// Server-side sprint stamina drain and recovery tracking.
/// Matches ztalkerchechnya14 values (crit 200, slow 180, revive 80, decay 14, cooldown 5, ~6/s drain)
/// without per-tick admin log spam or early-return bugs.
/// </summary>
public sealed partial class MetroSprintStaminaSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    private static readonly TimeSpan DirtyInterval = TimeSpan.FromSeconds(0.25);

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<StaminaComponent, MovementSpeedModifierComponent, MetroSprintStaminaComponent, InputMoverComponent>();

        while (query.MoveNext(out var uid, out var stamina, out var modifier, out var active, out var input))
        {
            if (HasComp<GhostComponent>(uid) || _mobState.IsIncapacitated(uid) || stamina.Critical)
                continue;

            if (!active.Slowed && modifier.BaseSprintSpeed > 0.01f)
                active.SprintModifier = Math.Clamp(modifier.BaseWalkSpeed / modifier.BaseSprintSpeed, 0.1f, 1f);

            if (!TryComp<PhysicsComponent>(uid, out var phys))
                continue;

            var isMoving = phys.LinearVelocity.LengthSquared() > 0.01f;
            var changedSlowed = false;

            if (input.Sprinting && !active.Slowed && isMoving)
            {
                var drain = active.RunStaminaDamagePerSecond * frameTime;
                var newDamage = MathF.Min(active.SlowThreshold, stamina.StaminaDamage + drain);

                if (newDamage > stamina.StaminaDamage)
                {
                    stamina.StaminaDamage = newDamage;
                    var nextUpdate = curTime + TimeSpan.FromSeconds(stamina.Cooldown);
                    if (stamina.NextUpdate < nextUpdate)
                        stamina.NextUpdate = nextUpdate;

                    EnsureComp<ActiveStaminaComponent>(uid);

                    var severity = (short)ContentHelpers.RoundToLevels(
                        MathF.Max(0f, stamina.CritThreshold - stamina.StaminaDamage),
                        stamina.CritThreshold,
                        7);
                    _alerts.ShowAlert(uid, stamina.StaminaAlert, severity);

                    if (curTime >= active.NextDirtyTime)
                    {
                        active.NextDirtyTime = curTime + DirtyInterval;
                        Dirty(uid, stamina);
                    }
                }
            }

            if (stamina.StaminaDamage >= active.SlowThreshold && !active.Slowed)
            {
                active.Slowed = true;
                changedSlowed = true;
                Dirty(uid, stamina);
            }
            else if (stamina.StaminaDamage <= active.ReviveStaminaLevel && active.Slowed)
            {
                active.Slowed = false;
                changedSlowed = true;
            }

            if (changedSlowed)
            {
                Dirty(uid, active);
                _speed.RefreshMovementSpeedModifiers(uid);
            }
        }
    }
}
