namespace Content.Shared._Stalker.Modifier;

public abstract partial class BaseFloatModifierComponent : BaseModifierComponent<float>
{
    [DataField, ViewVariables]
    public override float Modifier { get; set; } = 1f;
}
