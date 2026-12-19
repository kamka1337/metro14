using Content.Shared._Stalker.Invisibility;
using Content.Shared.Actions;
using Robust.Shared.Network;

namespace Content.Shared._Stalker.Psyonics.Abilities.Stealth;

public sealed partial class STPsyonicsStealthSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedActionsSystem _actions = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<STPsyonicsStealthComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<STPsyonicsStealthComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<STPsyonicsStealthComponent, STPsyonicsStealthActionEvent>(OnAction);
    }

    private void OnStartup(Entity<STPsyonicsStealthComponent> entity, ref ComponentStartup args)
    {
        if (!_net.IsServer)
            return;

        entity.Comp.Action = _actions.AddAction(entity, entity.Comp.ActionId);
        Dirty(entity);
    }

    private void OnShutdown(Entity<STPsyonicsStealthComponent> entity, ref ComponentShutdown args)
    {
        RemCompDeferred<STInvisibleComponent>(entity);

        if (!_net.IsServer || entity.Comp.Action is null)
            return;

        _actions.RemoveAction(entity.Owner, entity.Comp.Action.Value);

        entity.Comp.Action = null;
        Dirty(entity);
    }

    private void OnAction(Entity<STPsyonicsStealthComponent> entity, ref STPsyonicsStealthActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (EnsureComp<STInvisibleComponent>(entity, out var invisibleComponent))
        {
            RemCompDeferred<STInvisibleComponent>(entity);
            return;
        }

        invisibleComponent.Opacity = entity.Comp.Opacity;
        Dirty(entity, invisibleComponent);
    }
}
