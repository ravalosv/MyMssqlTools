using System;
using System.ComponentModel.Design;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Commands;

internal sealed class OpenScriptDatabaseToolWindowCommand
{
    public const int CommandId = 0x0101;

    private readonly AsyncPackage _package;

    private OpenScriptDatabaseToolWindowCommand(AsyncPackage package, OleMenuCommandService commandService)
    {
        _package = package;

        var menuCommandId = new CommandID(OpenTextSearchToolWindowCommand.CommandSet, CommandId);
        var menuItem = new MenuCommand(Execute, menuCommandId);
        commandService.AddCommand(menuItem);
    }

    public static async Task InitializeAsync(AsyncPackage package)
    {
        OleMenuCommandService? commandService = await package.GetServiceAsync(typeof(IMenuCommandService))
            .ConfigureAwait(true) as OleMenuCommandService;

        if (commandService is not null)
        {
            _ = new OpenScriptDatabaseToolWindowCommand(package, commandService);
        }
    }

    private void Execute(object? sender, EventArgs e)
    {
        ThreadHelper.JoinableTaskFactory.RunAsync(async delegate
        {
            ToolWindowPane? window = await _package.ShowToolWindowAsync(
                typeof(ScriptDatabaseToolWindowPane),
                0,
                true,
                _package.DisposalToken);

            if (window?.Frame is null)
            {
                throw new InvalidOperationException("No fue posible abrir la ventana de script de base.");
            }
        });
    }
}
