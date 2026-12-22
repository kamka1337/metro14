using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Clothing;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroVisorComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool IsUp;

    [DataField]
    public string UpPrefix = "up";

    [DataField]
    public EntProtoId ToggleAction = "ActionMetroToggleVisor";

    [DataField, AutoNetworkedField]
    public EntityUid? ToggleActionEntity;
}

public sealed partial class MetroToggleVisorEvent : InstantActionEvent
{
}

[Serializable, NetSerializable]
public enum MetroVisorVisuals : byte
{
    IsUp,
}
