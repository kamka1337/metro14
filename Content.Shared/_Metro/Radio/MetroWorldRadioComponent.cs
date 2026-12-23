using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Radio;

[Serializable, NetSerializable]
public enum MetroRadioUiKey : byte
{
    Key,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MetroWorldRadioComponent : Component
{
    [DataField, AutoNetworkedField]
    public string StationId = "sovietwave";

    [DataField, AutoNetworkedField]
    public int TrackIndex;

    [DataField, AutoNetworkedField]
    public bool IsPlaying;

    [DataField, AutoNetworkedField]
    public bool IsShuffle = true;

    [DataField, AutoNetworkedField]
    public float Volume = 0.5f;

    [DataField]
    public float MaxDistance = 14f;

    /// <summary>
    /// Server-only active audio stream entity attached to this radio.
    /// </summary>
    public EntityUid? ActiveStream;

    /// <summary>
    /// Server-only playback duration (seconds) of current track.
    /// </summary>
    public float TrackDuration;

    /// <summary>
    /// Server-only effective start timestamp (CurTime - playbackOffset).
    /// </summary>
    public TimeSpan TrackStartTime;

    /// <summary>
    /// Server-only saved position (seconds) when paused.
    /// </summary>
    public float PausedPosition;
}

[Serializable, NetSerializable]
public sealed class MetroRadioBoundState : BoundUserInterfaceState
{
    public string StationId;
    public int TrackIndex;
    public bool IsPlaying;
    public bool IsShuffle;
    public float Volume;
    public float PositionSeconds;
    public float DurationSeconds;

    public MetroRadioBoundState(
        string stationId,
        int trackIndex,
        bool isPlaying,
        bool isShuffle,
        float volume,
        float positionSeconds,
        float durationSeconds)
    {
        StationId = stationId;
        TrackIndex = trackIndex;
        IsPlaying = isPlaying;
        IsShuffle = isShuffle;
        Volume = volume;
        PositionSeconds = positionSeconds;
        DurationSeconds = durationSeconds;
    }
}

[Serializable, NetSerializable]
public sealed class MetroRadioSelectStationMessage : BoundUserInterfaceMessage
{
    public string StationId;

    public MetroRadioSelectStationMessage(string stationId)
    {
        StationId = stationId;
    }
}

[Serializable, NetSerializable]
public sealed class MetroRadioSelectTrackMessage : BoundUserInterfaceMessage
{
    public string StationId;
    public int TrackIndex;

    public MetroRadioSelectTrackMessage(string stationId, int trackIndex)
    {
        StationId = stationId;
        TrackIndex = trackIndex;
    }
}

[Serializable, NetSerializable]
public sealed class MetroRadioPlayStopMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class MetroRadioPrevMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class MetroRadioNextMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class MetroRadioShuffleMessage : BoundUserInterfaceMessage
{
    public bool IsShuffle;

    public MetroRadioShuffleMessage(bool isShuffle)
    {
        IsShuffle = isShuffle;
    }
}

[Serializable, NetSerializable]
public sealed class MetroRadioVolumeMessage : BoundUserInterfaceMessage
{
    public float Volume;

    public MetroRadioVolumeMessage(float volume)
    {
        Volume = volume;
    }
}

[Serializable, NetSerializable]
public sealed class MetroRadioSeekMessage : BoundUserInterfaceMessage
{
    public float PositionSeconds;

    public MetroRadioSeekMessage(float positionSeconds)
    {
        PositionSeconds = positionSeconds;
    }
}
