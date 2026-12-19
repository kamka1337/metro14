using Content.Shared._Stalker.Weapon.Scoping;
using Robust.Server.GameObjects;
using Robust.Shared.Player;

namespace Content.Server._Stalker.Weapon.Scoping;

public sealed partial class STScopeSystem : STSharedScopeSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ViewSubscriberSystem _viewSubscriber = default!;

    protected override Direction? StartScoping(Entity<ScopeComponent> scope, EntityUid user)
    {
        if (base.StartScoping(scope, user) is not { } direction)
            return null;

        // Clean up any previous relay before replacing it to prevent orphaned view subscribers.
        DeleteRelay(scope, scope.Comp.User);
        scope.Comp.User = user;

        if (TryComp(user, out ActorComponent? actor))
        {
            var coords = Transform(user).Coordinates;
            var offset = GetScopeOffset(scope, user);
            scope.Comp.RelayEntity = SpawnAtPosition(null, coords.Offset(offset));
            _viewSubscriber.AddViewSubscriber(scope.Comp.RelayEntity.Value, actor.PlayerSession);
        }

        return direction;
    }

    protected override bool Unscope(Entity<ScopeComponent> scope)
    {
        var user = scope.Comp.User;
        if (!base.Unscope(scope))
            return false;

        DeleteRelay(scope, user);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ScopingComponent>();
        while (query.MoveNext(out var user, out var scoping))
        {
            if (scoping.Scope is not { } scopeUid || !TryComp<ScopeComponent>(scopeUid, out var scope))
                continue;

            if (scope.RelayEntity is not { } relay || TerminatingOrDeleted(relay))
                continue;

            var coords = Transform(user).Coordinates;
            _transform.SetCoordinates(relay, coords.Offset(scoping.EyeOffset));
        }
    }

    protected override void DeleteRelay(Entity<ScopeComponent> scope, EntityUid? user)
    {
        if (scope.Comp.RelayEntity is not { } relay)
            return;

        scope.Comp.RelayEntity = null;

        if (TryComp(user, out ActorComponent? actor))
            _viewSubscriber.RemoveViewSubscriber(relay, actor.PlayerSession);

        if (!TerminatingOrDeleted(relay))
            QueueDel(relay);
    }
}
