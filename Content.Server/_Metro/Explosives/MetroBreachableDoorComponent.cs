namespace Content.Server._Metro.Explosives;

[RegisterComponent]
public sealed partial class MetroBreachableDoorComponent : Component
{
    [DataField]
    public bool Breached;
}
