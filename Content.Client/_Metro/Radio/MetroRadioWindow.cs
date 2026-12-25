using System.Numerics;
using Content.Shared._Metro.Radio;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._Metro.Radio;

public sealed partial class MetroRadioWindow : DefaultWindow
{
    [Dependency] private IResourceCache _res = default!;

    // TFR dark-violet palette
    private static readonly Color BgWindow = Color.FromHex("#110E18");
    private static readonly Color BgPanel = Color.FromHex("#181424");
    private static readonly Color BgItem = Color.FromHex("#1F1A2E");
    private static readonly Color BgItemHover = Color.FromHex("#2E2547");
    private static readonly Color BgItemActive = Color.FromHex("#43326B");
    private static readonly Color BorderSubtle = Color.FromHex("#33294D");
    private static readonly Color BorderAccent = Color.FromHex("#8B68D6");
    private static readonly Color TextPrimary = Color.FromHex("#ECE7F7");
    private static readonly Color TextMuted = Color.FromHex("#9A90B2");
    private static readonly Color AccentViolet = Color.FromHex("#B092F2");

    private readonly StyleBoxFlat _itemNormal;
    private readonly StyleBoxFlat _itemHover;
    private readonly StyleBoxFlat _itemActive;
    private readonly StyleBoxFlat _btnNormal;
    private readonly StyleBoxFlat _btnHover;
    private readonly StyleBoxFlat _btnActive;

    private readonly BoxContainer _stationsContainer;
    private readonly BoxContainer _tracksContainer;
    private readonly Label _tracksHeaderLabel;
    private readonly TextureRect _coverRect;
    private readonly Label _stationLabel;
    private readonly Label _trackLabel;
    private readonly Button _playStopButton;
    private readonly Button _prevButton;
    private readonly Button _nextButton;
    private readonly Button _shuffleButton;
    private readonly Slider _volumeSlider;
    private readonly Label _volumeLabel;
    private readonly Slider _seekSlider;
    private readonly Label _timeLabel;

    private readonly Dictionary<string, (Button Btn, PanelContainer Bg)> _stationRows = new();
    private readonly List<(Button Btn, PanelContainer Bg, Label Lbl)> _trackRows = new();
    private readonly Dictionary<ResPath, Texture?> _texCache = new();

    private string? _shownTracksStationId;
    private string? _activeStationId;
    private int _activeTrackIndex = -1;
    private ResPath? _currentCoverPath;

    private bool _isPlaying;
    private float _localPosition;
    private float _duration;
    private int _lastShownSec = -1;
    private int _lastShownDur = -1;

    private bool _volumeDirty;
    private float _pendingVolume;
    private float _volumeSendCooldown;
    private bool _userDraggingVolume;

    private bool _seekDirty;
    private float _pendingSeek;
    private float _seekSendCooldown;
    private bool _userDraggingSeek;

    public event Action<MetroRadioStationPrototype>? OnStationSelected;
    public event Action<string, int>? OnTrackSelected;
    public event Action? OnPlayStopPressed;
    public event Action? OnPrevPressed;
    public event Action? OnNextPressed;
    public event Action<bool>? OnShuffleToggled;
    public event Action<float>? OnVolumeCommitted;
    public event Action<float>? OnSeekCommitted;

    public MetroRadioWindow()
    {
        IoCManager.InjectDependencies(this);

        _itemNormal = MakePanel(BgItem, BorderSubtle, 1, 6, 4);
        _itemHover = MakePanel(BgItemHover, BorderAccent, 1, 6, 4);
        _itemActive = MakePanel(BgItemActive, AccentViolet, 1, 6, 4);

        _btnNormal = MakePanel(BgItem, BorderSubtle, 1, 10, 4);
        _btnHover = MakePanel(BgItemHover, BorderAccent, 1, 10, 4);
        _btnActive = MakePanel(BgItemActive, AccentViolet, 1, 10, 4);

        Title = "Радиоприёмник";
        SetSize = new Vector2(680, 440);
        MinSize = new Vector2(620, 400);

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 8,
            Margin = new Thickness(6),
        };

        // Top deck: Now playing
        var topDeck = new PanelContainer
        {
            PanelOverride = MakePanel(BgPanel, BorderSubtle, 1, 8, 8),
            HorizontalExpand = true,
        };

        var topRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 12,
        };

        var coverFrame = new PanelContainer
        {
            PanelOverride = MakePanel(BgWindow, BorderAccent, 1, 2, 2),
            SetSize = new Vector2(104, 104),
            VerticalAlignment = VAlignment.Center,
        };
        _coverRect = new TextureRect
        {
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        coverFrame.AddChild(_coverRect);
        topRow.AddChild(coverFrame);

        var infoCol = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 4,
        };

        _stationLabel = new Label
        {
            Text = "Станция не выбрана",
            ModulateSelfOverride = AccentViolet,
        };
        infoCol.AddChild(_stationLabel);

        _trackLabel = new Label
        {
            Text = "-",
            ModulateSelfOverride = TextPrimary,
            ClipText = true,
        };
        infoCol.AddChild(_trackLabel);

        // Seek bar
        var seekRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
            Margin = new Thickness(0, 2, 0, 0),
        };

        _timeLabel = new Label
        {
            Text = "00:00 / 00:00",
            MinWidth = 88,
            Align = Label.AlignMode.Right,
            ModulateSelfOverride = TextMuted,
        };

        _seekSlider = new Slider
        {
            MinValue = 0f,
            MaxValue = 1f,
            Value = 0f,
            HorizontalExpand = true,
        };
        _seekSlider.OnValueChanged += range =>
        {
            if (_duration <= 0f)
                return;
            _userDraggingSeek = true;
            _localPosition = range.Value;
            _pendingSeek = range.Value;
            _seekDirty = true;
            UpdateTimeLabelIfChanged();
        };

        seekRow.AddChild(_seekSlider);
        seekRow.AddChild(_timeLabel);
        infoCol.AddChild(seekRow);

        // Transport + Volume
        var ctrlRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 6,
            Margin = new Thickness(0, 4, 0, 0),
        };

        _prevButton = MakeControlButton("<", 36);
        _playStopButton = MakeControlButton("Играть", 88);
        _nextButton = MakeControlButton(">", 36);
        _shuffleButton = MakeControlButton("Случайно", 88, toggle: true);

        _prevButton.OnPressed += _ =>
        {
            ResetSeekLocally();
            OnPrevPressed?.Invoke();
        };
        _playStopButton.OnPressed += _ => OnPlayStopPressed?.Invoke();
        _nextButton.OnPressed += _ =>
        {
            ResetSeekLocally();
            OnNextPressed?.Invoke();
        };
        _shuffleButton.OnToggled += args =>
        {
            UpdateControlButtonStyle(_shuffleButton, args.Pressed);
            OnShuffleToggled?.Invoke(args.Pressed);
        };

        ctrlRow.AddChild(_prevButton);
        ctrlRow.AddChild(_playStopButton);
        ctrlRow.AddChild(_nextButton);
        ctrlRow.AddChild(_shuffleButton);

        ctrlRow.AddChild(new Control { HorizontalExpand = true });

        ctrlRow.AddChild(new Label
        {
            Text = "Громкость:",
            ModulateSelfOverride = TextMuted,
            VerticalAlignment = VAlignment.Center,
        });

        _volumeLabel = new Label
        {
            Text = "50%",
            MinWidth = 38,
            Align = Label.AlignMode.Right,
            ModulateSelfOverride = TextPrimary,
            VerticalAlignment = VAlignment.Center,
        };

        _volumeSlider = new Slider
        {
            MinValue = 0f,
            MaxValue = 1f,
            Value = 0.5f,
            MinWidth = 100,
            VerticalAlignment = VAlignment.Center,
        };
        _volumeSlider.OnValueChanged += range =>
        {
            _userDraggingVolume = true;
            _pendingVolume = range.Value;
            _volumeDirty = true;
            _volumeLabel.Text = $"{(int)MathF.Round(range.Value * 100f)}%";
        };

        ctrlRow.AddChild(_volumeSlider);
        ctrlRow.AddChild(_volumeLabel);
        infoCol.AddChild(ctrlRow);

        topRow.AddChild(infoCol);
        topDeck.AddChild(topRow);
        root.AddChild(topDeck);

        // Bottom split
        var bottomSplit = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 8,
        };

        // Stations list
        var stationsPanel = new PanelContainer
        {
            PanelOverride = MakePanel(BgWindow, BorderSubtle, 1, 6, 6),
            MinWidth = 225,
            VerticalExpand = true,
        };
        var stationsInner = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            VerticalExpand = true,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };
        stationsInner.AddChild(new Label
        {
            Text = "Радиостанции",
            ModulateSelfOverride = AccentViolet,
            Margin = new Thickness(2, 0, 0, 2),
        });
        var stationsScroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
        };
        _stationsContainer = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };
        stationsScroll.AddChild(_stationsContainer);
        stationsInner.AddChild(stationsScroll);
        stationsPanel.AddChild(stationsInner);
        bottomSplit.AddChild(stationsPanel);

        // Tracklist
        var tracksPanel = new PanelContainer
        {
            PanelOverride = MakePanel(BgWindow, BorderSubtle, 1, 6, 6),
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        var tracksInner = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            VerticalExpand = true,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };
        _tracksHeaderLabel = new Label
        {
            Text = "Треки",
            ModulateSelfOverride = AccentViolet,
            Margin = new Thickness(2, 0, 0, 2),
        };
        tracksInner.AddChild(_tracksHeaderLabel);
        var tracksScroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
        };
        _tracksContainer = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 3,
        };
        tracksScroll.AddChild(_tracksContainer);
        tracksInner.AddChild(tracksScroll);
        tracksPanel.AddChild(tracksInner);
        bottomSplit.AddChild(tracksPanel);

        root.AddChild(bottomSplit);
        Contents.AddChild(root);
    }

    private Button MakeControlButton(string text, float minWidth, bool toggle = false)
    {
        var btn = new Button
        {
            Text = text,
            MinWidth = minWidth,
            ToggleMode = toggle,
            StyleBoxOverride = _btnNormal,
            ModulateSelfOverride = TextPrimary,
        };
        btn.OnMouseEntered += _ =>
        {
            if (!btn.Pressed)
                btn.StyleBoxOverride = _btnHover;
        };
        btn.OnMouseExited += _ =>
        {
            UpdateControlButtonStyle(btn, btn.Pressed);
        };
        return btn;
    }

    private void UpdateControlButtonStyle(Button btn, bool active)
    {
        btn.StyleBoxOverride = active ? _btnActive : _btnNormal;
        btn.ModulateSelfOverride = active ? AccentViolet : TextPrimary;
    }

    public void SetStations(IEnumerable<MetroRadioStationPrototype> stations)
    {
        _stationsContainer.RemoveAllChildren();
        _stationRows.Clear();

        foreach (var station in stations)
        {
            var bg = new PanelContainer
            {
                PanelOverride = _itemNormal,
                HorizontalExpand = true,
            };

            var btn = new Button
            {
                HorizontalExpand = true,
                StyleBoxOverride = new StyleBoxEmpty(),
                MinHeight = 46,
            };

            var content = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                HorizontalExpand = true,
                VerticalExpand = true,
                SeparationOverride = 8,
            };

            var icon = new TextureRect
            {
                Texture = LoadTextureCached(station.Icon),
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                SetSize = new Vector2(38, 38),
                VerticalAlignment = VAlignment.Center,
            };
            content.AddChild(icon);

            var textCol = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                HorizontalExpand = true,
                VerticalAlignment = VAlignment.Center,
            };
            textCol.AddChild(new Label
            {
                Text = station.Name,
                ModulateSelfOverride = TextPrimary,
                ClipText = true,
            });
            textCol.AddChild(new Label
            {
                Text = $"{station.Tracks.Count} треков",
                ModulateSelfOverride = TextMuted,
            });
            content.AddChild(textCol);

            btn.AddChild(content);
            var captured = station;
            var capturedBg = bg;

            btn.OnMouseEntered += _ =>
            {
                if (_activeStationId != captured.ID)
                    capturedBg.PanelOverride = _itemHover;
            };
            btn.OnMouseExited += _ =>
            {
                capturedBg.PanelOverride = _activeStationId == captured.ID ? _itemActive : _itemNormal;
            };
            btn.OnPressed += _ =>
            {
                ResetSeekLocally();
                OnStationSelected?.Invoke(captured);
            };

            bg.AddChild(btn);
            _stationRows[station.ID] = (btn, bg);
            _stationsContainer.AddChild(bg);
        }
    }

    public void UpdateState(
        MetroRadioStationPrototype? station,
        int trackIndex,
        bool isPlaying,
        bool isShuffle,
        float volume,
        float positionSeconds,
        float durationSeconds)
    {
        var trackChanged = station?.ID != _activeStationId || trackIndex != _activeTrackIndex;
        _activeStationId = station?.ID;
        _activeTrackIndex = trackIndex;

        foreach (var (id, (_, bg)) in _stationRows)
            bg.PanelOverride = station != null && id == station.ID ? _itemActive : _itemNormal;

        _isPlaying = isPlaying;
        _duration = Math.Max(0f, durationSeconds);

        if (trackChanged || !_userDraggingSeek)
        {
            _userDraggingSeek = false;
            _seekDirty = false;
            _localPosition = trackChanged ? Math.Clamp(positionSeconds, 0f, _duration) : Math.Clamp(positionSeconds, 0f, _duration);
            _seekSlider.MaxValue = _duration > 0f ? _duration : 1f;
            _seekSlider.SetValueWithoutEvent(_duration > 0f ? _localPosition : 0f);
            UpdateTimeLabelIfChanged();
        }

        if (!_userDraggingVolume)
        {
            _volumeSlider.SetValueWithoutEvent(volume);
            _volumeLabel.Text = $"{(int)MathF.Round(volume * 100f)}%";
        }

        _stationLabel.Text = station != null ? station.Name : "Станция не выбрана";
        _playStopButton.Text = isPlaying ? "Пауза" : "Играть";
        _shuffleButton.Pressed = isShuffle;
        UpdateControlButtonStyle(_shuffleButton, isShuffle);

        MetroRadioTrack? track = null;
        if (station != null && station.Tracks.Count > 0)
        {
            var idx = Math.Clamp(trackIndex, 0, station.Tracks.Count - 1);
            track = station.Tracks[idx];
            _trackLabel.Text = track.Name;
        }
        else
        {
            _trackLabel.Text = "-";
        }

        var coverPath = track?.Cover ?? station?.Icon;
        if (coverPath != _currentCoverPath)
        {
            _currentCoverPath = coverPath;
            _coverRect.Texture = coverPath != null ? LoadTextureCached(coverPath.Value) : null;
        }

        RebuildTracklist(station, trackIndex);
    }

    private void RebuildTracklist(MetroRadioStationPrototype? station, int activeIndex)
    {
        if (station == null)
        {
            _tracksContainer.RemoveAllChildren();
            _trackRows.Clear();
            _shownTracksStationId = null;
            _tracksHeaderLabel.Text = "Треки";
            return;
        }

        if (_shownTracksStationId != station.ID)
        {
            _tracksContainer.RemoveAllChildren();
            _trackRows.Clear();
            _shownTracksStationId = station.ID;
            _tracksHeaderLabel.Text = $"{station.Name} ({station.Tracks.Count})";

            for (var i = 0; i < station.Tracks.Count; i++)
            {
                var tr = station.Tracks[i];
                var capturedStationId = station.ID;
                var capturedIndex = i;

                var bg = new PanelContainer
                {
                    PanelOverride = _itemNormal,
                    HorizontalExpand = true,
                };

                var btn = new Button
                {
                    HorizontalExpand = true,
                    StyleBoxOverride = new StyleBoxEmpty(),
                    MinHeight = 26,
                };

                var lbl = new Label
                {
                    Text = $"{i + 1:00}. {tr.Name}",
                    ModulateSelfOverride = TextPrimary,
                    ClipText = true,
                    HorizontalExpand = true,
                    VerticalAlignment = VAlignment.Center,
                };
                btn.AddChild(lbl);

                var capturedBg = bg;
                btn.OnMouseEntered += _ =>
                {
                    if (!(_activeStationId == capturedStationId && _activeTrackIndex == capturedIndex))
                        capturedBg.PanelOverride = _itemHover;
                };
                btn.OnMouseExited += _ =>
                {
                    var isAct = _activeStationId == capturedStationId && _activeTrackIndex == capturedIndex;
                    capturedBg.PanelOverride = isAct ? _itemActive : _itemNormal;
                };
                btn.OnPressed += _ =>
                {
                    ResetSeekLocally();
                    OnTrackSelected?.Invoke(capturedStationId, capturedIndex);
                };

                bg.AddChild(btn);
                _trackRows.Add((btn, bg, lbl));
                _tracksContainer.AddChild(bg);
            }
        }

        for (var i = 0; i < _trackRows.Count; i++)
        {
            var active = i == activeIndex;
            _trackRows[i].Bg.PanelOverride = active ? _itemActive : _itemNormal;
            _trackRows[i].Lbl.ModulateSelfOverride = active ? AccentViolet : TextPrimary;
        }
    }

    private void ResetSeekLocally()
    {
        _localPosition = 0f;
        _seekDirty = false;
        _userDraggingSeek = false;
        _seekSlider.SetValueWithoutEvent(0f);
        UpdateTimeLabelIfChanged();
    }

    private void UpdateTimeLabelIfChanged()
    {
        var sec = Math.Max(0, (int)MathF.Floor(_localPosition));
        var dur = Math.Max(0, (int)MathF.Floor(_duration));
        if (sec == _lastShownSec && dur == _lastShownDur)
            return;

        _lastShownSec = sec;
        _lastShownDur = dur;
        _timeLabel.Text = $"{sec / 60:00}:{sec % 60:00} / {dur / 60:00}:{dur % 60:00}";
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_isPlaying && !_userDraggingSeek && _duration > 0f)
        {
            _localPosition = Math.Min(_duration, _localPosition + args.DeltaSeconds);
            _seekSlider.SetValueWithoutEvent(_localPosition);
            UpdateTimeLabelIfChanged();
        }

        if (_volumeSendCooldown > 0f)
            _volumeSendCooldown -= args.DeltaSeconds;

        if (_volumeDirty && _volumeSendCooldown <= 0f)
        {
            _volumeDirty = false;
            _volumeSendCooldown = 0.2f;
            if (!_volumeSlider.Grabbed)
                _userDraggingVolume = false;
            OnVolumeCommitted?.Invoke(_pendingVolume);
        }
        else if (!_volumeDirty && !_volumeSlider.Grabbed)
        {
            _userDraggingVolume = false;
        }

        if (_seekSendCooldown > 0f)
            _seekSendCooldown -= args.DeltaSeconds;

        if (_seekDirty && _seekSendCooldown <= 0f)
        {
            _seekDirty = false;
            _seekSendCooldown = 0.2f;
            if (!_seekSlider.Grabbed)
                _userDraggingSeek = false;
            OnSeekCommitted?.Invoke(_pendingSeek);
        }
        else if (!_seekDirty && !_seekSlider.Grabbed)
        {
            _userDraggingSeek = false;
        }
    }

    private static StyleBoxFlat MakePanel(Color bg, Color border, int borderThickness, int padH, int padV)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = bg,
            BorderColor = border,
            BorderThickness = new Thickness(borderThickness),
            ContentMarginLeftOverride = padH,
            ContentMarginRightOverride = padH,
            ContentMarginTopOverride = padV,
            ContentMarginBottomOverride = padV,
        };
    }

    private Texture? LoadTextureCached(ResPath path)
    {
        if (_texCache.TryGetValue(path, out var cached))
            return cached;

        Texture? loaded = null;
        if (_res.TryGetResource<TextureResource>(path, out var tex))
            loaded = tex.Texture;

        _texCache[path] = loaded;
        return loaded;
    }
}
