using Content.Shared._Metro.Radio;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Metro.Radio;

public sealed partial class MetroWorldRadioSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroWorldRadioComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MetroWorldRadioComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioSelectStationMessage>(OnSelectStation);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioSelectTrackMessage>(OnSelectTrack);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioPlayStopMessage>(OnPlayStop);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioPrevMessage>(OnPrev);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioNextMessage>(OnNext);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioShuffleMessage>(OnShuffle);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioVolumeMessage>(OnVolume);
        SubscribeLocalEvent<MetroWorldRadioComponent, MetroRadioSeekMessage>(OnSeek);
    }

    private void OnShutdown(Entity<MetroWorldRadioComponent> ent, ref ComponentShutdown args)
    {
        StopStream(ent);
    }

    private void OnUiOpened(Entity<MetroWorldRadioComponent> ent, ref BoundUIOpenedEvent args)
    {
        SendState(ent);
    }

    private void OnSelectStation(Entity<MetroWorldRadioComponent> ent, ref MetroRadioSelectStationMessage args)
    {
        if (!_proto.TryIndex<MetroRadioStationPrototype>(args.StationId, out var station))
            return;

        ent.Comp.StationId = station.ID;
        ent.Comp.TrackIndex = station.Tracks.Count == 0
            ? 0
            : ent.Comp.IsShuffle
                ? _random.Next(station.Tracks.Count)
                : 0;
        ent.Comp.PausedPosition = 0f;

        PlayCurrent(ent, 0f);
    }

    private void OnSelectTrack(Entity<MetroWorldRadioComponent> ent, ref MetroRadioSelectTrackMessage args)
    {
        if (!_proto.TryIndex<MetroRadioStationPrototype>(args.StationId, out var station) ||
            station.Tracks.Count == 0)
            return;

        ent.Comp.StationId = station.ID;
        ent.Comp.TrackIndex = Math.Clamp(args.TrackIndex, 0, station.Tracks.Count - 1);
        ent.Comp.PausedPosition = 0f;

        PlayCurrent(ent, 0f);
    }

    private void OnPlayStop(Entity<MetroWorldRadioComponent> ent, ref MetroRadioPlayStopMessage args)
    {
        if (ent.Comp.IsPlaying)
        {
            // Pause at current position instead of resetting
            ent.Comp.PausedPosition = GetCurrentPosition(ent.Comp);
            StopStream(ent);
            ent.Comp.IsPlaying = false;
            Dirty(ent);
            SendState(ent);
        }
        else
        {
            // Resume from saved position
            PlayCurrent(ent, ent.Comp.PausedPosition);
        }
    }

    private void OnPrev(Entity<MetroWorldRadioComponent> ent, ref MetroRadioPrevMessage args)
    {
        if (!_proto.TryIndex<MetroRadioStationPrototype>(ent.Comp.StationId, out var station) ||
            station.Tracks.Count == 0)
            return;

        ent.Comp.TrackIndex = (ent.Comp.TrackIndex - 1 + station.Tracks.Count) % station.Tracks.Count;
        ent.Comp.PausedPosition = 0f;

        PlayCurrent(ent, 0f);
    }

    private void OnNext(Entity<MetroWorldRadioComponent> ent, ref MetroRadioNextMessage args)
    {
        AdvanceTrack(ent);
    }

    private void OnShuffle(Entity<MetroWorldRadioComponent> ent, ref MetroRadioShuffleMessage args)
    {
        ent.Comp.IsShuffle = args.IsShuffle;
        Dirty(ent);
        SendState(ent);
    }

    private void OnVolume(Entity<MetroWorldRadioComponent> ent, ref MetroRadioVolumeMessage args)
    {
        ent.Comp.Volume = Math.Clamp(args.Volume, 0f, 1f);
        Dirty(ent);

        if (ent.Comp.ActiveStream is { } stream && Exists(stream))
        {
            var volDb = ent.Comp.Volume <= 0.001f ? -80f : SharedAudioSystem.GainToVolume(ent.Comp.Volume);
            _audio.SetVolume(stream, volDb);
        }
    }

    private void OnSeek(Entity<MetroWorldRadioComponent> ent, ref MetroRadioSeekMessage args)
    {
        var maxDur = ent.Comp.TrackDuration > 0f ? ent.Comp.TrackDuration : 0f;
        var pos = maxDur > 0f ? Math.Clamp(args.PositionSeconds, 0f, Math.Max(0f, maxDur - 0.5f)) : 0f;

        if (!ent.Comp.IsPlaying || ent.Comp.ActiveStream is not { } stream || !Exists(stream))
        {
            ent.Comp.PausedPosition = pos;
            SendState(ent);
            return;
        }

        _audio.SetPlaybackPosition(stream, pos);
        ent.Comp.TrackStartTime = _timing.CurTime - TimeSpan.FromSeconds(pos);
        ent.Comp.PausedPosition = pos;
        SendState(ent);
    }

    private void AdvanceTrack(Entity<MetroWorldRadioComponent> ent)
    {
        if (!_proto.TryIndex<MetroRadioStationPrototype>(ent.Comp.StationId, out var station) ||
            station.Tracks.Count == 0)
        {
            StopStream(ent);
            ent.Comp.IsPlaying = false;
            ent.Comp.PausedPosition = 0f;
            Dirty(ent);
            SendState(ent);
            return;
        }

        if (ent.Comp.IsShuffle && station.Tracks.Count > 1)
        {
            int next;
            do
            {
                next = _random.Next(station.Tracks.Count);
            } while (next == ent.Comp.TrackIndex);
            ent.Comp.TrackIndex = next;
        }
        else
        {
            ent.Comp.TrackIndex = (ent.Comp.TrackIndex + 1) % station.Tracks.Count;
        }

        ent.Comp.PausedPosition = 0f;
        PlayCurrent(ent, 0f);
    }

    private void PlayCurrent(Entity<MetroWorldRadioComponent> ent, float startOffset)
    {
        StopStream(ent);

        if (!_proto.TryIndex<MetroRadioStationPrototype>(ent.Comp.StationId, out var station) ||
            station.Tracks.Count == 0)
        {
            ent.Comp.IsPlaying = false;
            ent.Comp.TrackDuration = 0f;
            ent.Comp.PausedPosition = 0f;
            Dirty(ent);
            SendState(ent);
            return;
        }

        ent.Comp.TrackIndex = Math.Clamp(ent.Comp.TrackIndex, 0, station.Tracks.Count - 1);
        var track = station.Tracks[ent.Comp.TrackIndex];
        var specifier = new ResolvedPathSpecifier(track.Sound);
        var volDb = ent.Comp.Volume <= 0.001f ? -80f : SharedAudioSystem.GainToVolume(ent.Comp.Volume);

        ent.Comp.TrackDuration = (float)_audio.GetAudioLength(specifier).TotalSeconds;
        var clampedStart = ent.Comp.TrackDuration > 0f
            ? Math.Clamp(startOffset, 0f, Math.Max(0f, ent.Comp.TrackDuration - 0.5f))
            : 0f;

        ent.Comp.TrackStartTime = _timing.CurTime - TimeSpan.FromSeconds(clampedStart);
        ent.Comp.PausedPosition = clampedStart;

        var played = _audio.PlayPvs(
            specifier,
            ent.Owner,
            new AudioParams
            {
                Volume = volDb,
                MaxDistance = ent.Comp.MaxDistance,
                RolloffFactor = 1.5f,
            });

        if (played != null && clampedStart > 0.05f)
            _audio.SetPlaybackPosition(played.Value.Entity, clampedStart);

        ent.Comp.ActiveStream = played?.Entity;
        ent.Comp.IsPlaying = played != null;
        Dirty(ent);
        SendState(ent);
    }

    private void StopStream(Entity<MetroWorldRadioComponent> ent)
    {
        if (ent.Comp.ActiveStream is { } stream)
        {
            if (Exists(stream))
                _audio.Stop(stream);
            ent.Comp.ActiveStream = null;
        }

        // Remove any orphaned audio entities attached to this radio so switching stations cannot stack them.
        var xform = Transform(ent.Owner);
        if (xform.ChildCount > 0)
        {
            var toStop = new List<EntityUid>();
            var children = xform.ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                if (HasComp<Robust.Shared.Audio.Components.AudioComponent>(child))
                    toStop.Add(child);
            }

            foreach (var child in toStop)
            {
                _audio.Stop(child);
            }
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MetroWorldRadioComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.IsPlaying)
                continue;

            if (comp.ActiveStream is not { } stream || !Exists(stream))
            {
                comp.ActiveStream = null;
                AdvanceTrack((uid, comp));
            }
        }
    }

    private float GetCurrentPosition(MetroWorldRadioComponent comp)
    {
        if (comp.TrackDuration <= 0f)
            return 0f;

        if (!comp.IsPlaying)
            return Math.Clamp(comp.PausedPosition, 0f, comp.TrackDuration);

        var elapsed = (float)(_timing.CurTime - comp.TrackStartTime).TotalSeconds;
        return Math.Clamp(elapsed, 0f, comp.TrackDuration);
    }

    private void SendState(Entity<MetroWorldRadioComponent> ent)
    {
        var state = new MetroRadioBoundState(
            ent.Comp.StationId,
            ent.Comp.TrackIndex,
            ent.Comp.IsPlaying,
            ent.Comp.IsShuffle,
            ent.Comp.Volume,
            GetCurrentPosition(ent.Comp),
            ent.Comp.TrackDuration);

        _ui.SetUiState(ent.Owner, MetroRadioUiKey.Key, state);
    }
}
