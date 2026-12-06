using System.Numerics;
using Content.Server.Decals;
using Content.Server.GameTicking;
using Content.Server.Parallax;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Stalker.BiomesSpawner;

public sealed partial class STBiomeSpawnerSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private BiomeSystem _biome = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IRobustRandom _random = default!;

    private int _seed = 27;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundStartAttemptEvent>(OnRoundStartAttempt);
        SubscribeLocalEvent<STBiomeSpawnerComponent, MapInitEvent>(OnMapInit);
    }

    private void OnRoundStartAttempt(RoundStartAttemptEvent ev)
    {
        _seed = _random.Next(100000);
    }

    private void OnMapInit(Entity<STBiomeSpawnerComponent> spawner, ref MapInitEvent args)
    {
        SpawnBiome(spawner);
        QueueDel(spawner);
    }

    private void SpawnBiome(Entity<STBiomeSpawnerComponent> spawner)
    {
        var biome = _proto.Index(spawner.Comp.Biome);
        var parent = _transform.GetParent(spawner);

        if (parent == null)
            return;

        var gridUid = parent.Owner;

        if (!TryComp<MapGridComponent>(gridUid, out var map))
            return;

        var v2i = _transform.GetGridOrMapTilePosition(spawner);
        if (!_biome.TryGetTile(v2i, biome.Layers, _seed, map, out var tile))
            return;

        _maps.SetTile(gridUid, map, v2i, tile.Value);

        var oldDecals = _decals.GetDecalsInRange(gridUid, v2i + new Vector2(0.5f, 0.5f));
        foreach (var (id, _) in oldDecals)
        {
            _decals.RemoveDecal(gridUid, id);
        }

        if (_biome.TryGetDecals(v2i, biome.Layers, _seed, map, out var decals))
        {
            foreach (var decal in decals)
            {
                _decals.TryAddDecal(decal.ID, new EntityCoordinates(gridUid, decal.Position), out _);
            }
        }

        if (_biome.TryGetEntity(v2i, biome.Layers, tile.Value, _seed, map, out var entityProto))
        {
            _entManager.SpawnEntity(entityProto,
                new EntityCoordinates(gridUid, v2i + map.TileSizeHalfVector));
        }
    }
}
