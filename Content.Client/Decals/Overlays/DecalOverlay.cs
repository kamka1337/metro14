using System.Numerics;
using Content.Shared.Decals;
using DrawDepthEnum = Content.Shared.DrawDepth.DrawDepth;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Client.Decals.Overlays
{
    public sealed class DecalOverlay : Overlay
    {
        public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

        private readonly SpriteSystem _sprites;
        private readonly IEntityManager _entManager;
        private readonly IPrototypeManager _prototypeManager;
        private readonly ChunkEntitySystem _chunkEntities;
        private readonly SharedMapSystem _mapSystem;
        private readonly TransformSystem _xformSystem;
        private readonly EntityQuery<DecalChunkComponent> _decalQuery;

        private readonly Dictionary<string, (Texture Texture, bool SnapCardinals)> _cachedTextures = new(64);
        private readonly List<(DecalIndex Index, Decal Decal)> _decals = new();
        private List<Entity<MapGridComponent>> _grids = new();

        public DecalOverlay(
            SpriteSystem sprites,
            IEntityManager entManager,
            IPrototypeManager prototypeManager)
        {
            _sprites = sprites;
            _entManager = entManager;
            _prototypeManager = prototypeManager;
            _chunkEntities = _entManager.System<ChunkEntitySystem>();
            _mapSystem = _entManager.System<SharedMapSystem>();
            _xformSystem = _entManager.System<TransformSystem>();
            _decalQuery = _entManager.GetEntityQuery<DecalChunkComponent>();

            // Render after FloorTiles (F5 floor entities like KMIN floors) and before FloorObjects (carpets/vents/etc.),
            // while remaining inside the lighting/FOV pipeline.
            ZIndex = (int)DrawDepthEnum.FloorObjects;
        }

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (args.MapId == MapId.Nullspace)
                return;

            var handle = args.WorldHandle;
            var eyeAngle = args.Viewport.Eye?.Rotation ?? Angle.Zero;

            _grids.Clear();
            _mapSystem.FindGridsIntersecting(args.MapId, args.WorldBounds, ref _grids, approx: true);

            foreach (var grid in _grids)
            {
                var owner = grid.Owner;

                if (!_entManager.TryGetComponent(owner, out TransformComponent? xform))
                    continue;

                if (xform.MapID != args.MapId)
                    continue;

                var gridAABB = _xformSystem.GetInvWorldMatrix(xform).TransformBox(args.WorldBounds.Enlarged(1f));
                _decals.Clear();

                foreach (var chunkEnt in _chunkEntities.GetChunksIntersecting(owner, gridAABB))
                {
                    if (!_decalQuery.TryComp(chunkEnt.Owner, out var chunk))
                        continue;

                    foreach (var (id, decal) in chunk.Decals)
                    {
                        if (!gridAABB.Contains(decal.Coordinates))
                            continue;

                        _decals.Add((new DecalIndex(chunkEnt.Comp.Chunk, id), decal));
                    }
                }

                if (_decals.Count == 0)
                    continue;

                _decals.Sort((x, y) =>
                {
                    var zComp = x.Decal.ZIndex.CompareTo(y.Decal.ZIndex);

                    if (zComp != 0)
                        return zComp;

                    return CompareDecalIndex(x.Index, y.Index);
                });

                var (_, worldRot, worldMatrix) = _xformSystem.GetWorldPositionRotationMatrix(xform);
                handle.SetTransform(worldMatrix);

                foreach (var (_, decal) in _decals)
                {
                    if (!_cachedTextures.TryGetValue(decal.Id, out var cache))
                    {
                        // Nothing to cache someone messed up
                        if (!_prototypeManager.TryIndex<DecalPrototype>(decal.Id, out var decalProto))
                            continue;

                        cache = (_sprites.Frame0(decalProto.Sprite), decalProto.SnapCardinals);
                        _cachedTextures[decal.Id] = cache;
                    }

                    var cardinal = Angle.Zero;

                    if (cache.SnapCardinals)
                    {
                        var worldAngle = eyeAngle + worldRot;
                        cardinal = worldAngle.GetCardinalDir().ToAngle();
                    }

                    var angle = decal.Angle - cardinal;

                    if (angle.Equals(Angle.Zero))
                        handle.DrawTexture(cache.Texture, decal.Coordinates, decal.Color);
                    else
                        handle.DrawTexture(cache.Texture, decal.Coordinates, angle, decal.Color);
                }
            }
        }

        private static int CompareDecalIndex(DecalIndex x, DecalIndex y)
        {
            var xCompare = x.Chunk.X.CompareTo(y.Chunk.X);

            if (xCompare != 0)
                return xCompare;

            var chunkYCompare = x.Chunk.Y.CompareTo(y.Chunk.Y);

            if (chunkYCompare != 0)
                return chunkYCompare;

            return x.Id.CompareTo(y.Id);
        }
    }
}
