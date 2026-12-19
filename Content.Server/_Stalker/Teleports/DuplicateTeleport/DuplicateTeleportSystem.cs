using System.Linq;
using System.Numerics;
using Content.Server._Stalker.StalkerDB;
using Content.Server._Stalker.StalkerRepository;
using Content.Server._Stalker.Storage;
using Content.Server.Popups;
using Content.Shared._Stalker.StalkerRepository;
using Content.Shared._Stalker.Teleport;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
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
    [Dependency] private PopupSystem _popup = default!;

    private static readonly TimeSpan StashPortalCooldownTime = TimeSpan.FromSeconds(1.5);
    private readonly Dictionary<EntityUid, TimeSpan> _portalCooldowns = new();
    private ISawmill _sawmill = default!;
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<DuplicateTeleportComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<DuplicateTeleportComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<DuplicateTeleportComponent, EndCollideEvent>(OnEndCollide);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        _sawmill = Logger.GetSawmill("duplicateRepositories");
    }

    private void OnComponentInit(Entity<DuplicateTeleportComponent> entity, ref ComponentInit args)
    {
        _stalkerDbSystem.RegisterPrefix(entity.Comp.DuplicateString);
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _portalCooldowns.Clear();
    }

    private void PruneCooldowns(TimeSpan curTime)
    {
        if (_portalCooldowns.Count < 128)
            return;

        var expired = _portalCooldowns
            .Where(kv => !Exists(kv.Key) || TerminatingOrDeleted(kv.Key) || curTime >= kv.Value)
            .Select(kv => kv.Key)
            .ToList();
        foreach (var key in expired)
            _portalCooldowns.Remove(key);
    }

    private void OnCollide(Entity<DuplicateTeleportComponent> entity, ref StartCollideEvent args)
    {
        var subject = args.OtherEntity;
        var portalEnt = args.OurEntity;

        if (!TryComp<ActorComponent>(subject, out var actor) || HasComp<GhostComponent>(subject))
            return;

        var curTime = _timing.CurTime;
        PruneCooldowns(curTime);
        if (_portalCooldowns.TryGetValue(subject, out var nextAllowed) && curTime < nextAllowed)
            return;

        if (!_accessReaderSystem.IsAllowed(subject, portalEnt))
            return;

        _stalkerDbSystem.RegisterPrefix(entity.Comp.DuplicateString);
        var concatenated = entity.Comp.DuplicateString + actor.PlayerSession.Name;
        if (!_stalkerDbSystem.TryGetInventoryJson(concatenated, out var loadedJson))
        {
            _ = _stalkerDbSystem.LoadPlayer(concatenated);
            _portalCooldowns[subject] = curTime + TimeSpan.FromSeconds(1);
            _popup.PopupEntity("Схрон загружается, попробуйте войти через секунду.", subject, subject);
            return;
        }

        var (mapUid, gridUid) = StalkerAssertArenaLoaded(actor.PlayerSession.Name, loadedJson, entity.Comp, entity);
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

    private (EntityUid Map, EntityUid? Grid) StalkerAssertArenaLoaded(string adminCkey, string loadedJson, DuplicateTeleportComponent component, EntityUid? returnTeleportEntityUid)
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
            if (map != null && Exists(map.Value.Owner))
                QueueDel(map.Value.Owner);
            _sawmill.Error($"Couldn't load a map {component.ArenaMapPath} for {concatenated}");
            return (EntityUid.Invalid, null);
        }

        var mapUid = map.Value.Owner;
        _metaDataSystem.SetEntityName(mapUid, $"STALKER_MAP-{concatenated}");

        EntityUid? firstGrid = grids.Count != 0 ? grids.First() : null;

        if (firstGrid != null)
        {
            _metaDataSystem.SetEntityName(firstGrid.Value, $"STALKER_GRID-{concatenated}");
        }

        if (TryComp(firstGrid, out TransformComponent? xform))
        {
            var enumerator = xform.ChildEnumerator;
            while (enumerator.MoveNext(out var entity))
            {
                if (!TryComp(entity, out StalkerRepositoryComponent? stalkerRepositoryComponent))
                    continue;

                // Set MaxWeight before loading items from DB.
                if (component.MaxWeight != 0)
                {
                    stalkerRepositoryComponent.MaxWeight = component.MaxWeight;
                }

                stalkerRepositoryComponent.StorageOwner = concatenated;
                stalkerRepositoryComponent.LoadedDbJson = loadedJson;
                stalkerRepositoryComponent.LoadedFromDb = true;
                _stalkerStorageSystem.LoadStalkerItemsByEntityUid(entity);
                var ev = new RepositoryAdminSetEvent(GetNetEntity(entity), adminCkey);
                RaiseLocalEvent(entity, ev);
            }
        }

        _stalkerPortals.StalkerArenaDataList.Add(new StalkerPortalSystem.StalkerArenaData(concatenated, mapUid, firstGrid));

        _stalkerPortals.SetReturnPortal(firstGrid, concatenated, returnTeleportEntityUid);

        return (mapUid, firstGrid);
    }
}
