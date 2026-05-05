using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration;

[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[InstalledProductRegistration("MSSQL Tools", "Busqueda de texto en la conexion activa", "0.1")]
[ProvideMenuResource("Menus.ctmenu", 1)]
[ProvideToolWindow(typeof(TextSearchToolWindowPane), Style = VsDockStyle.Tabbed)]
[ProvideToolWindow(typeof(ScriptDatabaseToolWindowPane), Style = VsDockStyle.Tabbed)]
[Guid(PackageGuids.PackageString)]
public sealed class TextSearchPackage : AsyncPackage
{
    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        await Commands.OpenTextSearchToolWindowCommand.InitializeAsync(this);
        await Commands.OpenScriptDatabaseToolWindowCommand.InitializeAsync(this);
    }
}
