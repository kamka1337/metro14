using Content.Shared.Access;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Factions;

/// <summary>
/// Granted to faction officers and leaders so only they can apply/remove faction patches.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroFactionCommandComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<AccessLevelPrototype> FactionAccess;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroFactionPatchComponent : Component
{
    /// <summary>
    /// Faction access tag required on the officer/leader applying the patch.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<AccessLevelPrototype> RequiredUserAccess;

    /// <summary>
    /// Allowed access tags on the target (stalker/bandit).
    /// </summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> AllowedTargetAccess = new()
    {
        "MetroStalker",
        "MetroBandit",
    };

    /// <summary>
    /// Status icon ID to display (e.g. fourth / redline).
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public string BandStatusIcon = string.Empty;

    /// <summary>
    /// Faction display name.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public string BandName = string.Empty;

    /// <summary>
    /// Delay to apply the patch.
    /// </summary>
    [DataField]
    public TimeSpan ApplyDelay = TimeSpan.FromSeconds(5);
}

/// <summary>
/// Marker added to entities that received a faction patch so it can be removed
/// by officers/leaders of the same faction.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroAppliedPatchComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<AccessLevelPrototype> FactionAccess;

    [DataField, AutoNetworkedField]
    public string BandName = string.Empty;
}

[Serializable, NetSerializable]
public sealed partial class MetroPatchApplyDoAfterEvent : SimpleDoAfterEvent
{
}

[Serializable, NetSerializable]
public sealed partial class MetroPatchRemoveDoAfterEvent : SimpleDoAfterEvent
{
}
