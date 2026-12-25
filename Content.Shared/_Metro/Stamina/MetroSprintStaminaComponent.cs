using Robust.Shared.GameStates;

namespace Content.Shared._Metro.Stamina;

/// <summary>
/// Drains stamina while sprinting and forces the entity to walk once exhausted
/// until stamina recovers below <see cref="ReviveStaminaLevel"/>.
/// Ported from ztalkerchechnya14 StaminaActiveComponent.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class MetroSprintStaminaComponent : Component
{
    /// <summary>
    /// Stamina damage level at which sprinting is disabled and the entity slows to walking speed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SlowThreshold = 180f;

    /// <summary>
    /// Stamina damage level below which the entity can sprint again.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float ReviveStaminaLevel = 80f;

    /// <summary>
    /// Stamina damage applied per second while sprinting (ztalkerchechnya14: 0.2 per tick at 30 TPS = 6.0/s).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float RunStaminaDamagePerSecond = 6f;

    /// <summary>
    /// Computed sprint speed multiplier that reduces sprint speed down to walk speed.
    /// </summary>
    [AutoNetworkedField]
    public float SprintModifier = 0.5f;

    /// <summary>
    /// Whether the entity is currently winded and forced to walk.
    /// </summary>
    [AutoNetworkedField]
    public bool Slowed;

    /// <summary>
    /// Server-only timestamp used to throttle stamina dirty replication.
    /// </summary>
    public TimeSpan NextDirtyTime = TimeSpan.Zero;
}
