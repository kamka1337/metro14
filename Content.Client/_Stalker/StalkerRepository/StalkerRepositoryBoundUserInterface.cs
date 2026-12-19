using Content.Shared._Stalker.StalkerRepository;
using JetBrains.Annotations;

namespace Content.Client._Stalker.StalkerRepository;

/// <summary>
/// Stalker repository BUI to handle events raising and send data to server.
/// </summary>
[UsedImplicitly]
public sealed class StalkerRepositoryBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private StalkerRepositoryMenu? _menu;
    private bool _disposed;

    public StalkerRepositoryBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _menu = new StalkerRepositoryMenu();
        _menu.OpenCentered();

        _menu.OnClose += Close;

        _menu.RepositoryButtonPutPressed += (item, count) =>
        {
            if (count > 0)
                SendMessage(new RepositoryInjectFromUserMessage(item.Identifier, count));
        };
        _menu.RepositoryButtonGetPressed += (item, count) =>
        {
            if (count > 0)
                SendMessage(new RepositoryEjectMessage(item.Identifier, count));
        };
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_disposed)
            return;

        if (_menu == null || _menu.Disposed)
        {
            _menu = new StalkerRepositoryMenu();
            _menu.OnClose += Close;
            _menu.RepositoryButtonPutPressed += (item, count) =>
            {
                if (count > 0)
                    SendMessage(new RepositoryInjectFromUserMessage(item.Identifier, count));
            };
            _menu.RepositoryButtonGetPressed += (item, count) =>
            {
                if (count > 0)
                    SendMessage(new RepositoryEjectMessage(item.Identifier, count));
            };
        }

        if (!_menu.IsOpen)
        {
            _menu.OpenCentered();
        }

        switch (state)
        {
            case RepositoryUpdateState msg:
                _menu.UpdateAll(msg.Items, msg.UserItems, msg.MaxWeight);
                break;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
            return;

        _disposed = true;
        if (_menu != null)
        {
            _menu.OnClose -= Close;
            _menu.Close();
            _menu.Dispose();
            _menu = null;
        }
    }
}

