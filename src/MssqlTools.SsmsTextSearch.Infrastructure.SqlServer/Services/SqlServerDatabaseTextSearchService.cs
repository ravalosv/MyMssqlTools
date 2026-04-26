using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Models;
using MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Queries;

namespace MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Services;

public sealed class SqlServerDatabaseTextSearchService : IDatabaseTextSearchService
{
    public async Task<IReadOnlyList<SearchResultItem>> SearchAsync(SearchRequest request, CancellationToken cancellationToken)
    {
        var results = new List<SearchResultItem>();
        string connectionString = BuildConnectionString(request.Connection!);
        string commandText = SqlServerTextSearchQueryBuilder.Build(
            request.IncludeColumns,
            request.IncludeDefinitions,
            request.CaseSensitive);

        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(commandText, connection)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 60
        };

        command.Parameters.AddWithValue("@SearchText", request.SearchText.Trim());
        command.Parameters.AddWithValue("@MaxResults", (object?)request.MaxResults ?? System.DBNull.Value);

        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken)
            .ConfigureAwait(false);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string matchType = reader.GetString(0);
            string objectType = reader.GetString(1);
            string schemaName = reader.GetString(2);
            string objectName = reader.GetString(3);
            string matchText = reader.GetString(4);
            string location = reader.GetString(5);
            string? ddlText = reader.IsDBNull(6) ? null : reader.GetString(6);
            string? dmlText = reader.IsDBNull(7) ? null : reader.GetString(7);

            results.Add(new SearchResultItem
            {
                MatchType = matchType,
                ObjectType = objectType,
                SchemaName = schemaName,
                ObjectName = objectName,
                MatchText = matchText,
                Location = location,
                StatementText = ddlText ?? dmlText,
                DdlText = ddlText,
                DmlText = dmlText
            });
        }

        return results;
    }

    private static string BuildConnectionString(ConnectionContext connection)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = connection.ServerName,
            InitialCatalog = connection.DatabaseName,
            Encrypt = true,
            TrustServerCertificate = true,
            IntegratedSecurity = connection.IsIntegratedSecurity()
        };

        if (!builder.IntegratedSecurity)
        {
            builder.UserID = connection.UserName ?? string.Empty;
            builder.Password = connection.Password ?? string.Empty;
        }

        return builder.ConnectionString;
    }
}
