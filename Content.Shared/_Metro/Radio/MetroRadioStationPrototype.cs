using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Metro.Radio;

[Prototype]
public sealed partial class MetroRadioStationPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [DataField(required: true)]
    public string Name { get; private set; } = string.Empty;

    [DataField(required: true)]
    public ResPath Icon { get; private set; } = default!;

    [DataField]
    public List<MetroRadioTrack> Tracks { get; private set; } = new();
}

[DataDefinition]
public sealed partial class MetroRadioTrack
{
    [DataField(required: true)]
    public string Name { get; private set; } = string.Empty;

    [DataField(required: true)]
    public ResPath Sound { get; private set; } = default!;

    [DataField(required: true)]
    public ResPath Cover { get; private set; } = default!;
}
