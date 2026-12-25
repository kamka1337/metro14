using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Tools;

[RegisterComponent, NetworkedComponent]
public sealed partial class MetroSandbagBagComponent : Component
{
    [DataField]
    public EntProtoId ResultProto = "sandbag";

    [DataField]
    public TimeSpan FillDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier? FillSound = new SoundPathSpecifier("/Audio/Effects/picaxe2.ogg");
}

[RegisterComponent, NetworkedComponent]
public sealed partial class MetroSapperShovelComponent : Component
{
}

[Serializable, NetSerializable]
public sealed partial class MetroSandbagFillDoAfterEvent : SimpleDoAfterEvent
{
}
