namespace Content.Shared._Stalker.Modifier;

public abstract partial class BaseModifierComponent<T> : Component where T : notnull
{
    public virtual T Modifier { get; set; } = default!;
}
