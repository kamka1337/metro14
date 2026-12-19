using Content.Server.Damage.Systems;
using Content.Server.Stunnable;
using Content.Shared._Stalker.Jumpscare;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using YamlDotNet.Core.Tokens;

namespace Content.Server._Stalker.Jumpscare;

public sealed partial class JumpscareSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private StunSystem _stunSystem = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private TransformSystem _xform = default!;
    [Dependency] private StaminaSystem _stamina = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<JumpscareComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.NextTimeUpdate > _timing.CurTime)
                continue;
            comp.NextTimeUpdate = _timing.CurTime + TimeSpan.FromSeconds(comp.UpdateCooldown);

            if (!TryComp<MobStateComponent>(uid, out var entityMobState) || !_mobState.IsAlive(uid, entityMobState))
            {
                comp.MovingToJumpTarget = false;
                comp.OnCoolDown = true;
                continue;
            }

            if (comp.MovingToJumpTarget)
            {
                MoveTowardsTarget(uid, comp, frameTime);
                continue;
            }

            if (CheckHumanTarget(uid, comp) is not { } humanTarget)
                continue;

            if (_timing.CurTime > comp.EndTime)
            {
                var jitter = Math.Abs(comp.RandomiseReloadTime);
                comp.StartTime = _timing.CurTime;
                comp.EndTime = comp.StartTime + TimeSpan.FromSeconds(Math.Max(0f, comp.ReloadTime + _random.NextFloat(-jitter, jitter)));

                _movementMod.TryUpdateMovementSpeedModDuration(uid, "JumpscareSlowdownStatusEffect", TimeSpan.FromSeconds(0.4f), 0f, 0f);
                comp.PreparingStartTime = _timing.CurTime;
                comp.PreparingEndTime = comp.PreparingStartTime + comp.PreparingReloadTime;
                comp.OnCoolDown = false;
            }

            if (_timing.CurTime > comp.PreparingEndTime && !comp.OnCoolDown)
            {
                var targetPos = _xform.GetWorldPosition(humanTarget);
                comp.JumpTarget = targetPos;
                comp.CurrentStep = 0;
                comp.NextStepTime = _timing.CurTime;
                comp.MovingToJumpTarget = true;
                comp.OnCoolDown = true;
            }
        }
    }

    private void MoveTowardsTarget(EntityUid uid, JumpscareComponent comp, float frameTime)
    {
        if (_timing.CurTime < comp.NextStepTime)
            return;

        var currentPos = _xform.GetWorldPosition(uid);
        var targetPos = comp.JumpTarget;
        var delta = targetPos - currentPos;
        var distanceRemaining = delta.Length();

        if (distanceRemaining < 0.1f || comp.TotalSteps <= 0 || comp.CurrentStep >= comp.TotalSteps)
        {
            comp.MovingToJumpTarget = false;
            return;
        }

        var direction = delta / distanceRemaining;
        var stepDistance = comp.JumpDistance / comp.TotalSteps;
        if (stepDistance > distanceRemaining)
            stepDistance = distanceRemaining;

        _throwing.TryThrow(uid, direction * stepDistance, comp.JumpPower, user: uid, pushbackRatio: 0);
        _movementMod.TryUpdateMovementSpeedModDuration(uid, "JumpscareSlowdownStatusEffect", comp.SlowdownTime, 0.5f, 0.5f);

        comp.CurrentStep++;
        comp.NextStepTime = _timing.CurTime + TimeSpan.FromSeconds(comp.StepInterval);
    }

    private EntityUid? CheckHumanTarget(EntityUid uid, JumpscareComponent component)
    {
        var closestDistance = float.MaxValue;
        EntityUid? target = null;

        var entities = new HashSet<Entity<MobStateComponent>>();
        var xform = Transform(uid);
        var mapCoords = _xform.ToMapCoordinates(xform.Coordinates);
        _lookup.GetEntitiesInRange(mapCoords, component.AttackRadius, entities, LookupFlags.Dynamic);

        foreach (var entity in entities)
        {
            if (!HasComp<HumanoidProfileComponent>(entity))
                continue;

            if (!_mobState.IsAlive(entity, entity.Comp))
                continue;

            var dist = (_xform.GetWorldPosition(uid) - _xform.GetWorldPosition(entity)).Length();
            if (dist >= closestDistance)
                continue;

            target = entity;
            closestDistance = dist;
        }

        return target;
    }
}
