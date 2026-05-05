using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.UseCases;

public sealed class GenerateDatabaseScriptUseCase : IGenerateDatabaseScriptUseCase
{
    private readonly IDatabaseScriptService _databaseScriptService;

    public GenerateDatabaseScriptUseCase(IDatabaseScriptService databaseScriptService)
    {
        _databaseScriptService = databaseScriptService;
    }

    public async Task<DatabaseScriptResponse> ExecuteAsync(DatabaseScriptRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.Connection is null)
        {
            throw new InvalidOperationException("Debe seleccionar una conexion.");
        }

        if (request.SelectedObjects is null || request.SelectedObjects.Count == 0)
        {
            throw new InvalidOperationException("Debe seleccionar al menos un objeto.");
        }

        if (request.GenerationMode == ScriptDatabaseGenerationMode.TableData)
        {
            bool hasDataTable = request.SelectedObjects.Any(item =>
                item.IncludeData
                && string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase));
            if (!hasDataTable)
            {
                throw new InvalidOperationException("En modo solo datos marque al menos una tabla e indique incluir datos (INSERT).");
            }
        }

        string script = await _databaseScriptService.GenerateScriptAsync(request, cancellationToken).ConfigureAwait(false);

        int dataTableCount = request.SelectedObjects.Count(item =>
            item.IncludeData && string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase));

        return new DatabaseScriptResponse(
            script,
            request.Connection,
            request.SelectedObjects.Count,
            dataTableCount);
    }
}
