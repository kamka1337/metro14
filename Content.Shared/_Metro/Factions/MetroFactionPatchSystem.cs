using Content.Shared._Stalker.Bands;
using Content.Shared.Access.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Shared._Metro.Factions;

public sealed partial class MetroFactionPatchSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroFactionPatchComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<MetroFactionPatchComponent, MetroPatchApplyDoAfterEvent>(OnApplyDoAfter);
        SubscribeLocalEvent<MetroAppliedPatchComponent, GetVerbsEvent<InteractionVerb>>(OnGetRemoveVerbs);
        SubscribeLocalEvent<MetroAppliedPatchComponent, MetroPatchRemoveDoAfterEvent>(OnRemoveDoAfter);
    }

    private void OnAfterInteract(Entity<MetroFactionPatchComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (target == args.User)
            return;

        if (!IsFactionCommand(args.User, ent.Comp.RequiredUserAccess))
        {
            _popup.PopupEntity("Прикрепить эту нашивку может только офицер или лидер фракции.", args.User, args.User);
            args.Handled = true;
            return;
        }

        if (!CanReceivePatch(target, ent.Comp, out var errorMsg))
        {
            _popup.PopupEntity(errorMsg, target, args.User);
            args.Handled = true;
            return;
        }

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            args.User,
            ent.Comp.ApplyDelay,
            new MetroPatchApplyDoAfterEvent(),
            ent.Owner,
            target: target,
            used: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            CancelDuplicate = true,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
        {
            _popup.PopupEntity($"Вы начинаете крепить нашивку {ent.Comp.BandName}...", target, args.User);
            args.Handled = true;
        }
    }

    private void OnApplyDoAfter(Entity<MetroFactionPatchComponent> ent, ref MetroPatchApplyDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (!IsFactionCommand(args.User, ent.Comp.RequiredUserAccess))
            return;

        if (!CanReceivePatch(target, ent.Comp, out var errorMsg))
        {
            _popup.PopupEntity(errorMsg, target, args.User);
            return;
        }

        if (!_net.IsServer)
            return;

        var bands = EnsureComp<BandsComponent>(target);
        bands.BandStatusIcon = ent.Comp.BandStatusIcon;
        bands.BandName = ent.Comp.BandName;
        bands.CanSee = true;
        Dirty(target, bands);

        var applied = EnsureComp<MetroAppliedPatchComponent>(target);
        applied.FactionAccess = ent.Comp.RequiredUserAccess;
        applied.BandName = ent.Comp.BandName;
        Dirty(target, applied);

        _popup.PopupEntity($"Вы прикрепили нашивку {ent.Comp.BandName}.", target, args.User);
        _popup.PopupEntity($"Вам прикрепили нашивку {ent.Comp.BandName}.", target, target);

        QueueDel(ent.Owner);
    }

    private void OnGetRemoveVerbs(Entity<MetroAppliedPatchComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Target == args.User)
            return;

        if (!IsFactionCommand(args.User, ent.Comp.FactionAccess))
            return;

        var user = args.User;
        var verb = new InteractionVerb
        {
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/delete.svg.192dpi.png")),
            Text = $"Снять нашивку {ent.Comp.BandName}",
            Act = () => StartRemoveDoAfter(ent, user),
        };
        args.Verbs.Add(verb);
    }

    private void StartRemoveDoAfter(Entity<MetroAppliedPatchComponent> ent, EntityUid user)
    {
        if (!IsFactionCommand(user, ent.Comp.FactionAccess))
            return;

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            user,
            TimeSpan.FromSeconds(5),
            new MetroPatchRemoveDoAfterEvent(),
            ent.Owner,
            target: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            CancelDuplicate = true,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
            _popup.PopupEntity($"Вы начинаете снимать нашивку {ent.Comp.BandName}...", ent.Owner, user);
    }

    private void OnRemoveDoAfter(Entity<MetroAppliedPatchComponent> ent, ref MetroPatchRemoveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (!IsFactionCommand(args.User, ent.Comp.FactionAccess))
            return;

        if (!_net.IsServer)
            return;

        var bandName = ent.Comp.BandName;
        RemComp<BandsComponent>(ent.Owner);
        RemComp<MetroAppliedPatchComponent>(ent.Owner);

        _popup.PopupEntity($"Вы сняли нашивку {bandName}.", ent.Owner, args.User);
        _popup.PopupEntity($"С вас сняли нашивку {bandName}.", ent.Owner, ent.Owner);
    }

    private bool IsFactionCommand(EntityUid user, string requiredFaction)
    {
        return TryComp<MetroFactionCommandComponent>(user, out var cmd) &&
               cmd.FactionAccess == requiredFaction;
    }

    private bool CanReceivePatch(EntityUid target, MetroFactionPatchComponent comp, out string errorMsg)
    {
        if (!TryComp<AccessComponent>(target, out var targetAccess))
        {
            errorMsg = "На эту цель нельзя прикрепить нашивку.";
            return false;
        }

        var isAllowedTarget = false;
        foreach (var allowed in comp.AllowedTargetAccess)
        {
            if (targetAccess.Tags.Contains(allowed))
            {
                isAllowedTarget = true;
                break;
            }
        }

        if (!isAllowedTarget ||
            targetAccess.Tags.Contains("MetroMetromacht") ||
            targetAccess.Tags.Contains("MetroRedLine"))
        {
            errorMsg = "Нашивку можно крепить только сталкерам и бандитам.";
            return false;
        }

        if (TryComp<BandsComponent>(target, out var existingBands) &&
            !string.IsNullOrWhiteSpace(existingBands.BandStatusIcon))
        {
            errorMsg = "У цели уже есть нашивка фракции.";
            return false;
        }

        errorMsg = string.Empty;
        return true;
    }
}
