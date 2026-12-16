using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Timing;

namespace Content.Server._Stalker.Spawners;

/// <summary>
/// Handles <see cref="STMutantSpawnerComponent"/> spawning on init and respawning after death.
/// </summary>
public sealed partial class STMutantSpawnerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<STMutantSpawnerComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<STMutantSpawnerComponent> ent, ref MapInitEvent args)
    {
        if (Paused(ent))
            return;

        SpawnMutant(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<STMutantSpawnerComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (Paused(uid) || !Initialized(uid))
                continue;

            if (comp.SpawnedEntity is { } spawned)
            {
                if (Deleted(spawned) || (TryComp<MobStateComponent>(spawned, out var mobState) && mobState.CurrentState == MobState.Dead))
                {
                    comp.SpawnedEntity = null;
                    comp.NextSpawn = curTime + comp.Cooldown;
                }

                continue;
            }

            if (comp.NextSpawn is null || curTime >= comp.NextSpawn.Value)
            {
                SpawnMutant((uid, comp));
            }
        }
    }

    private void SpawnMutant(Entity<STMutantSpawnerComponent> ent)
    {
        var coords = Transform(ent).Coordinates;
        ent.Comp.SpawnedEntity = Spawn(ent.Comp.Prototype, coords);
        ent.Comp.NextSpawn = null;
    }
}
