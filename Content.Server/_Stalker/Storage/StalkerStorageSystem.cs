using System.Linq;
using System.Text.Json;
using Content.Server.VendingMachines;
using Content.Shared.Interaction;
using Content.Shared.VendingMachines;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using System.Text.Json.Nodes;
using Content.Server._Stalker.StalkerDB;
using Content.Server._Stalker.StalkerRepository;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared._Stalker.StalkerRepository;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Clothing.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.FixedPoint;
using Content.Shared.Light.Components;
using Content.Shared.Paper;
using Content.Shared.Stacks;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Botany.Items.Components;
using Content.Shared._Stalker;
using Content.Shared._Stalker.Storage;
using Content.Shared.Power.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Stalker.Storage;

public sealed partial class StalkerStorageSystem : SharedStalkerStorageSystem
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private StalkerDbSystem _stalkerDbSystem = default!;
    [Dependency] private BatterySystem _batterySys = default!;
    [Dependency] private StalkerRepositorySystem _stalkerRepositorySystem = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    private delegate List<object> DelegateItemStalkerConverter(EntityUid inputEntityUid);

    //Коллекция конвентеров для предметов
    private readonly Dictionary<string, DelegateItemStalkerConverter> _convertersItemStalker = new(0);
    private readonly HashSet<Type> _blackListDelChildrenOnSpawnComponent = new(0);
    private readonly HashSet<string> _blackListContainerNames = new(0);
    private readonly Dictionary<string, EntProtoId> _mapping = [];

    private void InstallLists()
    {
        _blackListDelChildrenOnSpawnComponent.Add(typeof(ToggleableClothingComponent));
        _blackListDelChildrenOnSpawnComponent.Add(typeof(HandheldLightComponent));
        _blackListDelChildrenOnSpawnComponent.Add(typeof(SolutionComponent));

        _blackListContainerNames.Add("toggleable-clothing");
        _blackListContainerNames.Add("actions");
    }

    private bool IsBlackListed(EntityUid inputItem)
    {
        foreach (var component in _entityManager.GetComponents(inputItem))
        {
            if (_blackListDelChildrenOnSpawnComponent.Contains(component.GetType()))
                return true;

        }
        return false;
    }

    /// <inheritdoc/>
    public override void Initialize()
    {
        InstallLists();

        SubscribeLocalEvent<StalkerStorageComponent, InteractUsingEvent>(OnInteractUsing);

        // Обычный предмет
        _convertersItemStalker.Add("M", ConverterSimpleItemStalker);

        // Предмет с патронами(например магазин)
        _convertersItemStalker.Add("MB", ConverterAmmoItemStalker);

        // Предмет который имеет стак
        _convertersItemStalker.Add("MS", ConverterStackItemStalker);

        _convertersItemStalker.Add("MP", ConverterPaperItemStalker);
        _convertersItemStalker.Add("ML", ConverterBatteryItemStalker);
        _convertersItemStalker.Add("ME", ConverterSolutionItemStalker); // Solutions
        _convertersItemStalker.Add("MC", ConverterCartridgeItemStalker);
        // Доделать еще конвентеры для предметов с жидкостями и т.д.
    }

    #region HelperMethods

    // Получить имя прототипа(например у лома имя прототипа будет "Crowbar") по его EntityUid
    public string GetPrototypeName(EntityUid inputItemUid)
    {
        if (!TryComp(inputItemUid, out MetaDataComponent? metaData))
            return "";
        return metaData.EntityPrototype?.ID == null ? "" : metaData.EntityPrototype.ID;
    }

    // Получить название ентити(имя в мире, например "Лом") по его EntityUid
    public string GetNameEntity(EntityUid inputItemUid)
    {
        return !TryComp(inputItemUid, out MetaDataComponent? metaData) ? "" : metaData.EntityName;
    }

    #endregion

    #region Converters

    public List<object> ConvertToIItemStalkerStorage(EntityUid InputItem)
    {
        List<object> ReturnList = new List<object>(0);
        string Components = "";

        if (TryComp(InputItem, out MetaDataComponent? _))
        {
            Components += "M";
        }
        if (TryComp(InputItem, out BallisticAmmoProviderComponent? _))
        {
            Components += "B";
        }
        if (TryComp(InputItem, out StackComponent? _))
        {
            Components += "S";
        }
        if (TryComp(InputItem, out PaperComponent? _))
        {
            Components += "P";
        }
        if (TryComp(InputItem, out BatteryComponent? _))
        {
            Components += "L";
        }

        if (TryComp(InputItem, out SolutionContainerManagerComponent? _) &&
            !HasComp<BatteryComponent>(InputItem) &&
            !HasComp<StackComponent>(InputItem) &&
            !HasComp<PaperComponent>(InputItem) &&
            !HasComp<SeedComponent>(InputItem))
        {
            Components += "E";
        }
        if (TryComp(InputItem, out CartridgeAmmoComponent? _)) // Cartridges
        {
            Components += "C";
        }

        if (_convertersItemStalker.TryGetValue(Components, out var converter))
        {
            return converter(InputItem);
        }

        // Fallback for combined component sets (e.g. "MSC" for STCartridge545Military stacks).
        if (HasComp<BallisticAmmoProviderComponent>(InputItem))
            return ConverterAmmoItemStalker(InputItem);
        if (HasComp<StackComponent>(InputItem))
            return ConverterStackItemStalker(InputItem);
        if (HasComp<PaperComponent>(InputItem))
            return ConverterPaperItemStalker(InputItem);
        if (HasComp<BatteryComponent>(InputItem))
            return ConverterBatteryItemStalker(InputItem);
        if (HasComp<SolutionContainerManagerComponent>(InputItem) && !HasComp<SeedComponent>(InputItem))
            return ConverterSolutionItemStalker(InputItem);
        if (HasComp<CartridgeAmmoComponent>(InputItem))
            return ConverterCartridgeItemStalker(InputItem);

        return ConverterSimpleItemStalker(InputItem);
    }

    public List<object> ConverterSimpleItemStalker(EntityUid inputItem)
    {
        var returnList = new List<object>(0) { new SimpleItemStalker(GetPrototypeName(inputItem)) };
        return returnList;
    }

    public List<object> ConverterStackItemStalker(EntityUid inputItem)
    {
        var returnList = new List<object>(0);

        if (TryComp(inputItem, out StackComponent? stackComponent))
            returnList.Add(new StackItemStalker(GetPrototypeName(inputItem), 1u, (uint)stackComponent.Count));

        return returnList;
    }

    private List<object> ConverterPaperItemStalker(EntityUid inputItem)
    {
        var returnList = new List<object>(0);

        if (!TryComp(inputItem, out PaperComponent? paperComponent))
            return returnList;

        var paper = new PaperItemStalker(GetPrototypeName(inputItem), 1, paperComponent.Content, paperComponent.ContentSize);

        if (paperComponent.StampState != null)
        {
            paper.StampState = paperComponent.StampState;
        }

        var newListStampStalkerData = new List<PaperItemStalker.StampStalkerData>(0);

        foreach (var stamp in paperComponent.StampedBy)
        {
            var colorStamp = new PaperItemStalker.StampColorStalkerData(stamp.StampedColor.R, stamp.StampedColor.G, stamp.StampedColor.B, stamp.StampedColor.A);
            var newStamp = new PaperItemStalker.StampStalkerData(stamp.StampedName, colorStamp);

            newListStampStalkerData.Add(newStamp);
        }

        paper.ListStampStalkerData = newListStampStalkerData;
        returnList.Add(paper);

        return returnList;
    }

    private List<object> ConverterAmmoItemStalker(EntityUid inputItem)
    {
        var returnList = new List<object>(0);

        if (!TryComp(inputItem, out BallisticAmmoProviderComponent? ammoProvider))
            return returnList;

        var defaultProto = ammoProvider.Proto;
        if (defaultProto == null && ammoProvider.Container.ContainedEntities.Count != 0)
        {
            var ent = ammoProvider.Container.ContainedEntities.First();
            defaultProto = GetPrototypeName(ent);
        }

        // Convert EntProtoId list to strings for JSON serialization compatibility.
        // EntProtoId is a readonly record struct that System.Text.Json cannot reliably deserialize.
        // Prefer ammoProvider.Entities; if it fell out of sync with Container (older stash bug), recover from Container.
        var sourceEntities = ammoProvider.Entities.Count >= ammoProvider.Container.ContainedEntities.Count
            ? (IEnumerable<EntityUid>)ammoProvider.Entities
            : ammoProvider.Container.ContainedEntities;
        var completeEntProtos = sourceEntities
            .Where(e => Exists(e) && !TerminatingOrDeleted(e))
            .Select(GetPrototypeName)
            .ToList();

        // Pad with default Proto for any unspawned ammo not yet tracked in EntProtos.
        // Inserted at beginning because unspawned ammo is oldest and used last (LIFO order).
        var untracked = ammoProvider.Count - completeEntProtos.Count;
        if (untracked > 0 && defaultProto != null)
        {
            for (var i = 0; i < untracked; i++)
            {
                completeEntProtos.Insert(0, (string)defaultProto.Value);
            }
        }

        // stalker-en-changes-start
        // Clamp to actual ammo count — prevents persisting stale entries from TakeAmmo desync
        if (completeEntProtos.Count > ammoProvider.Count)
        {
            completeEntProtos.RemoveRange(0, completeEntProtos.Count - ammoProvider.Count);
        }
        // stalker-en-changes-end


        returnList.Add(new AmmoContainerStalker(
            GetPrototypeName(inputItem),
            defaultProto,
            completeEntProtos,
            ammoProvider.Count));

        return returnList;
    }

    private List<object> ConverterBatteryItemStalker(EntityUid item)
    {
        var returnList = new List<object>(0);
        if (!TryComp<BatteryComponent>(item, out var battery))
            return returnList;
        returnList.Add(new BatteryItemStalker(_batterySys.GetCharge((item, battery)), GetPrototypeName(item)));
        return returnList;
    }

    private List<object> ConverterSolutionItemStalker(EntityUid item)
    {
        var returnList = new List<object>(capacity: 0);
        if (!TryComp<SolutionContainerManagerComponent>(item, out _) ||
            !TryComp<ContainerManagerComponent>(item, out var containerMan))
            return returnList;
        var dict = new Dictionary<string, List<ReagentQuantity>>();
        var volume = FixedPoint2.Zero;
        foreach (var container in containerMan.Containers)
        {
            var split = container.Key.Split('@', 2);
            if (split.Length < 2 || split[0] != "solution")
                continue;
            foreach (var element in container.Value.ContainedEntities)
            {
                if (!TryComp<SolutionComponent>(element, out var solution))
                    continue;
                dict[split[1]] = new List<ReagentQuantity>(solution.Solution.Contents);
                volume += solution.Solution.Volume;
            }
        }
        returnList.Add(new SolutionItemStalker(dict, GetPrototypeName(item), volume));
        return returnList;
    }

    public List<object> ConverterCartridgeItemStalker(EntityUid item)
    {
        var returnList = new List<object>(capacity: 0);
        if (!TryComp<CartridgeAmmoComponent>(item, out var ammoComp))
            return returnList;
        if (ammoComp.Spent)
        {
            returnList.Add(new AmmoItemStalker(GetPrototypeName(item), true));
            return returnList;
        }
        returnList.Add(new AmmoItemStalker(GetPrototypeName(item), false));
        return returnList;
    }

    #endregion

    #region ItemOperations

    public void LoadStalkerItemsByEntityUid(EntityUid inputEntity)
    {
        var deserializedFromJson = new List<IItemStalkerStorage>();
        if (!TryComp(inputEntity, out StalkerRepositoryComponent? stalkerRepositoryComponent) || stalkerRepositoryComponent.LoadedDbJson == string.Empty)
            return;

        stalkerRepositoryComponent.LoadedFromDb = true;
        var fromDbPlayerInventory = InventoryFromJson(stalkerRepositoryComponent.LoadedDbJson);

        foreach (var item in fromDbPlayerInventory.AllItems)
        {
            if (item is not IItemStalkerStorage storageItem)
                continue;

            storageItem.PrototypeName = MapPrototype(storageItem.PrototypeName);

            if (item is AmmoContainerStalker ammoContainer)
                ammoContainer.EntProtoIds = MapPrototype(ammoContainer.EntProtoIds);

            deserializedFromJson.Add(storageItem);
        }

        foreach (var itemConverted in deserializedFromJson)
        {
            AddToVendingMachineProtoByName(itemConverted.Identifier(), itemConverted.PrototypeName, stalkerRepositoryComponent, itemConverted);
        }
    }

    /// <summary>
    /// Maps a list of prototype IDs through the prototype mapping table.
    /// Used to handle prototype ID changes between game versions.
    /// </summary>
    private List<string> MapPrototype(in List<string> protoIds)
    {
        return protoIds.Select(id => (string)MapPrototype((EntProtoId)id)).ToList();
    }

    private EntProtoId MapPrototype(EntProtoId protoId)
    {
        var prototype = protoId;
        if (_mapping.TryGetValue(prototype, out var newPrototype))
            prototype = newPrototype;

        if (!_prototype.HasIndex(prototype))
            Log.Error($"A non-existent prototype entity in the stash {prototype}");

        return prototype;
    }

    public void SpawnedItem(EntityUid inputItemUid, IItemStalkerStorage? nextSpawnOptions)
    {
        if (IsBlackListed(inputItemUid) == false && !HasComp<SolutionContainerManagerComponent>(inputItemUid))
        {
            DeleteChildren(inputItemUid);
            DeleteAmmo(inputItemUid);
        }

        if (TryComp<ItemSlotsComponent>(inputItemUid, out var slots))
        {
            foreach (var slot in slots.Slots)
            {
                QueueDel(slot.Value.Item);
                if (slot.Value.Item == null)
                    continue;
                Logger.Debug($"Deleted {Name(slot.Value.Item.Value)}");
            }
        }
        switch (nextSpawnOptions)
        {
            case null:
                return;
            case StackItemStalker sitOptions:
                {
                    if (TryComp(inputItemUid, out StackComponent? stackComponent))
                    {
                        var maxCount = _prototype.TryIndex(stackComponent.StackTypeId, out var stackProto) && stackProto.MaxCount.HasValue
                            ? stackProto.MaxCount.Value
                            : int.MaxValue;
                        var count = (int)Math.Clamp((long)sitOptions.StackCount, 1L, maxCount);
                        _stack.SetCount((inputItemUid, stackComponent), count);
                    }
                    break;
                }
            case BatteryItemStalker options:
                if (TryComp<BatteryComponent>(inputItemUid, out var batteryComponent))
                {
                    if (float.IsFinite(options.CurrentCharge) && options.CurrentCharge >= 0f)
                        _batterySys.SetCharge((inputItemUid, batteryComponent), options.CurrentCharge);
                }
                break;
            case AmmoContainerStalker options:
                if (TryComp<BallisticAmmoProviderComponent>(inputItemUid, out var ammoProvider))
                {
                    var containerSystem = EntityManager.System<SharedContainerSystem>();
                    var gunSystem = EntityManager.System<SharedGunSystem>();

                    // Synchronously clear any existing spawned rounds from both Container and Entities
                    // so QueueDel leftovers do not block inserts or desync GetBallisticShots().
                    var existingRounds = ammoProvider.Container.ContainedEntities.ToList();
                    foreach (var oldRound in existingRounds)
                    {
                        containerSystem.Remove(oldRound, ammoProvider.Container, force: true);
                        Del(oldRound);
                    }
                    var restoredEntities = new List<EntityUid>();
                    ammoProvider.Entities = restoredEntities;
                    ammoProvider.UnspawnedCount = 0;

                    var clampedCount = Math.Clamp(options.AmmoCount, 0, Math.Max(0, ammoProvider.Capacity));

                    if (options.EntProtoIds != null && options.EntProtoIds.Count > 0)
                    {
                        var coords = Transform(inputItemUid).Coordinates;
                        var toRestore = Math.Min(clampedCount, options.EntProtoIds.Count);
                        var startIdx = options.EntProtoIds.Count - toRestore;
                        for (var i = startIdx; i < options.EntProtoIds.Count; i++)
                        {
                            var ammoId = options.EntProtoIds[i];
                            if (string.IsNullOrEmpty(ammoId) || !_prototype.HasIndex<EntityPrototype>(ammoId))
                                continue;
                            var round = Spawn(ammoId, coords);
                            if (containerSystem.Insert(round, ammoProvider.Container))
                            {
                                restoredEntities.Add(round);
                            }
                            else
                            {
                                Del(round);
                            }
                        }

                        ammoProvider.Entities = restoredEntities;
                        ammoProvider.Proto = options.AmmoPrototypeName != null && _prototype.HasIndex<EntityPrototype>(options.AmmoPrototypeName)
                            ? options.AmmoPrototypeName
                            : ammoProvider.Proto;
                        var remainingUnspawned = Math.Max(0, clampedCount - restoredEntities.Count);
                        if (ammoProvider.Proto != null)
                            ammoProvider.UnspawnedCount = remainingUnspawned;
                    }
                    else if (options.AmmoPrototypeName != null && _prototype.HasIndex<EntityPrototype>(options.AmmoPrototypeName))
                    {
                        ammoProvider.Proto = options.AmmoPrototypeName;
                        ammoProvider.UnspawnedCount = clampedCount;
                    }

                    Dirty(inputItemUid, ammoProvider);
                    gunSystem.UpdateBallisticAppearance((inputItemUid, ammoProvider));
                }
                break;
            case SolutionItemStalker options:
                {
                    if (TryComp<ContainerManagerComponent>(inputItemUid, out var containerMan))
                    {
                        foreach (var container in containerMan.Containers)
                        {
                            var split = container.Key.Split('@', 2);
                            if (split.Length < 2 || split[0] != "solution") // If it is not a solution container we don't need to iterate through it
                                continue;
                            foreach (var element in container.Value.ContainedEntities)
                            {
                                if (!TryComp<SolutionComponent>(element, out var solution))
                                    continue;
                                solution.Solution.RemoveAllSolution();
                                if (options.Contents == null || !options.Contents.TryGetValue(split[1], out var contents) || contents == null)
                                    continue;
                                foreach (var quan in contents)
                                {
                                    solution.Solution.AddReagent(quan);
                                }
                                Dirty(element, solution);
                            }
                        }
                    }
                    break;
                }
            case AmmoItemStalker options:
                {
                    if (TryComp<CartridgeAmmoComponent>(inputItemUid, out var ammoComp))
                    {
                        ammoComp.Spent = options.Exhausted;
                        _appearance.SetData(inputItemUid, AmmoVisuals.Spent, options.Exhausted);
                    }
                    break;
                }
        }

        if (nextSpawnOptions is not PaperItemStalker paperItemStalker)
            return;

        if (!TryComp(inputItemUid, out PaperComponent? paperComponent))
            return;

        paperComponent.Content = paperItemStalker.Content;
        paperComponent.ContentSize = paperItemStalker.ContentSize;


        if (paperItemStalker.ListStampStalkerData.Count > 0)
        {
            var newStampedBy = new List<StampDisplayInfo>(0);
            foreach (var data in paperItemStalker.ListStampStalkerData)
            {
                var newStampedByOne = new StampDisplayInfo
                {
                    StampedName = data.StampedName,
                    StampedColor = new Color(data.PaperColorStalkerData.R, data.PaperColorStalkerData.G, data.PaperColorStalkerData.B, data.PaperColorStalkerData.A)
                };
                newStampedBy.Add(newStampedByOne);
            }

            paperComponent.StampedBy = newStampedBy;
        }

        if (paperItemStalker.StampState != "")
        {
            paperComponent.StampState = paperItemStalker.StampState;
        }
    }

    private void DeleteAmmo(EntityUid inputItemUid)
    {
        if (!TryComp(inputItemUid, out BallisticAmmoProviderComponent? ammoProvider))
            return;
        ammoProvider.UnspawnedCount = 0;
    }

    private void DeleteChildren(EntityUid inputItemUid)
    {
        if (!TryComp(inputItemUid, out TransformComponent? transform))
            return;
        var enumerator = transform.ChildEnumerator;
        while (enumerator.MoveNext(out var child))
        {
            QueueDel(child);
            Logger.Debug($"Deleted {Name(child)}");
        }
    }

    #endregion

    #region ContainerOperations

    //Получить содержимое всех контейнеров(в сумках, частях тела,частях оружия и т.д.)

    private List<EntityUid> GetAllContainersUidItems(EntityUid inputItem)
    {
        var allContainerUids = new List<EntityUid>(0);
        allContainerUids.AddRange(GetContainerUids(inputItem));
        return allContainerUids;
    }

    //Получить контейнеры из ContainerManagerComponent
    private List<EntityUid> GetContainerUids(EntityUid inputItemUid)
    {
        var containerUids = new List<EntityUid>(0);

        if (!TryComp(inputItemUid, out ContainerManagerComponent? managerComponent))
            return containerUids;

        foreach (var container in managerComponent.Containers)
        {
            if (_blackListContainerNames.Contains(container.Key))
                continue;

            foreach (var entity in container.Value.ContainedEntities)
            {
                //Добавляем предмет который внутри
                containerUids.Add(entity);

                //Добавляем еще предметы если они существуют внутри добавляемого обьекта
                containerUids.AddRange(GetAllContainersUidItems(entity));
            }
        }
        return containerUids;
    }

    //Получить контейнеры из ContainerManagerComponent без черного списка
    public List<EntityUid> GetSomeContainerUidsWithoutBlackList(EntityUid inputItemUid)
    {
        var containerUids = new List<EntityUid>(0);

        if (!TryComp(inputItemUid, out ContainerManagerComponent? managerComponent))
            return containerUids;

        foreach (var container in managerComponent.Containers)
        {
            foreach (var entity in container.Value.ContainedEntities)
            {
                //Добавляем предмет который внутри
                containerUids.Add(entity);

                //Добавляем еще предметы если они существуют внутри добавляемого обьекта
                containerUids.AddRange(GetSomeContainerUidsWithoutBlackList(entity));
            }
        }
        return containerUids;
    }

    #endregion

    #region VendingStorageOperations

    private void RefreshUI(EntityUid uid, object vendingComponent)
    {
        //var state = new VendingMachineInterfaceState(_vendingMachineSystem.GetAllInventory(uid,vendingComponent)); // ST-TODO
        //_userInterfaceSystem.SetUiState(uid, VendingMachineUiKey.Key, state); // ST-TODO
    }

    private void OnInteractUsing(EntityUid uid, StalkerStorageComponent component, InteractUsingEvent args)
    {
        /*
        if (!TryComp(args.Used, out MetaDataComponent? metaData) ||
            !TryComp(uid, out VendingMachineComponent? vComponent) ||
            metaData.EntityPrototype?.ID == null)
            return;

        //Вставляем предметы(их EntityUid) которые находятся внутри контейнеров в этом предмете
        var itemsToAdd = GetAllContainersUidItems(args.Used);
        itemsToAdd.Add(args.Used);


        var convertedItemsToAdd = new List<object>(0);

        foreach (var item in itemsToAdd)
        {
            convertedItemsToAdd.AddRange(ConvertToIItemStalkerStorage(item));
        }

        foreach (var itemConverted in convertedItemsToAdd)
        {
            if (itemConverted is IItemStalkerStorage itemStalkerStorage)
            {
                AddToVendingMachineProtoByName(itemStalkerStorage.Identifier(),itemStalkerStorage.PrototypeName,vComponent,itemConverted);
            }
        }

        if (TryComp<ActorComponent>(args.User, out _))
        {
            SaveStorage((args.Target, vComponent));
        }

        QueueDel(args.Used);
        RefreshUI(uid,vComponent);
        */
    }

    //Добавить в VendingMachineComponent предмет по ключу и имени его прототипа
    private void AddToVendingMachineProtoByName(string keyIdentifier, string protoName, StalkerRepositoryComponent _stalkerRepositoryComponent, object stalkerItem)
    {
        RepositoryItemInfo NewRepositoryItemInfo = _stalkerRepositorySystem.GenerateItemInfoByPrototype(protoName);
        NewRepositoryItemInfo.SStorageData = stalkerItem;
        NewRepositoryItemInfo.Identifier = keyIdentifier;

        var Count = (int)((IItemStalkerStorage)stalkerItem).CountVendingMachine;
        if (Count < 1)
            return;

        _stalkerRepositorySystem.InsertToRepo((_stalkerRepositoryComponent.Owner, _stalkerRepositoryComponent), NewRepositoryItemInfo, Count);

        /*
        var countVendingMachine = ((IItemStalkerStorage) stalkerItem).CountVendingMachine;
        if (protoName == "" ||
            keyIdentifier == "")
            return;

        if (vendingComponent.Inventory.ContainsKey(keyIdentifier))
        {
            vendingComponent.Inventory[keyIdentifier].Amount += countVendingMachine;
            ((IItemStalkerStorage) vendingComponent.Inventory[keyIdentifier].SStorageData).CountVendingMachine += countVendingMachine;
        }
        else
        {
            vendingComponent.Inventory.Add(keyIdentifier,new VendingMachineInventoryEntry(InventoryType.Regular,protoName,countVendingMachine,stalkerItem));
        }
        */
    }

    #endregion

    //Сохранить инвентарь
    public void SaveStorage(StalkerRepositoryComponent _stalkerRepositoryComponent)
    {
        if (!_stalkerRepositoryComponent.LoadedFromDb || string.IsNullOrEmpty(_stalkerRepositoryComponent.StorageOwner))
            return;

        if (!_stalkerDbSystem.IsLoaded(_stalkerRepositoryComponent.StorageOwner))
            return;

        var inventory = new AllStorageInventory();
        foreach (var item in _stalkerRepositoryComponent.ContainedItems)
        {
            if (item.SStorageData is EmptyItemStalker)
                continue;

            if (item.SStorageData is IItemStalkerStorage storage)
            {
                storage.CountVendingMachine = (uint)Math.Max(0, item.Count);
                inventory.AllItems.Add(storage);
            }
        }

        var json = InventoryToJson(inventory);

        _stalkerDbSystem.SetInventoryJson(_stalkerRepositoryComponent.StorageOwner, json);
    }

    public void ClearStorage(EntityUid uid)
    {
        if (!TryComp<StalkerRepositoryComponent>(uid, out var comp))
            return;

        comp.ContainedItems.Clear();
        comp.CurrentWeight = 0f;

        comp.LoadedDbJson = StalkerDbSystem.DefaultStalkerItems;
        LoadStalkerItemsByEntityUid(uid);

        _stalkerDbSystem.ClearInventoryJson(comp.StorageOwner);
    }

    public void ClearStorages(string? login)
    {
        if (login == null)
            return;

        var query = EntityQueryEnumerator<StalkerRepositoryComponent>();

        while (query.MoveNext(out var uid, out var stalkerRepositoryComponent))
        {
            if (_stalkerDbSystem.MatchesLogin(stalkerRepositoryComponent.StorageOwner, login))
            {
                // Clear the repository
                stalkerRepositoryComponent.ContainedItems.Clear();

                // just in case, reset the current weight
                stalkerRepositoryComponent.CurrentWeight = 0;

                // Reset the loaded DB JSON to default items (2k roubles)
                stalkerRepositoryComponent.LoadedDbJson = StalkerDbSystem.DefaultStalkerItems;
                LoadStalkerItemsByEntityUid(uid);
            }
        }

        // Clear the repositories in db
        _stalkerDbSystem.ClearAllRepositories(login);
    }

    public static string InventoryToJson(AllStorageInventory inputAllStorageInventory)
    {
        return JsonSerializer.Serialize(inputAllStorageInventory);
    }

    private static AllStorageInventory InventoryFromJson(string jsonText)
    {
        var playerInventory = new AllStorageInventory();
        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(jsonText);
        }
        catch (Exception e)
        {
            Logger.GetSawmill("stalker.storage").Error($"Failed to parse stash JSON: {e.Message}");
            return playerInventory;
        }

        var jsonArray = parsed?["AllItems"]?.AsArray();

        if (jsonArray == null)
            return playerInventory;

        foreach (var node in jsonArray)
        {
            if (node == null)
                continue;

            try
            {
                object? newObject = null;
                switch (node["ClassType"]?.ToString())
                {
                    case "SimpleItemStalker":
                        newObject = node.Deserialize<SimpleItemStalker>();
                        break;
                    case "StackItemStalker":
                        newObject = node.Deserialize<StackItemStalker>();
                        break;
                    case "BatteryItemStalker":
                        newObject = node.Deserialize<BatteryItemStalker>();
                        break;
                    case "AmmoItemStalker":
                        newObject = node.Deserialize<AmmoItemStalker>();
                        break;
                    case "SolutionItemStalker":
                        newObject = node.Deserialize<SolutionItemStalker>();
                        break;
                    case "AmmoContainerStalker":
                        // Manual parsing required for backward compatibility with existing database entries.
                        // Old format serialized EntProtoIds as [{"Id":"..."}] (EntProtoId objects).
                        // New format serializes as ["..."] (plain strings).
                        var protoName = node["PrototypeName"]?.GetValue<string>() ?? "";
                        var ammoProtoName = node["AmmoPrototypeName"]?.GetValue<string>();
                        var ammoCount = node["AmmoCount"]?.GetValue<int>() ?? 0;
                        var countVending = node["CountVendingMachine"]?.GetValue<uint>() ?? 1;

                        var entProtoIds = new List<string>();
                        var entProtoIdsNode = node["EntProtoIds"]?.AsArray();
                        if (entProtoIdsNode != null)
                        {
                            foreach (var item in entProtoIdsNode)
                            {
                                if (item == null)
                                    continue;

                                if (item is JsonObject obj && obj["Id"] != null)
                                    entProtoIds.Add(obj["Id"]!.GetValue<string>());
                                else
                                    entProtoIds.Add(item.GetValue<string>());
                            }
                        }

                        newObject = new AmmoContainerStalker(protoName, ammoProtoName, entProtoIds, ammoCount, countVending);
                        break;
                    case "PaperItemStalker":
                        newObject = node.Deserialize<PaperItemStalker>();
                        break;
                }

                if (newObject != null)
                    playerInventory.AllItems.Add(newObject);
            }
            catch (Exception e)
            {
                Logger.GetSawmill("stalker.storage").Error($"Failed to deserialize stash item entry: {e.Message}");
            }
        }
        return playerInventory;
    }

    //Получить количество незаспавненых снарядов/патронов из ентити (например из магазина АК47), возвращает количество и название снарядов/патронов
    public (int Count, string Name) GetAmmoUnSpawnedCount(EntityUid inputItemUid)
    {
        var returnProtoName = string.Empty;
        var returnAmmoUnSpawnedCount = 0;

        if (!TryComp(inputItemUid, out BallisticAmmoProviderComponent? ammoProvider))
            return (returnAmmoUnSpawnedCount, returnProtoName);

        returnAmmoUnSpawnedCount = ammoProvider.UnspawnedCount;

        if (ammoProvider.Proto != null)
            returnProtoName = ammoProvider.Proto;

        return (returnAmmoUnSpawnedCount, returnProtoName);
    }
}
