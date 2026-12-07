using Content.Shared._Metro.Shop;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._Metro.Shop;

[UsedImplicitly]
public sealed class MetroShopBoundUserInterface : BoundUserInterface
{
    private MetroShopWindow? _window;
    private int _lastCurrency;
    private Dictionary<EntProtoId, int> _lastSellables = new();

    public MetroShopBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MetroShopWindow>();
        _window.OnBuyPressed += product => SendMessage(new MetroShopBuyMessage(product));
        _window.OnSellPressed += product => SendMessage(new MetroShopSellMessage(product));

        if (EntMan.TryGetComponent<MetroShopComponent>(Owner, out var shop))
            _window.UpdateData(shop, _lastCurrency, _lastSellables);

        SendMessage(new MetroShopRequestStateMessage());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is not MetroShopPlayerStateMessage state)
            return;

        _lastCurrency = state.PlayerCurrency;
        _lastSellables = state.PlayerSellableCounts;

        if (_window != null && EntMan.TryGetComponent<MetroShopComponent>(Owner, out var shop))
            _window.UpdateData(shop, _lastCurrency, _lastSellables);
    }
}
