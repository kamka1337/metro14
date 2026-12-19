using Content.Shared._Stalker.Psyonics.Actions.Springboard;
using Content.Shared.Interaction;
using Content.Shared.Physics;
using Content.Shared.Stunnable;

namespace Content.Shared._Stalker.Psyonics.Actions.Rift;

public sealed partial class PsyonicsActionRiftSystem : BasePsyonicsActionSystem<PsyonicsActionRiftComponent, PsyonicsActionRiftEvent>
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    protected override void OnAction(Entity<PsyonicsActionRiftComponent> entity, ref PsyonicsActionRiftEvent args)
    {
        base.OnAction(entity, ref args);

        var origin = _transform.GetMapCoordinates(entity);
        var target = _transform.ToMapCoordinates(args.Target);

        if (origin.MapId != target.MapId ||
            !float.IsFinite(target.Position.X) || !float.IsFinite(target.Position.Y) ||
            !float.IsFinite(origin.Position.X) || !float.IsFinite(origin.Position.Y))
        {
            args.Handled = false;
            return;
        }

        const float maxRiftRange = 12f;
        var dist = (target.Position - origin.Position).Length();
        if (dist > maxRiftRange ||
            !_interaction.InRangeUnobstructed(origin, target, maxRiftRange, CollisionGroup.Opaque, uid => uid == entity.Owner))
        {
            args.Handled = false;
            return;
        }

        _transform.SetCoordinates(entity, args.Target);
        _transform.AttachToGridOrMap(entity);

        args.Handled = true;
    }
}
