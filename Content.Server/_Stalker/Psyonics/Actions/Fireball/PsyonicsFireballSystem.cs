using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Stalker.Psyonics.Actions;
using Content.Shared._Stalker.Psyonics.Actions.Fireball;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Magic;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server._Stalker.Psyonics.Actions.Fireball;

public sealed partial class PsyonicsFireballSystem : BasePsyonicsActionSystem<PsyonicsFireballComponent, PsyonicsActionFireballEvent>
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private PhysicsSystem _physics = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transformSystem = default!;
    [Dependency] private GunSystem _gunSystem = default!;

    protected override void OnAction(Entity<PsyonicsFireballComponent> entity, ref PsyonicsActionFireballEvent args)
    {
        base.OnAction(entity, ref args);

        var comp = entity.Comp;
        var xform = Transform(args.Performer);
        var userVelocity = _physics.GetMapLinearVelocity(args.Performer);
        var targetMapPos = _transformSystem.ToMapCoordinates(args.Target);
        var coords = new List<EntityCoordinates>(1) { xform.Coordinates };
        foreach (var pos in coords)
        {
            // If applicable, this ensures the projectile is parented to grid on spawn, instead of the map.
            var mapPos = pos.ToMap(EntityManager, _transformSystem);
            if (targetMapPos.MapId != mapPos.MapId ||
                !float.IsFinite(targetMapPos.Position.X) || !float.IsFinite(targetMapPos.Position.Y) ||
                !float.IsFinite(mapPos.Position.X) || !float.IsFinite(mapPos.Position.Y))
                return;

            var spawnCoords = _map.TryFindGridAt(mapPos, out var gridUid, out _)
                ? pos.WithEntityId(gridUid, EntityManager)
                : new(_map.GetMap(mapPos.MapId), mapPos.Position);

            var ent = Spawn(comp.Prototype, spawnCoords);
            var direction = targetMapPos.Position - _transformSystem.ToMapCoordinates(spawnCoords).Position;
            _gunSystem.ShootProjectile(ent, direction, userVelocity, args.Performer, args.Performer);
        }
        args.Handled = true;
    }
}
