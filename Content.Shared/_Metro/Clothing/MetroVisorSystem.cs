using Content.Shared.Actions;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._Metro.Clothing;

public sealed partial class MetroVisorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroVisorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<MetroVisorComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<MetroVisorComponent, MetroToggleVisorEvent>(OnToggleAction);
        SubscribeLocalEvent<MetroVisorComponent, GetVerbsEvent<EquipmentVerb>>(OnGetVerbs);
    }

    private void OnStartup(Entity<MetroVisorComponent> ent, ref ComponentStartup args)
    {
        ApplyVisorState(ent, ent.Comp.IsUp, popupUser: null);
    }

    private void OnGetActions(Entity<MetroVisorComponent> ent, ref GetItemActionsEvent args)
    {
        if (!_inventory.InSlotWithFlags(ent.Owner, SlotFlags.HEAD))
            return;

        args.AddAction(ref ent.Comp.ToggleActionEntity, ent.Comp.ToggleAction);
        Dirty(ent);
    }

    private void OnToggleAction(Entity<MetroVisorComponent> ent, ref MetroToggleVisorEvent args)
    {
        if (args.Handled || !_inventory.InSlotWithFlags(ent.Owner, SlotFlags.HEAD))
            return;

        if (_mobState.IsIncapacitated(args.Performer))
            return;

        ApplyVisorState(ent, !ent.Comp.IsUp, args.Performer);
        args.Handled = true;
    }

    private void OnGetVerbs(Entity<MetroVisorComponent> ent, ref GetVerbsEvent<EquipmentVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands is null)
            return;

        if (_mobState.IsIncapacitated(args.User))
            return;

        var user = args.User;
        var verb = new EquipmentVerb
        {
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/dot.svg.192dpi.png")),
            Text = ent.Comp.IsUp ? "Опустить забрало" : "Поднять забрало",
            Message = ent.Comp.IsUp ? "Опустить защитное забрало шлема" : "Поднять защитное забрало шлема",
            Act = () => ApplyVisorState(ent, !ent.Comp.IsUp, user),
            TextStyleClass = "InteractionVerb",
        };

        args.Verbs.Add(verb);
    }

    private void ApplyVisorState(Entity<MetroVisorComponent> ent, bool isUp, EntityUid? popupUser)
    {
        if (_timing.ApplyingState)
            return;

        if (popupUser is { } user && _mobState.IsIncapacitated(user))
            return;

        ent.Comp.IsUp = isUp;
        Dirty(ent);

        _clothing.SetEquippedPrefix(ent.Owner, isUp ? ent.Comp.UpPrefix : null);
        _appearance.SetData(ent.Owner, MetroVisorVisuals.IsUp, isUp);

        if (TryComp<IdentityBlockerComponent>(ent.Owner, out var blocker))
        {
            blocker.Enabled = !isUp;
            Dirty(ent.Owner, blocker);
        }

        if (ent.Comp.ToggleActionEntity is { } action)
            _actions.SetToggled(action, isUp);

        if (_inventory.InSlotWithFlags(ent.Owner, SlotFlags.HEAD))
        {
            var wearer = Transform(ent.Owner).ParentUid;
            if (wearer.IsValid())
                _identity.QueueIdentityUpdate(wearer);
        }

        if (popupUser != null)
        {
            var msg = isUp ? "Вы подняли забрало." : "Вы опустили забрало.";
            _popup.PopupEntity(msg, popupUser.Value, popupUser.Value);
        }
    }
}
