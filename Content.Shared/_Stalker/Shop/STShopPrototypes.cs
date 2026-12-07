using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Stalker.Shop;

[Prototype("stShopCategory")]
public sealed partial class STShopCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public string Name { get; private set; } = string.Empty;

    [DataField]
    public int Priority { get; private set; }
}

[Prototype("stShopPreset")]
public sealed partial class STShopPresetPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public List<STShopListingData> Listings { get; private set; } = new();

    [DataField]
    public List<STShopBuybackData> Buyback { get; private set; } = new();
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class STShopListingData
{
    [DataField(required: true)]
    public EntProtoId ProductEntity { get; set; }

    [DataField(required: true)]
    public ProtoId<STShopCategoryPrototype> Category { get; set; }

    [DataField(required: true)]
    public int Price { get; set; }

    [DataField]
    public int Priority { get; set; }
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class STShopBuybackData
{
    [DataField(required: true)]
    public EntProtoId ProductEntity { get; set; }

    [DataField(required: true)]
    public int Price { get; set; }
}
