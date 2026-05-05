using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Application.UseCases;

public sealed class GetDatabaseObjectsUseCase : IGetDatabaseObjectsUseCase
{
    private readonly IDatabaseObjectCatalogService _databaseObjectCatalogService;

    public GetDatabaseObjectsUseCase(IDatabaseObjectCatalogService databaseObjectCatalogService)
    {
        _databaseObjectCatalogService = databaseObjectCatalogService;
    }

    public Task<IReadOnlyList<DatabaseObjectDescriptor>> ExecuteAsync(ConnectionContext connection, CancellationToken cancellationToken)
    {
        if (connection is null)
        {
            throw new ArgumentNullException(nameof(connection));
        }

        if (string.IsNullOrWhiteSpace(connection.ServerName) || string.IsNullOrWhiteSpace(connection.DatabaseName))
        {
            throw new InvalidOperationException("La conexion seleccionada no es valida.");
        }

        return _databaseObjectCatalogService.GetObjectsAsync(connection, cancellationToken);
    }
}
