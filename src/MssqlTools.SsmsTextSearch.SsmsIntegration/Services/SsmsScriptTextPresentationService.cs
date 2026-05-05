using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using MssqlTools.SsmsTextSearch.Application.Abstractions;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Services;

/// <summary>
/// Abre el script en una ventana de consulta del host usando DTE.
/// Escribe el archivo fuera del hilo UI para no bloquear SSMS con scripts grandes.
/// </summary>
public sealed class SsmsScriptTextPresentationService : IScriptTextPresentationService
{
    public async Task ShowInNewQueryWindowAsync(string sqlScript, CancellationToken cancellationToken)
    {
        if (sqlScript is null)
        {
            throw new ArgumentNullException(nameof(sqlScript));
        }

        string tempPath = Path.Combine(Path.GetTempPath(), $"MssqlToolsScript_{Guid.NewGuid():N}.sql");
        var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        await Task.Run(() => File.WriteAllText(tempPath, sqlScript, utf8Bom), cancellationToken).ConfigureAwait(false);

        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        DTE? dte = Package.GetGlobalService(typeof(DTE)) as DTE;
        if (dte is null)
        {
            TryDeleteFile(tempPath);
            throw new InvalidOperationException("No se pudo obtener DTE para abrir el editor de consultas.");
        }

        try
        {
            try
            {
                dte.ItemOperations.OpenFile(tempPath, EnvDTE.Constants.vsViewKindCode);
            }
            catch (Exception)
            {
                // SSMS a veces registra el editor SQL con otro tipo de vista.
                dte.ItemOperations.OpenFile(tempPath, EnvDTE.Constants.vsViewKindTextView);
            }
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempPath);
            throw new InvalidOperationException(
                "No se pudo abrir el archivo en el editor del host. Guarde como archivo o use la vista previa de la herramienta.",
                ex);
        }

        // El archivo permanece en disco para que SSMS lo mantenga abierto; el usuario puede guardar como.
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // ignorar limpieza de temp
        }
    }
}
