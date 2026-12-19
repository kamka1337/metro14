using Content.Shared.Mind;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._Stalker.Psyonics;

public sealed partial class PsyonicsSystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ISharedPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        InitializeSource();

        SubscribeLocalEvent<PsyonicsComponent, ComponentStartup>(OnStartup);
    }

    private void OnStartup(Entity<PsyonicsComponent> ent, ref ComponentStartup args)
    {
        SetPsy(ent, ent.Comp.Psy);
    }

    public float GetPsy(Entity<PsyonicsComponent> psionics)
    {
        return psionics.Comp.Psy;
    }

    public bool HasPsy(Entity<PsyonicsComponent> psionics, int value)
    {
        return psionics.Comp.Psy >= value;
    }

    public int RegenPsy(Entity<PsyonicsComponent> psionics, int value)
    {
        return SetPsy(psionics, (int)Math.Clamp((long)psionics.Comp.Psy + value, 0L, Math.Max(0, psionics.Comp.PsyMax)));
    }

    public int RemovePsy(Entity<PsyonicsComponent> psionics, int value)
    {
        return SetPsy(psionics, (int)Math.Clamp((long)psionics.Comp.Psy - value, 0L, Math.Max(0, psionics.Comp.PsyMax)));
    }

    private int SetPsy(Entity<PsyonicsComponent> psionics, int value)
    {
        var max = Math.Max(0, psionics.Comp.PsyMax);
        var newValue = Math.Clamp(value, 0, max);
        var psyMessage = new PsyEnergyChangedMessage(max, psionics.Comp.Psy, newValue);

        psionics.Comp.Psy = newValue;
        Dirty(psionics);

        if (_net.IsServer &&
            _mind.TryGetMind(psionics, out _, out var mind) &&
            _player.TryGetSessionById(mind.UserId, out var session))
        {
            RaiseNetworkEvent(psyMessage, session);
        }

        return newValue;
    }
}
