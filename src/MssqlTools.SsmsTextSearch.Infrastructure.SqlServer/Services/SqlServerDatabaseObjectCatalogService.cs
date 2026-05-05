using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Services;

public sealed class SqlServerDatabaseObjectCatalogService : IDatabaseObjectCatalogService
{
    public async Task<IReadOnlyList<DatabaseObjectDescriptor>> GetObjectsAsync(ConnectionContext connection, CancellationToken cancellationToken)
    {
        var items = new List<DatabaseObjectDescriptor>();
        string connectionString = SqlServerConnectionStringFactory.Build(connection);

        const string sql = @"
SET NOCOUNT ON;

SELECT
    parentSchema.name AS ParentSchemaName,
    parentObject.name AS ParentObjectName,
    s.name AS SchemaName,
    o.name AS ObjectName,
    o.type AS ObjectTypeCode,
    CASE o.type
        WHEN 'U' THEN 'Tabla'
        WHEN 'V' THEN 'Vista'
        WHEN 'P' THEN 'Procedimiento'
        WHEN 'FN' THEN 'Funcion escalar'
        WHEN 'IF' THEN 'Funcion tabla inline'
        WHEN 'TF' THEN 'Funcion tabla'
        WHEN 'TR' THEN 'Trigger'
        ELSE o.type_desc
    END AS ObjectTypeDisplayName
FROM sys.objects o
INNER JOIN sys.schemas s ON s.schema_id = o.schema_id
LEFT JOIN sys.triggers tr ON tr.object_id = o.object_id
LEFT JOIN sys.objects parentObject ON parentObject.object_id = tr.parent_id
LEFT JOIN sys.schemas parentSchema ON parentSchema.schema_id = parentObject.schema_id
WHERE o.is_ms_shipped = 0
  AND o.type IN ('U', 'V', 'P', 'FN', 'IF', 'TF', 'TR')
ORDER BY
    CASE o.type
        WHEN 'U' THEN 1
        WHEN 'V' THEN 2
        WHEN 'P' THEN 3
        WHEN 'FN' THEN 4
        WHEN 'IF' THEN 5
        WHEN 'TF' THEN 6
        WHEN 'TR' THEN 7
        ELSE 99
    END,
    s.name,
    o.name;";

        using var sqlConnection = new SqlConnection(connectionString);
        using var command = new SqlCommand(sql, sqlConnection)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 60
        };

        await sqlConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
        using SqlDataReader reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken)
            .ConfigureAwait(false);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string? parentSchemaName = reader.IsDBNull(0) ? null : reader.GetString(0);
            string? parentObjectName = reader.IsDBNull(1) ? null : reader.GetString(1);
            string schemaName = reader.GetString(2);
            string objectName = reader.GetString(3);
            string objectTypeCode = reader.GetString(4);
            string objectTypeDisplayName = reader.GetString(5);

            items.Add(new DatabaseObjectDescriptor
            {
                ParentSchemaName = parentSchemaName,
                ParentObjectName = parentObjectName,
                SchemaName = schemaName,
                ObjectName = objectName,
                ObjectTypeCode = objectTypeCode,
                ObjectTypeDisplayName = objectTypeDisplayName,
                Location = $"[{schemaName}].[{objectName}]"
            });
        }

        return items;
    }
}
