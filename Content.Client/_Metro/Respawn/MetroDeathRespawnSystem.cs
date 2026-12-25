using Content.Shared._Metro.Respawn;
using Content.Shared.Mobs.Systems;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Input;
using Robust.Shared.Player;

namespace Content.Client._Metro.Respawn;

public sealed partial class MetroDeathRespawnSystem : EntitySystem
{
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    private MetroDeathRespawnWindow? _window;
    private bool _canRespawn;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<MetroDeathRespawnPromptEvent>(OnDeathPrompt);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);
        _inputManager.KeyBindStateChanged += OnKeyBindStateChanged;
    }

    private void OnDeathPrompt(MetroDeathRespawnPromptEvent ev)
    {
        _canRespawn = true;
        OpenWindow();
    }

    private void OnKeyBindStateChanged(ViewportBoundKeyEventArgs args)
    {
        if (!_canRespawn || _window != null)
            return;

        if (args.KeyEventArgs.State != BoundKeyState.Down)
            return;

        var func = args.KeyEventArgs.Function;
        if (func != EngineKeyFunctions.MoveUp &&
            func != EngineKeyFunctions.MoveDown &&
            func != EngineKeyFunctions.MoveLeft &&
            func != EngineKeyFunctions.MoveRight)
        {
            return;
        }

        if (_playerManager.LocalEntity is not { } local || !_mobState.IsDead(local))
            return;

        OpenWindow();
    }

    private void OpenWindow()
    {
        CloseWindow();

        _window = new MetroDeathRespawnWindow();
        _window.OnRespawnPressed += () =>
        {
            _canRespawn = false;
            RaiseNetworkEvent(new MetroDeathRespawnChoiceEvent());
            CloseWindow();
        };
        _window.OnStayDeadPressed += CloseWindow;
        _window.OnClose += () => _window = null;

        _window.OpenCentered();
    }

    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        CloseWindow();
    }

    private void CloseWindow()
    {
        var window = _window;
        if (window == null)
            return;

        _window = null;
        window.Dispose();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _inputManager.KeyBindStateChanged -= OnKeyBindStateChanged;
        CloseWindow();
    }
}
