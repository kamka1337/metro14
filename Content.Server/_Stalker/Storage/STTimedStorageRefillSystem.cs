using System.Linq;
using Content.Server.Storage.EntitySystems;
using Content.Shared.EntityTable;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Stalker.Storage;

/// <summary>
/// Fills and periodically refreshes <see cref="STTimedStorageRefillComponent"/> containers.
/// </summary>
public sealed partial class STTimedStorageRefillSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private StorageSystem _storage = default!;
    [Dependency] private EntityStorageSystem _entityStorage = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<STTimedStorageRefillComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<STTimedStorageRefillComponent> ent, ref MapInitEvent args)
    {
        if (Paused(ent))
            return;

        Refill(ent);
        ent.Comp.NextRefill = _timing.CurTime + ent.Comp.Interval;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var minInterval = TimeSpan.FromSeconds(1);
        var query = EntityQueryEnumerator<STTimedStorageRefillComponent>();
        while (query.MoveNext(out var uid, out var refill))
        {
            if (Paused(uid) || !Initialized(uid))
                continue;

            if (refill.NextRefill > curTime)
                continue;

            var interval = refill.Interval < minInterval ? minInterval : refill.Interval;
            refill.NextRefill = curTime + interval;
            Refill((uid, refill));
        }
    }

    private void Refill(Entity<STTimedStorageRefillComponent> ent)
    {
        if (TryComp<StorageComponent>(ent, out var storage))
        {
            if (ent.Comp.ClearBeforeRefill)
            {
                var contained = storage.Container.ContainedEntities.ToArray();
                foreach (var item in contained)
                {
                    if (!TerminatingOrDeleted(item) &&
                        !HasComp<ActorComponent>(item) &&
                        !HasComp<MindContainerComponent>(item) &&
                        !HasComp<MobStateComponent>(item))
                    {
                        Del(item);
                    }
                }
            }

            var coords = Transform(ent).Coordinates;
            foreach (var proto in _entityTable.GetSpawns(ent.Comp.Table))
            {
                var spawned = Spawn(proto, coords);
                if (!_storage.Insert(ent, spawned, out _, storageComp: storage, playSound: false))
                    Del(spawned);
            }

            return;
        }

        if (TryComp<EntityStorageComponent>(ent, out var entityStorage))
        {
            if (ent.Comp.ClearBeforeRefill)
            {
                var contained = entityStorage.Contents.ContainedEntities.ToArray();
                foreach (var item in contained)
                {
                    if (!TerminatingOrDeleted(item) &&
                        !HasComp<ActorComponent>(item) &&
                        !HasComp<MindContainerComponent>(item) &&
                        !HasComp<MobStateComponent>(item))
                    {
                        Del(item);
                    }
                }
            }

            var coords = Transform(ent).Coordinates;
            foreach (var proto in _entityTable.GetSpawns(ent.Comp.Table))
            {
                var spawned = Spawn(proto, coords);
                if (!_entityStorage.Insert(spawned, ent, entityStorage))
                    Del(spawned);
            }
        }
    }
}
