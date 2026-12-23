using System.Linq;
using Content.Shared._Metro.Radio;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._Metro.Radio;

public sealed partial class MetroRadioBoundUserInterface : BoundUserInterface
{
    [Dependency] private IPrototypeManager _proto = default!;

    private MetroRadioWindow? _window;
    private List<MetroRadioStationPrototype> _stations = new();

    public MetroRadioBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _stations = _proto.EnumeratePrototypes<MetroRadioStationPrototype>()
            .OrderBy(s => s.Name)
            .ToList();

        _window = this.CreateWindow<MetroRadioWindow>();
        _window.SetStations(_stations);
        _window.OnStationSelected += station => SendMessage(new MetroRadioSelectStationMessage(station.ID));
        _window.OnTrackSelected += (stationId, trackIndex) => SendMessage(new MetroRadioSelectTrackMessage(stationId, trackIndex));
        _window.OnPlayStopPressed += () => SendMessage(new MetroRadioPlayStopMessage());
        _window.OnPrevPressed += () => SendMessage(new MetroRadioPrevMessage());
        _window.OnNextPressed += () => SendMessage(new MetroRadioNextMessage());
        _window.OnShuffleToggled += shuffle => SendMessage(new MetroRadioShuffleMessage(shuffle));
        _window.OnVolumeCommitted += vol => SendMessage(new MetroRadioVolumeMessage(vol));
        _window.OnSeekCommitted += pos => SendMessage(new MetroRadioSeekMessage(pos));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not MetroRadioBoundState s || _window == null)
            return;

        _proto.TryIndex<MetroRadioStationPrototype>(s.StationId, out var station);
        _window.UpdateState(station, s.TrackIndex, s.IsPlaying, s.IsShuffle, s.Volume, s.PositionSeconds, s.DurationSeconds);
    }
}
