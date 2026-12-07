using Content.Shared.Stacks;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Shop;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroShopComponent : Component
{
    [DataField, AutoNetworkedField]
    public string ShopName = "Торговец";

    [DataField(required: true), AutoNetworkedField]
    public ProtoId<MetroShopPresetPrototype> Preset;

    [DataField, AutoNetworkedField]
    public ProtoId<StackPrototype> CurrencyStackType = "MetroMilitary545";

    [DataField, AutoNetworkedField]
    public EntProtoId CurrencyEntity = "STCartridge545Military";

    [DataField, AutoNetworkedField]
    public string CurrencyName = "арм. патр.";
}

[Serializable, NetSerializable]
public enum MetroShopUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class MetroShopRequestStateMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class MetroShopPlayerStateMessage : BoundUserInterfaceMessage
{
    public readonly int PlayerCurrency;
    public readonly Dictionary<EntProtoId, int> PlayerSellableCounts;

    public MetroShopPlayerStateMessage(int playerCurrency, Dictionary<EntProtoId, int> playerSellableCounts)
    {
        PlayerCurrency = playerCurrency;
        PlayerSellableCounts = playerSellableCounts;
    }
}

[Serializable, NetSerializable]
public sealed class MetroShopBuyMessage : BoundUserInterfaceMessage
{
    public readonly EntProtoId ProductEntity;

    public MetroShopBuyMessage(EntProtoId productEntity)
    {
        ProductEntity = productEntity;
    }
}

[Serializable, NetSerializable]
public sealed class MetroShopSellMessage : BoundUserInterfaceMessage
{
    public readonly EntProtoId ProductEntity;

    public MetroShopSellMessage(EntProtoId productEntity)
    {
        ProductEntity = productEntity;
    }
}
