using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Shared.GameTicking;
using Robust.Shared.Timing;

namespace Content.Server._Stalker.Teleports;

public sealed class RequestClearArenaGridsEvent : EntityEventArgs;

/// <summary>
/// Periodically cleans up empty personal stash maps every 15 minutes.
/// Players can re-enter their stash portal afterwards to recreate the map with their saved items.
/// </summary>
public sealed partial class StalkerStashCleanupSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private GameTicker _gameTicker = default!;

    private const int CleanupIntervalMinutes = 15;
    private TimeSpan _nextCleanup = TimeSpan.Zero;
    private bool _warningIssued;

    public override void Initialize()
    {
        base.Initialize();
        ResetTimer();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        ResetTimer();
    }

    private void ResetTimer()
    {
        _warningIssued = false;
        _nextCleanup = _timing.CurTime + TimeSpan.FromMinutes(CleanupIntervalMinutes);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_gameTicker.RunLevel != GameRunLevel.InRound)
            return;

        if (!_warningIssued && _timing.CurTime >= _nextCleanup - TimeSpan.FromSeconds(30))
        {
            var secondsLeft = Math.Max(0, Math.Round((_nextCleanup - _timing.CurTime).TotalSeconds));
            _chat.DispatchServerAnnouncement($"Очистка пустых схронов произойдет через {secondsLeft} секунд!");
            _warningIssued = true;
        }

        if (_timing.CurTime < _nextCleanup)
            return;

        _chat.DispatchServerAnnouncement("Произошла очистка пустых схронов!");
        RaiseLocalEvent(new RequestClearArenaGridsEvent());

        ResetTimer();
    }
}
