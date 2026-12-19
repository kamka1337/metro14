using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared._Stalker.Shop;
using Content.Shared.Body;
using Content.Shared.Clothing.Components;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Stalker.Shop;

public sealed partial class STShopSystem : EntitySystem
{
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly HashSet<EntityUid> _soldThisTick = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _soldThisTick.Clear();
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<STShopComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<STShopComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<STShopComponent, STShopRequestStateMessage>(OnRequestState);
        SubscribeLocalEvent<STShopComponent, STShopBuyMessage>(OnBuy);
        SubscribeLocalEvent<STShopComponent, STShopSellMessage>(OnSell);
    }

    private void OnActivate(Entity<STShopComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        if (!_ui.TryOpenUi(ent.Owner, STShopUiKey.Key, args.User))
            return;

        args.Handled = true;
        SendPlayerState(ent, args.User);
    }

    private void OnInteractUsing(Entity<STShopComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || TerminatingOrDeleted(args.Used) || _soldThisTick.Contains(args.Used))
            return;

        if (!IsSellableCandidate(args.Used))
            return;

        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        var protoId = MetaData(args.Used).EntityPrototype?.ID;
        if (protoId == null)
            return;

        STShopBuybackData? buyback = null;
        foreach (var entry in preset.Buyback)
        {
            if (entry.ProductEntity == protoId)
            {
                buyback = entry;
                break;
            }
        }

        if (buyback == null || buyback.Price <= 0)
            return;

        args.Handled = true;
        if (TryComp<StackComponent>(args.Used, out var usedStack) && usedStack.Count > 1)
        {
            _stack.SetCount((args.Used, usedStack), usedStack.Count - 1);
        }
        else
        {
            _soldThisTick.Add(args.Used);
            QueueDel(args.Used);
        }

        GiveCurrency(ent, args.User, buyback.Price);
        _popup.PopupEntity($"Продано за {buyback.Price} {ent.Comp.CurrencyName}", ent.Owner, args.User);

        if (_ui.IsUiOpen(ent.Owner, STShopUiKey.Key, args.User))
            SendPlayerState(ent, args.User);
    }

    private void OnRequestState(Entity<STShopComponent> ent, ref STShopRequestStateMessage args)
    {
        SendPlayerState(ent, args.Actor);
    }

    private void OnBuy(Entity<STShopComponent> ent, ref STShopBuyMessage args)
    {
        var user = args.Actor;
        if (TerminatingOrDeleted(user) || !_interaction.InRangeUnobstructed(user, ent.Owner))
            return;

        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        STShopListingData? listing = null;
        foreach (var item in preset.Listings)
        {
            if (item.ProductEntity == args.ProductEntity)
            {
                listing = item;
                break;
            }
        }

        if (listing == null || listing.Price < 0 || !_proto.HasIndex<EntityPrototype>(listing.ProductEntity))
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

    private void OnSell(Entity<STShopComponent> ent, ref STShopSellMessage args)
    {
        var user = args.Actor;
        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
            return;

        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        STShopBuybackData? buyback = null;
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
            if (TerminatingOrDeleted(item) || _soldThisTick.Contains(item) || !IsSellableCandidate(item))
                continue;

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

        if (TryComp<StackComponent>(found.Value, out var foundStack) && foundStack.Count > 1)
        {
            _stack.SetCount((found.Value, foundStack), foundStack.Count - 1);
        }
        else
        {
            _soldThisTick.Add(found.Value);
            QueueDel(found.Value);
        }
        GiveCurrency(ent, user, buyback.Price);
        _popup.PopupEntity($"Продано за {buyback.Price} {ent.Comp.CurrencyName}", ent.Owner, user);
        SendPlayerState(ent, user);
    }

    private void SendPlayerState(Entity<STShopComponent> ent, EntityUid player)
    {
        if (!_proto.TryIndex(ent.Comp.Preset, out var preset))
            return;

        var items = CollectPlayerItems(player);
        long currency = 0;
        var sellableSet = new HashSet<string>();
        var sellCounts = new Dictionary<EntProtoId, int>();

        foreach (var b in preset.Buyback)
        {
            if (b.Price > 0)
                sellableSet.Add(b.ProductEntity);
        }

        foreach (var item in items)
        {
            if (TerminatingOrDeleted(item) || _soldThisTick.Contains(item))
                continue;

            if (TryComp<StackComponent>(item, out var stack) && stack.StackTypeId == ent.Comp.CurrencyStackType && stack.Count > 0)
                currency += stack.Count;

            if (!IsSellableCandidate(item))
                continue;

            var protoId = MetaData(item).EntityPrototype?.ID;
            if (protoId != null && sellableSet.Contains(protoId))
            {
                var entProto = new EntProtoId(protoId);
                var itemCount = TryComp<StackComponent>(item, out var itemStack) ? Math.Max(0, itemStack.Count) : 1;
                var totalCount = (long)sellCounts.GetValueOrDefault(entProto) + itemCount;
                sellCounts[entProto] = (int)Math.Min(int.MaxValue, totalCount);
            }
        }

        _ui.ServerSendUiMessage(ent.Owner, STShopUiKey.Key, new STShopPlayerStateMessage((int)Math.Min(int.MaxValue, currency), sellCounts), player);
    }

    private bool TrySpendCurrency(Entity<STShopComponent> ent, EntityUid player, int amount)
    {
        if (amount == 0)
            return true;

        if (amount < 0)
            return false;

        var items = CollectPlayerItems(player);
        var stacks = new List<(EntityUid Uid, StackComponent Stack)>();
        long total = 0;

        foreach (var item in items)
        {
            if (TerminatingOrDeleted(item))
                continue;

            if (TryComp<StackComponent>(item, out var stack) && stack.StackTypeId == ent.Comp.CurrencyStackType && stack.Count > 0)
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

    private void GiveCurrency(Entity<STShopComponent> ent, EntityUid player, int amount)
    {
        if (amount <= 0)
            return;

        var remaining = amount;
        var maxCount = _proto.Index(ent.Comp.CurrencyStackType).MaxCount ?? 100;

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

    private bool IsSellableCandidate(EntityUid item)
    {
        if (HasComp<UnremoveableComponent>(item) ||
            HasComp<SelfUnremovableClothingComponent>(item) ||
            HasComp<OrganComponent>(item) ||
            HasComp<SubdermalImplantComponent>(item) ||
            HasComp<MindContainerComponent>(item))
        {
            return false;
        }

        // Prevent silently destroying items stored inside a sold container.
        if (HasComp<StorageComponent>(item) && TryComp<ContainerManagerComponent>(item, out var containerMan))
        {
            foreach (var container in containerMan.Containers.Values)
            {
                if (container.ContainedEntities.Count > 0)
                    return false;
            }
        }

        return true;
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
                    if (TerminatingOrDeleted(item))
                        continue;

                    result.Add(item);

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
