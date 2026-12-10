using Content.Server.Popups;
using Content.Server.Suicide;
using Content.Shared.Administration;
using Content.Shared.Mind;
using Robust.Shared.Console;
using Robust.Shared.Enums;

namespace Content.Server.Chat.Commands
{
    [AnyCommand]
    internal sealed partial class SuicideCommand : IConsoleCommand
    {
        [Dependency] private IEntityManager _e = default!;

        public string Command => "suicide";

        public string Description => Loc.GetString("suicide-command-description");

        public string Help => Loc.GetString("suicide-command-help-text");

        public void Execute(IConsoleShell shell, string argStr, string[] args)
        {
            shell.WriteLine(Loc.GetString("suicide-command-denied"));
            return;
        }
    }
}
