using Content.Shared._Stalker.Shop;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._Stalker.Shop;

[UsedImplicitly]
public sealed class STShopBoundUserInterface : BoundUserInterface
{
    private STShopWindow? _window;
    private int _lastCurrency;
    private Dictionary<EntProtoId, int> _lastSellables = new();

    public STShopBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<STShopWindow>();
        _window.OnBuyPressed += product => SendMessage(new STShopBuyMessage(product));
        _window.OnSellPressed += product => SendMessage(new STShopSellMessage(product));

        if (EntMan.TryGetComponent<STShopComponent>(Owner, out var shop))
            _window.UpdateData(shop, _lastCurrency, _lastSellables);

        SendMessage(new STShopRequestStateMessage());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is not STShopPlayerStateMessage state)
            return;

        _lastCurrency = state.PlayerCurrency;
        _lastSellables = state.PlayerSellableCounts;

        if (_window != null && EntMan.TryGetComponent<STShopComponent>(Owner, out var shop))
            _window.UpdateData(shop, _lastCurrency, _lastSellables);
    }
}
