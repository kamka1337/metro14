using Content.Shared.Stacks;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Stalker.Shop;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class STShopComponent : Component
{
    [DataField, AutoNetworkedField]
    public string ShopName = "Торговец";

    [DataField(required: true), AutoNetworkedField]
    public ProtoId<STShopPresetPrototype> Preset;

    [DataField, AutoNetworkedField]
    public ProtoId<StackPrototype> CurrencyStackType = "MetroMilitary545";

    [DataField, AutoNetworkedField]
    public EntProtoId CurrencyEntity = "STCartridge545Military";

    [DataField, AutoNetworkedField]
    public string CurrencyName = "арм. патр.";
}

[Serializable, NetSerializable]
public enum STShopUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class STShopRequestStateMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class STShopPlayerStateMessage : BoundUserInterfaceMessage
{
    public readonly int PlayerCurrency;
    public readonly Dictionary<EntProtoId, int> PlayerSellableCounts;

    public STShopPlayerStateMessage(int playerCurrency, Dictionary<EntProtoId, int> playerSellableCounts)
    {
        PlayerCurrency = playerCurrency;
        PlayerSellableCounts = playerSellableCounts;
    }
}

[Serializable, NetSerializable]
public sealed class STShopBuyMessage : BoundUserInterfaceMessage
{
    public readonly EntProtoId ProductEntity;

    public STShopBuyMessage(EntProtoId productEntity)
    {
        ProductEntity = productEntity;
    }
}

[Serializable, NetSerializable]
public sealed class STShopSellMessage : BoundUserInterfaceMessage
{
    public readonly EntProtoId ProductEntity;

    public STShopSellMessage(EntProtoId productEntity)
    {
        ProductEntity = productEntity;
    }
}
