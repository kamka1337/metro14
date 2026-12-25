using Content.Server.GameTicking;
using Content.Shared._Metro.Respawn;
using Content.Shared.Administration;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._Metro.Respawn;

public sealed partial class MetroDeathRespawnSystem : EntitySystem
{
    [Dependency] private ServerGameTicker _gameTicker = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    private readonly HashSet<NetUserId> _pendingPrompts = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        SubscribeNetworkEvent<MetroDeathRespawnChoiceEvent>(OnRespawnChoice);
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _pendingPrompts.Clear();
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
        {
            if (TryComp<ActorComponent>(args.Target, out var revivedActor))
                _pendingPrompts.Remove(revivedActor.PlayerSession.UserId);
            return;
        }

        if (!TryComp<ActorComponent>(args.Target, out var actor))
            return;

        _pendingPrompts.Add(actor.PlayerSession.UserId);
        RaiseNetworkEvent(new MetroDeathRespawnPromptEvent(), actor.PlayerSession);
    }

    private void OnRespawnChoice(MetroDeathRespawnChoiceEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;

        if (!_pendingPrompts.Contains(session.UserId))
            return;

        if (session.AttachedEntity is not { } attached ||
            HasComp<AdminFrozenComponent>(attached) ||
            (!HasComp<GhostComponent>(attached) && !_mobState.IsDead(attached)))
        {
            return;
        }

        _pendingPrompts.Remove(session.UserId);
        _gameTicker.Respawn(session);
    }
}
