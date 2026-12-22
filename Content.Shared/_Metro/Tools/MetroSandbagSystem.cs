using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._Metro.Tools;

public sealed partial class MetroSandbagSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroSandbagBagComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MetroSandbagBagComponent, MetroSandbagFillDoAfterEvent>(OnFillDoAfter);
    }

    private void OnInteractUsing(Entity<MetroSandbagBagComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<MetroSapperShovelComponent>(args.Used))
            return;

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            args.User,
            ent.Comp.FillDelay,
            new MetroSandbagFillDoAfterEvent(),
            ent.Owner,
            target: ent.Owner,
            used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            CancelDuplicate = true,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
        {
            _popup.PopupEntity("Вы начинаете наполнять мешок землёй...", ent.Owner, args.User);
            args.Handled = true;
        }
    }

    private void OnFillDoAfter(Entity<MetroSandbagBagComponent> ent, ref MetroSandbagFillDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (!_net.IsServer)
            return;

        var coords = Transform(ent.Owner).Coordinates;
        SpawnAtPosition(ent.Comp.ResultProto, coords);

        if (ent.Comp.FillSound != null)
            _audio.PlayPvs(ent.Comp.FillSound, coords);

        QueueDel(ent.Owner);
    }
}
