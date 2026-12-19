using Content.Server.GameTicking;
using Content.Shared._Metro.Respawn;
using Content.Shared.Ghost.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;

namespace Content.Server._Metro.Respawn;

public sealed partial class MetroDeathRespawnSystem : EntitySystem
{
    [Dependency] private ServerGameTicker _gameTicker = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeNetworkEvent<MetroDeathRespawnChoiceEvent>(OnRespawnChoice);
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (!TryComp<ActorComponent>(args.Target, out var actor))
            return;

        RaiseNetworkEvent(new MetroDeathRespawnPromptEvent(), actor.PlayerSession);
    }

    private void OnRespawnChoice(MetroDeathRespawnChoiceEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;

        if (session.AttachedEntity is { } attached &&
            !HasComp<GhostComponent>(attached) &&
            !_mobState.IsDead(attached))
        {
            return;
        }

        _gameTicker.Respawn(session);
    }
}
