using System.Linq;
using System.Numerics;
using Content.Server._Stalker.StalkerDB;
using Content.Server._Stalker.StalkerRepository;
using Content.Server._Stalker.Storage;
using Content.Shared._Stalker.StalkerRepository;
using Content.Shared._Stalker.Teleport;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Teleportation.Components;
using Robust.Server.GameObjects;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Stalker.Teleports.DuplicateTeleport;

public sealed partial class DuplicateTeleportSystem : SharedTeleportSystem
{
    [Dependency] private MapLoaderSystem _map = default!;
    [Dependency] private MetaDataSystem _metaDataSystem = default!;
    [Dependency] private StalkerDbSystem _stalkerDbSystem = default!;
    [Dependency] private StalkerStorageSystem _stalkerStorageSystem = default!;
    [Dependency] private AccessReaderSystem _accessReaderSystem = default!;
    [Dependency] private StalkerPortalSystem _stalkerPortals = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan StashPortalCooldownTime = TimeSpan.FromSeconds(1.5);
    private readonly Dictionary<EntityUid, TimeSpan> _portalCooldowns = new();
    private ISawmill _sawmill = default!;
    private Dictionary<string, EntityUid> ArenaMap { get; } = new();
    private Dictionary<string, EntityUid?> ArenaGrid { get; } = new();
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<DuplicateTeleportComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<DuplicateTeleportComponent, EndCollideEvent>(OnEndCollide);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        _sawmill = Logger.GetSawmill("duplicateRepositories");
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        ArenaMap.Clear();
        ArenaGrid.Clear();
        _portalCooldowns.Clear();
    }
    private void OnCollide(Entity<DuplicateTeleportComponent> entity, ref StartCollideEvent args)
    {
        var subject = args.OtherEntity;
        var portalEnt = args.OurEntity;

        if (!TryComp<ActorComponent>(subject, out var actor))
            return;

        var curTime = _timing.CurTime;
        if (_portalCooldowns.TryGetValue(subject, out var nextAllowed) && curTime < nextAllowed)
            return;

        if (!_accessReaderSystem.IsAllowed(subject, portalEnt))
            return;

        var (mapUid, gridUid) = StalkerAssertArenaLoaded(actor.PlayerSession.Name, actor.PlayerSession.UserId, entity.Comp, entity);
        if (!mapUid.IsValid())
            return;

        _portalCooldowns[subject] = curTime + StashPortalCooldownTime;

        RemComp<PortalTimeoutComponent>(subject);
        var timeout = EnsureComp<PortalTimeoutComponent>(subject);
        timeout.EnteredPortal = portalEnt;
        Dirty(subject, timeout);

        TeleportEntity(subject, new EntityCoordinates(gridUid ?? mapUid, Vector2.One));
    }

    private void OnEndCollide(Entity<DuplicateTeleportComponent> entity, ref EndCollideEvent args)
    {
        if (TryComp<PortalTimeoutComponent>(args.OtherEntity, out var timeout) &&
            timeout.EnteredPortal != args.OurEntity)
            RemCompDeferred<PortalTimeoutComponent>(args.OtherEntity);
    }

    private (EntityUid Map, EntityUid? Grid) StalkerAssertArenaLoaded(string adminCkey, NetUserId userId, DuplicateTeleportComponent component, EntityUid? returnTeleportEntityUid)
    {
        var concatenated = component.DuplicateString + adminCkey;

        if (_stalkerPortals.InStalkerTeleportDataList(concatenated))
        {
            var stalkerTeleportData = _stalkerPortals.GetFromStalkerTeleportDataList(concatenated);

            _stalkerPortals.SetReturnPortal(stalkerTeleportData.GridId, concatenated, returnTeleportEntityUid);

            return (stalkerTeleportData.MapId, stalkerTeleportData.GridId);
        }

        var isLoaded = _map.TryLoadMap(
            component.ArenaMapPath,
            out var map,
            out var grids,
            DeserializationOptions.Default with {InitializeMaps = true});

        if (grids is null || !isLoaded || map is null)
        {
            _sawmill.Error($"Couldn't load a map {component.ArenaMapPath} for {concatenated}");
            return (EntityUid.Invalid, null);
        }

        ArenaMap[concatenated] = map.Value.Owner;
        _metaDataSystem.SetEntityName(ArenaMap[concatenated], $"STALKER_MAP-{concatenated}");

        EntityUid? firstGrid = grids.Count != 0 ? grids.First() : null;

        if (firstGrid != null)
        {
            _metaDataSystem.SetEntityName(firstGrid.Value, $"STALKER_GRID-{concatenated}");
            ArenaGrid[concatenated] = firstGrid;
        }
        else
            ArenaGrid[concatenated] = null;

        if (TryComp(firstGrid, out TransformComponent? xform))
        {
            // TODO: Obsolete
            var enumerator = xform.ChildEnumerator;
            while (enumerator.MoveNext(out var entity))
            {
                if (!TryComp(entity, out StalkerRepositoryComponent? stalkerRepositoryComponent))
                    continue;

                stalkerRepositoryComponent.StorageOwner = concatenated;
                stalkerRepositoryComponent.LoadedDbJson = _stalkerDbSystem.GetInventoryJson(concatenated);
                _stalkerStorageSystem.LoadStalkerItemsByEntityUid(entity);
                var ev = new RepositoryAdminSetEvent(GetNetEntity(entity), adminCkey);
                RaiseLocalEvent(entity, ev);

                // Repository weight
                // Set specific for this repository maximum weight
                if (component.MaxWeight != 0)
                {
                    stalkerRepositoryComponent.MaxWeight = component.MaxWeight;
                }
            }
        }

        _stalkerPortals.StalkerArenaDataList.Add(new StalkerPortalSystem.StalkerArenaData(concatenated,ArenaMap[concatenated],ArenaGrid[concatenated]));

        _stalkerPortals.SetReturnPortal(ArenaGrid[concatenated],concatenated,returnTeleportEntityUid);

        return (ArenaMap[concatenated], ArenaGrid[concatenated]);
    }
}
