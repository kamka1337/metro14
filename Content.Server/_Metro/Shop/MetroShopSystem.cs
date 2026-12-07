using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared._Metro.Shop;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Metro.Shop;

public sealed partial class MetroShopSystem : EntitySystem
{
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroShopComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<MetroShopComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MetroShopComponent, MetroShopRequestStateMessage>(OnRequestState);
        SubscribeLocalEvent<MetroShopComponent, MetroShopBuyMessage>(OnBuy);
        SubscribeLocalEvent<MetroShopComponent, MetroShopSellMessage>(OnSell);
    }

    private void OnActivate(Entity<MetroShopComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        if (!_ui.TryOpenUi(ent.Owner, MetroShopUiKey.Key, args.User))
            return;

        args.Handled = true;
        SendPlayerState(ent, args.User);
    }

    private void OnInteractUsing(Entity<MetroShopComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        var protoId = MetaData(args.Used).EntityPrototype?.ID;
        if (protoId == null)
            return;

        MetroShopBuybackData? buyback = null;
        foreach (var entry in preset.Buyback)
        {
            if (entry.ProductEntity == protoId)
            {
                buyback = entry;
                break;
            }
        }

        if (buyback == null)
            return;

        args.Handled = true;
        QueueDel(args.Used);
        GiveCurrency(ent, args.User, buyback.Price);
        _popup.PopupEntity($"Продано за {buyback.Price} {ent.Comp.CurrencyName}", ent.Owner, args.User);

        if (_ui.IsUiOpen(ent.Owner, MetroShopUiKey.Key, args.User))
            SendPlayerState(ent, args.User);
    }

    private void OnRequestState(Entity<MetroShopComponent> ent, ref MetroShopRequestStateMessage args)
    {
        SendPlayerState(ent, args.Actor);
    }

    private void OnBuy(Entity<MetroShopComponent> ent, ref MetroShopBuyMessage args)
    {
        var user = args.Actor;
        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
            return;

        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        MetroShopListingData? listing = null;
        foreach (var item in preset.Listings)
        {
            if (item.ProductEntity == args.ProductEntity)
            {
                listing = item;
                break;
            }
        }

        if (listing == null || listing.Price < 0)
            return;

        if (!TrySpendCurrency(ent, user, listing.Price))
        {
            _popup.PopupEntity($"Недостаточно: нужно {listing.Price} {ent.Comp.CurrencyName}", ent.Owner, user);
            SendPlayerState(ent, user);
            return;
        }

        var spawned = Spawn(listing.ProductEntity, Transform(user).Coordinates);
        _hands.PickupOrDrop(user, spawned);
        SendPlayerState(ent, user);
    }

    private void OnSell(Entity<MetroShopComponent> ent, ref MetroShopSellMessage args)
    {
        var user = args.Actor;
        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
            return;

        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        MetroShopBuybackData? buyback = null;
        foreach (var entry in preset.Buyback)
        {
            if (entry.ProductEntity == args.ProductEntity)
            {
                buyback = entry;
                break;
            }
        }

        if (buyback == null || buyback.Price <= 0)
            return;

        var items = CollectPlayerItems(user);
        EntityUid? found = null;
        foreach (var item in items)
        {
            if (MetaData(item).EntityPrototype?.ID == buyback.ProductEntity.Id)
            {
                found = item;
                break;
            }
        }

        if (found == null)
        {
            SendPlayerState(ent, user);
            return;
        }

        QueueDel(found.Value);
        GiveCurrency(ent, user, buyback.Price);
        _popup.PopupEntity($"Продано за {buyback.Price} {ent.Comp.CurrencyName}", ent.Owner, user);
        SendPlayerState(ent, user);
    }

    private void SendPlayerState(Entity<MetroShopComponent> ent, EntityUid player)
    {
        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        var items = CollectPlayerItems(player);
        var currency = 0;
        var sellableSet = new HashSet<string>();
        var sellCounts = new Dictionary<EntProtoId, int>();

        foreach (var b in preset.Buyback)
        {
            sellableSet.Add(b.ProductEntity);
        }

        foreach (var item in items)
        {
            if (TryComp<StackComponent>(item, out var stack) && stack.StackTypeId == ent.Comp.CurrencyStackType)
                currency += stack.Count;

            var protoId = MetaData(item).EntityPrototype?.ID;
            if (protoId != null && sellableSet.Contains(protoId))
            {
                var entProto = new EntProtoId(protoId);
                sellCounts[entProto] = sellCounts.GetValueOrDefault(entProto) + 1;
            }
        }

        _ui.ServerSendUiMessage(ent.Owner, MetroShopUiKey.Key, new MetroShopPlayerStateMessage(currency, sellCounts), player);
    }

    private bool TrySpendCurrency(Entity<MetroShopComponent> ent, EntityUid player, int amount)
    {
        if (amount == 0)
            return true;

        var items = CollectPlayerItems(player);
        var stacks = new List<(EntityUid Uid, StackComponent Stack)>();
        var total = 0;

        foreach (var item in items)
        {
            if (TryComp<StackComponent>(item, out var stack) && stack.StackTypeId == ent.Comp.CurrencyStackType)
            {
                total += stack.Count;
                stacks.Add((item, stack));
            }
        }

        if (total < amount)
            return false;

        var remaining = amount;
        foreach (var (uid, stack) in stacks)
        {
            if (remaining <= 0)
                break;

            var take = Math.Min(remaining, stack.Count);
            _stack.SetCount((uid, stack), stack.Count - take);
            remaining -= take;
        }

        return true;
    }

    private void GiveCurrency(Entity<MetroShopComponent> ent, EntityUid player, int amount)
    {
        if (amount <= 0)
            return;

        var remaining = amount;
        var maxCount = _proto.Index(ent.Comp.CurrencyStackType).MaxCount ?? 100;

        // Сначала досыпаем в существующие стаки в инвентаре игрока
        foreach (var item in CollectPlayerItems(player))
        {
            if (remaining <= 0)
                break;

            if (!TryComp<StackComponent>(item, out var stack) || stack.StackTypeId != ent.Comp.CurrencyStackType)
                continue;

            var free = maxCount - stack.Count;
            if (free <= 0)
                continue;

            var add = Math.Min(remaining, free);
            _stack.SetCount((item, stack), stack.Count + add);
            remaining -= add;
        }

        // Остаток спавним новыми стаками и выдаём в руки / на пол
        var coords = Transform(player).Coordinates;
        while (remaining > 0)
        {
            var chunk = Math.Min(remaining, maxCount);
            var spawned = Spawn(ent.Comp.CurrencyEntity, coords);
            if (TryComp<StackComponent>(spawned, out var newStack))
                _stack.SetCount((spawned, newStack), chunk);

            _hands.PickupOrDrop(player, spawned);
            remaining -= chunk;
        }
    }

    private List<EntityUid> CollectPlayerItems(EntityUid player)
    {
        var result = new List<EntityUid>();
        if (!TryComp<ContainerManagerComponent>(player, out var rootContainers))
            return result;

        var queue = new Queue<ContainerManagerComponent>();
        queue.Enqueue(rootContainers);

        while (queue.Count > 0)
        {
            var manager = queue.Dequeue();
            foreach (var container in manager.Containers.Values)
            {
                foreach (var item in container.ContainedEntities)
                {
                    if (Deleted(item))
                        continue;

                    result.Add(item);

                    // Заглядываем внутрь рюкзаков/сумок/карманов, но не вытаскиваем патроны из магазинов и оружия
                    if (HasComp<StorageComponent>(item) &&
                        !HasComp<BallisticAmmoProviderComponent>(item) &&
                        TryComp<ContainerManagerComponent>(item, out var nested))
                    {
                        queue.Enqueue(nested);
                    }
                }
            }
        }

        return result;
    }
}
