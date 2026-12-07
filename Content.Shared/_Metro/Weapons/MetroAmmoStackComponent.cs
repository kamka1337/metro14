using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Weapons;

/// <summary>
/// Allows a stackable ammo item (e.g. military 5.45x39 currency rounds) to gradually load
/// compatible ballistic magazines/guns via DoAfter instead of instant transfer.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroAmmoStackComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public EntProtoId CartridgeProto;

    [DataField, AutoNetworkedField]
    public float FillDelay = 0.2f;
}

[Serializable, NetSerializable]
public sealed partial class MetroAmmoStackFillDoAfterEvent : SimpleDoAfterEvent;
