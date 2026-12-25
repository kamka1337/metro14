using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._Metro.Weapons;

public sealed partial class MetroAmmoStackSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroAmmoStackComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<MetroAmmoStackComponent, MetroAmmoStackFillDoAfterEvent>(OnFillDoAfter);
    }

    private void OnAfterInteract(Entity<MetroAmmoStackComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled ||
            !args.CanReach ||
            args.Target is not { } target ||
            args.Used == target ||
            Deleted(target))
        {
            return;
        }

        if (!TryComp<BallisticAmmoProviderComponent>(target, out var targetAmmo) ||
            targetAmmo.Whitelist == null)
        {
            return;
        }

        if (TryStartFill(ent, target, targetAmmo, args.User))
            args.Handled = true;
    }

    private bool TryStartFill(
        Entity<MetroAmmoStackComponent> ent,
        EntityUid target,
        BallisticAmmoProviderComponent targetAmmo,
        EntityUid user)
    {
        if (targetAmmo.Whitelist == null || _whitelist.IsWhitelistFail(targetAmmo.Whitelist, ent.Owner))
            return false;

        if (targetAmmo.Entities.Count + targetAmmo.UnspawnedCount >= targetAmmo.Capacity)
        {
            _popup.PopupClient(
                Loc.GetString("gun-ballistic-transfer-target-full", ("entity", target)),
                target,
                user);
            return true;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            user,
            ent.Comp.FillDelay,
            new MetroAmmoStackFillDoAfterEvent(),
            used: ent.Owner,
            target: target,
            eventTarget: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = false,
            NeedHand = true,
            CancelDuplicate = true,
        });

        return true;
    }

    private void OnFillDoAfter(Entity<MetroAmmoStackComponent> ent, ref MetroAmmoStackFillDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (_net.IsClient)
            return;

        if (args.Target is not { } target ||
            Deleted(target) ||
            !TryComp<BallisticAmmoProviderComponent>(target, out var targetAmmo) ||
            targetAmmo.Whitelist == null ||
            _whitelist.IsWhitelistFail(targetAmmo.Whitelist, ent.Owner) ||
            !TryComp<StackComponent>(ent.Owner, out var stack))
        {
            return;
        }

        if (targetAmmo.Entities.Count + targetAmmo.UnspawnedCount >= targetAmmo.Capacity)
        {
            _popup.PopupEntity(
                Loc.GetString("gun-ballistic-transfer-target-full", ("entity", target)),
                target,
                args.User);
            return;
        }

        if (stack.Count <= 0)
            return;

        var coords = Transform(target).Coordinates;
        var cartridge = SpawnAtPosition(ent.Comp.CartridgeProto, coords);

        if (!_gun.CanInsertBallistic((target, targetAmmo), cartridge))
        {
            QueueDel(cartridge);
            return;
        }

        if (!_gun.TryBallisticInsert((target, targetAmmo), cartridge, args.User, suppressInsertionSound: true))
        {
            QueueDel(cartridge);
            return;
        }

        _stack.TryUse((ent.Owner, stack), 1);

        _audio.PlayPvs(targetAmmo.SoundInsert, target);

        if (!Deleted(ent.Owner) &&
            stack.Count > 0 &&
            targetAmmo.Entities.Count + targetAmmo.UnspawnedCount < targetAmmo.Capacity)
        {
            args.Repeat = true;
        }
    }
}
