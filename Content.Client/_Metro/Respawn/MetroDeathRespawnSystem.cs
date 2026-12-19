using Content.Shared._Metro.Respawn;
using Robust.Shared.Player;

namespace Content.Client._Metro.Respawn;

public sealed class MetroDeathRespawnSystem : EntitySystem
{
    private MetroDeathRespawnWindow? _window;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<MetroDeathRespawnPromptEvent>(OnDeathPrompt);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);
    }

    private void OnDeathPrompt(MetroDeathRespawnPromptEvent ev)
    {
        CloseWindow();

        _window = new MetroDeathRespawnWindow();
        _window.OnRespawnPressed += () =>
        {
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
        CloseWindow();
    }
}
