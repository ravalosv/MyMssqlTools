using System.Threading;
using System.Threading.Tasks;

namespace MssqlTools.SsmsTextSearch.Application.Abstractions;

/// <summary>
/// Presenta el texto T-SQL generado en el host (p. ej. nueva ventana de consulta en SSMS).
/// </summary>
public interface IScriptTextPresentationService
{
    /// <summary>
    /// Abre una ventana de consulta o documento de texto con el script completo.
    /// </summary>
    Task ShowInNewQueryWindowAsync(string sqlScript, CancellationToken cancellationToken);
}
