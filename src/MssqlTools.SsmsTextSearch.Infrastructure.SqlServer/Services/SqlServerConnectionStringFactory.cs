using Microsoft.Data.SqlClient;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.Infrastructure.SqlServer.Services;

internal static class SqlServerConnectionStringFactory
{
    public static string Build(ConnectionContext connection)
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
