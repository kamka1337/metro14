using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._Stalker.MapLightSimulation;

public sealed partial class MapDaySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    private bool _enabled = true;
    private TimeSpan _nextUpdate;
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1.5f);

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_enabled || _timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var query = EntityQueryEnumerator<MapDayComponent, MapLightComponent>();
        while (query.MoveNext(out var uid, out var day, out var light))
        {
            if (!double.IsFinite(day.DayTime) || day.DayTime <= 0)
                continue;

            var time = _timing.CurTime.TotalSeconds % day.DayTime;
            var amount = Math.Clamp((float)(time / day.DayTime), 0f, 1f);
            var color = day.Colors.Count >= 2
                ? InterpolateColor(day.Colors, amount)
                : day.Colors.Count == 1 ? day.Colors[0] : Color.White;
            if (light.AmbientLightColor != color)
            {
                light.AmbientLightColor = color;
                Dirty(uid, light);
            }
        }
    }

    public void SetEnabled(bool value)
    {
        _enabled = value;
    }

    private static Color InterpolateColor(List<Color> colors, float fraction)
    {
        if (colors.Count < 2)
            throw new ArgumentException("At least two colors required for interpolation.");

        var scale = Math.Clamp(fraction, 0f, 1f) * (colors.Count - 1);
        var startIndex = Math.Clamp((int)Math.Floor(scale), 0, colors.Count - 1);
        var endIndex = Math.Clamp((int)Math.Ceiling(scale), 0, colors.Count - 1);

        var startColor = colors[startIndex];
        var endColor = colors[endIndex];

        var localFraction = scale - startIndex;
        var r = startColor.R + (endColor.R - startColor.R) * localFraction;
        var g = startColor.G + (endColor.G - startColor.G) * localFraction;
        var b = startColor.B + (endColor.B - startColor.B) * localFraction;

        return new Color(r, g, b);
    }
}
