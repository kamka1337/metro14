using Content.Server.Chat.Systems;
using Content.Server.Radio;
using Content.Server.Radio.EntitySystems;
using Content.Shared._Stalker.RadioStalker;
using Content.Shared._Stalker.RadioStalker.Components;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;

namespace Content.Server._Stalker.RadioStalker;

public sealed partial class RadioStalkerSystem : EntitySystem
{
    [Dependency] private RadioDeviceSystem _radioDevice = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const int MaxFrequencyLength = 16;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RadioStalkerComponent, BeforeActivatableUIOpenEvent>(OnBeforeRadioUiOpen);
        SubscribeLocalEvent<RadioStalkerComponent, ToggleRadioMicMessage>(OnToggleRadioMic);
        SubscribeLocalEvent<RadioStalkerComponent, ToggleRadioSpeakerMessage>(OnToggleRadioSpeaker);
        SubscribeLocalEvent<RadioStalkerComponent, SelectRadioChannelMessage>(OnSelectRadioChannel);
        SubscribeLocalEvent<RadioSendAttemptEvent>(OnStalkerSendAttempt, before: new[] { typeof(RadioSystem) });
        SubscribeLocalEvent<RadioReceiveAttemptEvent>(OnStalkerReceiveAttempt, before: new[] { typeof(RadioSystem) });
    }

    private void OnBeforeRadioUiOpen(EntityUid uid, RadioStalkerComponent component, BeforeActivatableUIOpenEvent args)
    {
        UpdateRadioUi(uid, component);
    }

    private void OnToggleRadioMic(EntityUid uid, RadioStalkerComponent component, ToggleRadioMicMessage args)
    {
        if (TryComp<RadioMicrophoneComponent>(uid, out var micComp))
        {
            var enable = !micComp.Enabled;
            if (enable && TryComp<RadioSpeakerComponent>(uid, out var speakerComp) && speakerComp.Enabled)
                _radioDevice.SetSpeakerEnabled((uid, speakerComp), args.Actor, false, true);

            _radioDevice.SetMicrophoneEnabled((uid, micComp), args.Actor, enable, false);
        }

        UpdateRadioUi(uid, component);
    }

    private void OnToggleRadioSpeaker(EntityUid uid, RadioStalkerComponent component, ToggleRadioSpeakerMessage args)
    {
        if (TryComp<RadioSpeakerComponent>(uid, out var speakerComp))
        {
            var enable = !speakerComp.Enabled;
            if (enable && TryComp<RadioMicrophoneComponent>(uid, out var micComp) && micComp.Enabled)
                _radioDevice.SetMicrophoneEnabled((uid, micComp), args.Actor, false, true);

            _radioDevice.SetSpeakerEnabled((uid, speakerComp), args.Actor, enable, false);
        }

        UpdateRadioUi(uid, component);
    }

    private void OnSelectRadioChannel(EntityUid uid, RadioStalkerComponent component, SelectRadioChannelMessage args)
    {
        var channel = args.Channel?.Trim();
        if (string.IsNullOrEmpty(channel))
        {
            component.CurrentFrequency = null;
        }
        else
        {
            if (channel.Length > MaxFrequencyLength)
                return;

            component.CurrentFrequency = channel;
        }

        Dirty(uid, component);
        UpdateRadioUi(uid, component);
    }

    private void UpdateRadioUi(EntityUid uid, RadioStalkerComponent? stalkerComp = null)
    {
        if (!Resolve(uid, ref stalkerComp))
            return;

        var micComp = CompOrNull<RadioMicrophoneComponent>(uid);
        var speakerComp = CompOrNull<RadioSpeakerComponent>(uid);
        var micEnabled = micComp?.Enabled ?? false;
        var speakerEnabled = speakerComp?.Enabled ?? false;
        var state = new RadioStalkerBoundUIState(micEnabled, speakerEnabled, stalkerComp.CurrentFrequency);
        _ui.SetUiState(uid, RadioStalkerUiKey.Key, state);
    }

    private void OnStalkerSendAttempt(ref RadioSendAttemptEvent args)
    {
        if (args.Channel.ID != "StalkerInternal")
            return;

        if (!TryComp<RadioStalkerComponent>(args.RadioSource, out var senderStalkerComp) ||
            string.IsNullOrWhiteSpace(senderStalkerComp.CurrentFrequency))
        {
            args.Cancelled = true;
        }
    }

    private void OnStalkerReceiveAttempt(ref RadioReceiveAttemptEvent args)
    {
        if (args.Channel.ID != "StalkerInternal")
            return;

        if (!TryComp<RadioStalkerComponent>(args.RadioReceiver, out var receiverStalkerComp) ||
            string.IsNullOrWhiteSpace(receiverStalkerComp.CurrentFrequency))
        {
            args.Cancelled = true;
            return;
        }

        if (!TryComp<RadioStalkerComponent>(args.RadioSource, out var senderStalkerComp) ||
            string.IsNullOrWhiteSpace(senderStalkerComp.CurrentFrequency))
        {
            args.Cancelled = true;
            return;
        }

        if (receiverStalkerComp.CurrentFrequency != senderStalkerComp.CurrentFrequency)
            args.Cancelled = true;
    }
}
