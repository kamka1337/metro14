using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.GameTicking;
using Robust.Shared.Console;

namespace Content.Server.GameTicking.Commands
{
    [AnyCommand]
    sealed partial class ObserveCommand : IConsoleCommand
    {
        [Dependency] private IEntityManager _e = default!;
        [Dependency] private IAdminManager _adminManager = default!;

        public string Command => "observe";
        public string Description => "";
        public string Help => "";

        public void Execute(IConsoleShell shell, string argStr, string[] args)
        {
            shell.WriteError("Observing is disabled.");
        }
    }
}
