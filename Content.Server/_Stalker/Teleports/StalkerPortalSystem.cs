using System.Linq;
using System.Numerics;
using Content.Server._Stalker.StalkerDB;
using Content.Server._Stalker.Storage;
using Content.Server.Popups;
using Content.Shared._Stalker.StalkerRepository;
using Content.Shared._Stalker.Teleport;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Teleportation.Components;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Content.Shared.Buckle.Components;
using Content.Shared.Mind.Components;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map.Components;


namespace Content.Server._Stalker.Teleports;

public sealed partial class StalkerPortalSystem : SharedTeleportSystem
{
    [Dependency] private MapLoaderSystem _map = default!;
    [Dependency] private MetaDataSystem _metaDataSystem = default!;
    [Dependency] private StalkerDbSystem _stalkerDbSystem = default!;
    [Dependency] private StalkerStorageSystem _stalkerStorageSystem = default!;
    [Dependency] private AccessReaderSystem _accessReaderSystem = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PopupSystem _popup = default!;

    private static readonly TimeSpan StashPortalCooldownTime = TimeSpan.FromSeconds(1.5);
    private readonly Dictionary<EntityUid, TimeSpan> _portalCooldowns = new();
    private ISawmill _sawmill = default!;


    //Путь к карте сталкер арены
    public const string ArenaMapPath = "/Maps/_ST/PersonalStalkerArena/StalkerMap.yml";
    public Dictionary<NetUserId, EntityUid> ArenaMap { get; } = new();
    public Dictionary<NetUserId, EntityUid?> ArenaGrid { get; } = new();

    //Список сталкер арен игроков(данные о карте и гриде на котором находиться сталкер арена)
    public List<StalkerArenaData> StalkerArenaDataList = new(0);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StalkerPortalComponent, StartCollideEvent>(OnCollideStalkerPortal);
        SubscribeLocalEvent<StalkerPortalPersonalComponent, StartCollideEvent>(OnCollideStalkerPortalPersonal);


        SubscribeLocalEvent<StalkerPortalComponent, GetVerbsEvent<InteractionVerb>>(OnInteractStalkerPortal);
        SubscribeLocalEvent<StalkerPortalPersonalComponent, GetVerbsEvent<InteractionVerb>>(OnInteractStalkerPortalPersonal);
        SubscribeLocalEvent<RequestClearArenaGridsEvent>(OnClearArenaGrids);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        _sawmill = Logger.GetSawmill("repository");
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        StalkerArenaDataList.Clear();
        ArenaMap.Clear();
        ArenaGrid.Clear();
        _portalCooldowns.Clear();
    }

    private void OnInteractStalkerPortal(EntityUid uid, StalkerPortalComponent component, GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || HasComp<GhostComponent>(args.User))
            return;

        args.Verbs.Add(new InteractionVerb
        {
            Act = () => HandleStalkerPortals(uid, component, args.User, args.Target),
            Text = Loc.GetString("Enter")
        });
    }

    // При столкновении с порталом вне сталкер арены, происходит телепортация в сталкер арену
    private void OnCollideStalkerPortal(EntityUid uid, StalkerPortalComponent component, ref StartCollideEvent args)
    {
        HandleStalkerPortals(uid, component, args.OtherEntity, args.OurEntity);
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

    private void HandleStalkerPortals(EntityUid uid, StalkerPortalComponent component, EntityUid otherEntity, EntityUid ourEntity)
    {
        if (!TryComp(otherEntity, out ActorComponent? actor) || HasComp<GhostComponent>(otherEntity))
            return;

        // Check cooldown first
        var curTime = _timing.CurTime;
        PruneCooldowns(curTime);
        if (_portalCooldowns.TryGetValue(otherEntity, out var nextAllowed) && curTime < nextAllowed)
            return;

        // Check for access
        if (!component.AllowAll)
        {
            if (!_accessReaderSystem.IsAllowed(otherEntity, ourEntity))
                return;
        }

        var player = actor.PlayerSession;
        if (!_stalkerDbSystem.IsLoaded(player.Name))
        {
            _ = _stalkerDbSystem.LoadPlayer(player.Name);
            _portalCooldowns[otherEntity] = curTime + TimeSpan.FromSeconds(1);
            _popup.PopupEntity("Схрон загружается, попробуйте войти через секунду.", otherEntity, otherEntity);
            return;
        }

        var (mapUid, gridUid) = StalkerAssertArenaLoaded(player, component.PortalName, uid);
        if (!mapUid.IsValid())
            return;

        _portalCooldowns[otherEntity] = curTime + StashPortalCooldownTime;

        // Clear any stale timeout before setting the new one
        RemComp<PortalTimeoutComponent>(otherEntity);
        var timeout = EnsureComp<PortalTimeoutComponent>(otherEntity);
        timeout.EnteredPortal = ourEntity;
        Dirty(otherEntity, timeout);

        TeleportEntity(otherEntity, new EntityCoordinates(gridUid ?? mapUid, Vector2.One));
    }
    private void OnInteractStalkerPortalPersonal(EntityUid uid, StalkerPortalPersonalComponent component, GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || HasComp<GhostComponent>(args.User))
            return;

        args.Verbs.Add(new InteractionVerb
        {
            Act = () => HandleStalkerPortalPersonal(uid, component, args.User, args.Target),
            Text = Loc.GetString("Enter")
        });
    }

    private void OnClearArenaGrids(RequestClearArenaGridsEvent args)
    {
        for (var i = StalkerArenaDataList.Count - 1; i >= 0; i--)
        {
            var data = StalkerArenaDataList[i];
            if (data.GridId is not { } gridId || !HasComp<MapGridComponent>(gridId) || TerminatingOrDeleted(gridId))
            {
                if (Exists(data.MapId) && !TerminatingOrDeleted(data.MapId))
                    QueueDel(data.MapId);
                RemoveArenaFromDictionaries(data.MapId, data.GridId);
                StalkerArenaDataList.RemoveAt(i);
                continue;
            }

            var transform = Transform(gridId);

            if (GridHasActiveMind(transform))
                continue;

            QueueDel(data.MapId);
            RemoveArenaFromDictionaries(data.MapId, data.GridId);
            StalkerArenaDataList.RemoveAt(i);
        }
    }

    private void RemoveArenaFromDictionaries(EntityUid mapId, EntityUid? gridId)
    {
        var mapKeys = ArenaMap.Where(kv => kv.Value == mapId).Select(kv => kv.Key).ToList();
        foreach (var key in mapKeys)
            ArenaMap.Remove(key);

        if (gridId != null)
        {
            var gridKeys = ArenaGrid.Where(kv => kv.Value == gridId).Select(kv => kv.Key).ToList();
            foreach (var key in gridKeys)
                ArenaGrid.Remove(key);
        }
    }

    private bool GridHasActiveMind(TransformComponent transform)
    {
        var stack = new Stack<TransformComponent>();
        stack.Push(transform);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            var enumerator = current.ChildEnumerator;

            while (enumerator.MoveNext(out var child))
            {
                if (TerminatingOrDeleted(child))
                    continue;

                if (TryComp<MindContainerComponent>(child, out var mind) && mind.HasMind)
                    return true;

                if (TryComp<StrapComponent>(child, out var strap))
                {
                    foreach (var buckledEntity in strap.BuckledEntities)
                    {
                        if (TryComp<MindContainerComponent>(buckledEntity, out var mindBuckle) && mindBuckle.HasMind)
                            return true;
                    }
                }

                var childXform = Transform(child);
                if (childXform.ChildCount > 0)
                    stack.Push(childXform);
            }
        }

        return false;
    }



    // При столкновении с телепортом в сталкер арене происходит телепортация в тот телепорт из которого был выполнен вход в сталкер арену
    private void OnCollideStalkerPortalPersonal(EntityUid uid, StalkerPortalPersonalComponent component, ref StartCollideEvent args)
    {
        HandleStalkerPortalPersonal(uid, component, args.OtherEntity, args.OurEntity);
    }

    private void HandleStalkerPortalPersonal(EntityUid uid, StalkerPortalPersonalComponent component, EntityUid otherEntity, EntityUid ourEntity)
    {
        if (!TryComp<ActorComponent>(otherEntity, out _) || HasComp<GhostComponent>(otherEntity))
            return;

        var curTime = _timing.CurTime;
        if (_portalCooldowns.TryGetValue(otherEntity, out var nextAllowed) && curTime < nextAllowed)
            return;

        if (!component.ReturnPortalEntity.IsValid() || TerminatingOrDeleted(component.ReturnPortalEntity))
            return;

        _portalCooldowns[otherEntity] = curTime + StashPortalCooldownTime;

        RemComp<PortalTimeoutComponent>(otherEntity);
        var timeout = EnsureComp<PortalTimeoutComponent>(otherEntity);
        timeout.EnteredPortal = ourEntity;
        Dirty(otherEntity, timeout);

        TeleportEntity(otherEntity, new EntityCoordinates(component.ReturnPortalEntity, new Vector2(0, -1f)));
    }


    // Создание сталкер арены и её первичная настройка если она ещё не была создана, в конце возвращает координаты сталкер индивидуальной арены для игрока
    public (EntityUid Map, EntityUid? Grid) StalkerAssertArenaLoaded(ICommonSession admin, string teleportName, EntityUid? returnTeleportEntityUid)
    {
        if (InStalkerTeleportDataList(admin.Name) == true)
        {
            var stalkerTeleportData = GetFromStalkerTeleportDataList(admin.Name);

            SetReturnPortal(stalkerTeleportData.GridId,teleportName,returnTeleportEntityUid);

            return (stalkerTeleportData.MapId, stalkerTeleportData.GridId);
        }

        var isLoaded = _map.TryLoadMap(
            new(ArenaMapPath),
            out var map,
            out var grids,
            DeserializationOptions.Default with { InitializeMaps = true });

        if (grids is null || !isLoaded || map is null)
        {
            if (map != null && Exists(map.Value.Owner))
                QueueDel(map.Value.Owner);
            _sawmill.Error($"Couldn't load a map {ArenaMapPath} for {admin.Name}");
            return (EntityUid.Invalid, null);
        }

        ArenaMap[admin.UserId] = map.Value.Owner;
        _metaDataSystem.SetEntityName(ArenaMap[admin.UserId], $"STALKER_MAP-{admin.Name}");

        EntityUid? firstGrid = grids.Count != 0 ? grids.First().Owner : null;
        if (firstGrid != null)
        {
            _metaDataSystem.SetEntityName(firstGrid.Value, $"STALKER_GRID-{admin.Name}");
            ArenaGrid[admin.UserId] = firstGrid;
        }
        else
        {
            ArenaGrid[admin.UserId] = null;
        }

        if (TryComp(firstGrid, out TransformComponent? xform))
        {
            var enumerator = xform.ChildEnumerator;
            while (enumerator.MoveNext(out var entity))
            {
                /*
                if (TryComp(entity, out StoreComponent? storeComponent))
                {
                    storeComponent.Balance["Roubles"] = _stalkerDbSystem.GetMoney(admin.Name);
                }
                */

                if (!TryComp(entity, out StalkerRepositoryComponent? stalkerRepositoryComponent))
                    continue;

                stalkerRepositoryComponent.StorageOwner = admin.Name;
                stalkerRepositoryComponent.LoadedDbJson = _stalkerDbSystem.GetInventoryJson(admin.Name);
                stalkerRepositoryComponent.LoadedFromDb = _stalkerDbSystem.IsLoaded(admin.Name);
                _stalkerStorageSystem.LoadStalkerItemsByEntityUid(entity);
                var ev = new RepositoryAdminSetEvent(GetNetEntity(entity), admin.Name);
                RaiseLocalEvent(entity, ev);
                break;
            }
        }

        StalkerArenaDataList.Add(new StalkerArenaData(admin.Name, ArenaMap[admin.UserId], ArenaGrid[admin.UserId]));

        SetReturnPortal(ArenaGrid[admin.UserId],teleportName,returnTeleportEntityUid);

        return (ArenaMap[admin.UserId], ArenaGrid[admin.UserId]);
    }



    //Назначаем в персональный телепорт(который в сталкер арене) ентити айди телепорта в который необходимо вернуться при входе уже в персональный телепорт
    public void SetReturnPortal(EntityUid? teleport, string teleportName, EntityUid? returnTeleportEntityUid)
    {
        if (!TryComp(teleport, out TransformComponent? transformComponent))
            return;

        var enumerator = transformComponent.ChildEnumerator;
        while (enumerator.MoveNext(out var entity))
        {
            if (!entity.IsValid())
                continue;

            if (!TryComp(entity, out StalkerPortalPersonalComponent? portalPersonalComponent))
                continue;

            portalPersonalComponent.ReturnPortal = teleportName;
            if (returnTeleportEntityUid != null)
            {
                portalPersonalComponent.ReturnPortalEntity = (EntityUid) returnTeleportEntityUid;
            }
        }
    }

    //Проверка по логину игрока есть ли в списке сталкер арена
    public bool InStalkerTeleportDataList(string inputLogin)
    {
        for (var i = StalkerArenaDataList.Count - 1; i >= 0; i--)
        {
            var data = StalkerArenaDataList[i];
            if (data.Login != inputLogin)
                continue;

            if (!Exists(data.MapId) || TerminatingOrDeleted(data.MapId) ||
                (data.GridId != null && (!Exists(data.GridId.Value) || TerminatingOrDeleted(data.GridId.Value))))
            {
                RemoveArenaFromDictionaries(data.MapId, data.GridId);
                StalkerArenaDataList.RemoveAt(i);
                return false;
            }

            return true;
        }
        return false;
    }

    //Возвращаем данные сталкер арены
    public StalkerArenaData GetFromStalkerTeleportDataList(string inputLogin)
    {
        foreach (var data in StalkerArenaDataList)
        {
            if (data.Login == inputLogin)
            {
                return data;
            }
        }
        return null!;
    }


    //Данные о сталкер арене
    public sealed class StalkerArenaData
    {
        //Логин игрока
        public string Login;
        //Айди карты на котрой сталкер арена
        public EntityUid MapId;
        //Айди грида на котрой сталкер арена
        public EntityUid? GridId;

        public StalkerArenaData(string login, EntityUid mapId, EntityUid? gridId)
        {
            Login = login;
            MapId = mapId;
            GridId = gridId;
        }
    }
}
[Serializable]
public sealed class RepositoryAdminSetEvent : EntityEventArgs
{
    public NetEntity Repository;
    public string Admin;

    public RepositoryAdminSetEvent(NetEntity repository, string admin)
    {
        Repository = repository;
        Admin = admin;
    }
}
