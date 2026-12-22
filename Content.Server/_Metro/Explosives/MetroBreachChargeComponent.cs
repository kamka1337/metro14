using Robust.Shared.Audio;

namespace Content.Server._Metro.Explosives;

[RegisterComponent]
public sealed partial class MetroBreachChargeComponent : Component
{
    [DataField]
    public float BreachRadius = 1.6f;

    [DataField]
    public SoundSpecifier? ExplosionSound = new SoundPathSpecifier("/Audio/Effects/explosion1.ogg")
    {
        Params = new AudioParams
        {
            Volume = 6f,
            MaxDistance = 45f,
        },
    };
}
