using System.Numerics;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;

namespace Content.Shared._Stalker.Psyonics.Actions.Springboard;

public sealed partial class PsyonicsActionSpringboardSystem : BasePsyonicsActionSystem<PsyonicsActionSpringboardComponent, PsyonicsActionSpringboardEvent>
{
    [Dependency] private EntityLookupSystem _entityLookup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void OnAction(Entity<PsyonicsActionSpringboardComponent> entity, ref PsyonicsActionSpringboardEvent args)
    {
        base.OnAction(entity, ref args);

        var centerMap = _transform.ToMapCoordinates(args.Target);
        if (!float.IsFinite(centerMap.Position.X) || !float.IsFinite(centerMap.Position.Y))
            return;

        var targets = _entityLookup.GetEntitiesInRange(args.Target, entity.Comp.Radius, LookupFlags.Dynamic);
        foreach (var target in targets)
        {
            if (target == entity.Owner)
                continue;

            var targetMap = _transform.GetMapCoordinates(target);
            if (targetMap.MapId != centerMap.MapId)
                continue;

            var delta = targetMap.Position - centerMap.Position;
            var direction = delta.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(delta);
            _throwing.TryThrow(target, direction, entity.Comp.Strength);

            if (entity.Comp.Stun)
            {
                _stun.TryKnockdown(target, entity.Comp.StunDuration);
            }
        }

        args.Handled = true;
    }
}
