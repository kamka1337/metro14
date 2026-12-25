using Content.Shared.Movement.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._Metro.Stamina;

/// <summary>
/// Applies the exhausted sprint slowdown on both client and server so movement prediction matches.
/// </summary>
public sealed partial class MetroSprintStaminaSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroSprintStaminaComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<MetroSprintStaminaComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnHandleState(Entity<MetroSprintStaminaComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnRefreshSpeed(Entity<MetroSprintStaminaComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!ent.Comp.Slowed)
            return;

        args.ModifySpeed(args.WalkSpeedModifier, ent.Comp.SprintModifier);
    }
}
