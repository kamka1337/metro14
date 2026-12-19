using Robust.Shared.Serialization;

namespace Content.Shared._Metro.Respawn;

/// <summary>
/// Sent from server to client when a player's character dies to show the respawn choice window.
/// </summary>
[Serializable, NetSerializable]
public sealed class MetroDeathRespawnPromptEvent : EntityEventArgs
{
}

/// <summary>
/// Sent from client to server when the player chooses to respawn from the death prompt.
/// </summary>
[Serializable, NetSerializable]
public sealed class MetroDeathRespawnChoiceEvent : EntityEventArgs
{
}
