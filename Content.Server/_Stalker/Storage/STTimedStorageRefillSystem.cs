using Content.Server.Storage.EntitySystems;
using Content.Shared.EntityTable;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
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
        var query = EntityQueryEnumerator<STTimedStorageRefillComponent>();
        while (query.MoveNext(out var uid, out var refill))
        {
            if (Paused(uid) || !Initialized(uid))
                continue;

            if (refill.NextRefill > curTime)
                continue;

            refill.NextRefill = curTime + refill.Interval;
            Refill((uid, refill));
        }
    }

    private void Refill(Entity<STTimedStorageRefillComponent> ent)
    {
        if (TryComp<StorageComponent>(ent, out var storage))
        {
            if (ent.Comp.ClearBeforeRefill)
            {
                var contained = storage.Container.ContainedEntities;
                for (var i = contained.Count - 1; i >= 0; i--)
                {
                    Del(contained[i]);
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
                var contained = entityStorage.Contents.ContainedEntities;
                for (var i = contained.Count - 1; i >= 0; i--)
                {
                    Del(contained[i]);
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
