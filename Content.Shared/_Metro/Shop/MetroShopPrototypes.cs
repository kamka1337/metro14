using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Shop;

[Prototype]
public sealed partial class MetroShopCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public string Name { get; private set; } = string.Empty;

    [DataField]
    public int Priority { get; private set; }
}

[Prototype]
public sealed partial class MetroShopPresetPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public List<MetroShopListingData> Listings { get; private set; } = new();

    [DataField]
    public List<MetroShopBuybackData> Buyback { get; private set; } = new();
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class MetroShopListingData
{
    [DataField(required: true)]
    public EntProtoId ProductEntity { get; set; }

    [DataField(required: true)]
    public ProtoId<MetroShopCategoryPrototype> Category { get; set; }

    [DataField(required: true)]
    public int Price { get; set; }

    [DataField]
    public int Priority { get; set; }
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class MetroShopBuybackData
{
    [DataField(required: true)]
    public EntProtoId ProductEntity { get; set; }

    [DataField(required: true)]
    public int Price { get; set; }
}
