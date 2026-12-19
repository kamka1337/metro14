using Content.Shared._Stalker.RadioStalker.Components;
using Content.Shared.Radio;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stalker.RadioStalker.EntitySystems;

public sealed partial class ConfigurableEncryptionKeySystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;
    private readonly Dictionary<int, RadioChannelPrototype> _keyFreq = new();

    public override void Initialize()
    {
        base.Initialize();

        RebuildFrequencyCache();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<ConfigurableEncryptionKeyComponent, SelectEncryptionKeyMessage>(OnChannelEntered);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs ev)
    {
        if (ev.ByType.ContainsKey(typeof(RadioChannelPrototype)))
            RebuildFrequencyCache();
    }

    private void RebuildFrequencyCache()
    {
        _keyFreq.Clear();
        foreach (var proto in _protoMan.EnumeratePrototypes<RadioChannelPrototype>())
        {
            _keyFreq.TryAdd(proto.Frequency, proto);
        }
    }

    private void OnChannelEntered(EntityUid uid, ConfigurableEncryptionKeyComponent component, SelectEncryptionKeyMessage args)
    {
        if (!_net.IsServer)
            return;

        if (string.IsNullOrWhiteSpace(args.Channel) || args.Channel.Length > 16)
            return;

        if (!int.TryParse(args.Channel.Trim(), out var freq))
            return;

        if (_keyFreq.TryGetValue(freq, out var channel))
        {
            component.Channel = channel.ID;
            Dirty(uid, component);
        }
    }
}
