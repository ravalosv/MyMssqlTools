using System;
using System.ComponentModel.Design;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Commands;

internal sealed class OpenTextSearchToolWindowCommand
{
    public const int CommandId = 0x0100;

    public static readonly Guid CommandSet = new("6F26FC8B-D3A6-44AC-A530-4D53D0C30525");

    private readonly AsyncPackage _package;

    private OpenTextSearchToolWindowCommand(AsyncPackage package, OleMenuCommandService commandService)
    {
        _package = package;

        var menuCommandId = new CommandID(CommandSet, CommandId);
        var menuItem = new MenuCommand(Execute, menuCommandId);
        commandService.AddCommand(menuItem);
    }

    public static async Task InitializeAsync(AsyncPackage package)
    {
        OleMenuCommandService? commandService = await package.GetServiceAsync(typeof(IMenuCommandService))
            .ConfigureAwait(true) as OleMenuCommandService;

        if (commandService is not null)
        {
            _ = new OpenTextSearchToolWindowCommand(package, commandService);
        }
    }

    private void Execute(object? sender, EventArgs e)
    {
        ThreadHelper.JoinableTaskFactory.RunAsync(async delegate
        {
            ToolWindowPane? window = await _package.ShowToolWindowAsync(
                typeof(TextSearchToolWindowPane),
                0,
                true,
                _package.DisposalToken);

            if (window?.Frame is null)
            {
                throw new InvalidOperationException("No fue posible abrir la ventana de busqueda.");
            }
        });
    }
}
