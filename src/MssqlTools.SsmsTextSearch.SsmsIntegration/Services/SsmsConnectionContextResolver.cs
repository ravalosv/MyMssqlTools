using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using EnvDTE;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.Shell;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Services;

public sealed class SsmsConnectionContextResolver : IConnectionContextResolver
{
    public async Task<ConnectionContext?> TryResolveAsync(CancellationToken cancellationToken)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        ConnectionContext? sqlEditorServiceConnection = TryResolveFromSqlEditorService();
        if (sqlEditorServiceConnection is not null)
        {
            sqlEditorServiceConnection.Source = ConnectionContextSource.ActiveEditor;
            sqlEditorServiceConnection.IsFromActiveEditor = true;
            return sqlEditorServiceConnection;
        }

        ConnectionContext? serviceCacheConnection = TryResolveFromServiceCache();
        if (serviceCacheConnection is not null)
        {
            serviceCacheConnection.Source = ConnectionContextSource.ActiveEditor;
            serviceCacheConnection.IsFromActiveEditor = true;
            return serviceCacheConnection;
        }

        DTE? dte = Package.GetGlobalService(typeof(DTE)) as DTE;
        if (dte is null)
        {
            return null;
        }

        var candidates = new List<object?>();
        AddCandidate(candidates, dte.ActiveWindow);
        AddCandidate(candidates, dte.ActiveDocument);
        AddCandidate(candidates, TryGetPropertyValue(dte.ActiveWindow, "Object"));
        AddCandidate(candidates, TryGetPropertyValue(dte.ActiveDocument, "Object"));
        AddCandidate(candidates, TryGetPropertyValue(dte.ActiveDocument, "Selection"));
        AddDocumentPropertyCandidates(candidates, dte.ActiveDocument);

        foreach (object? candidate in candidates)
        {
            ConnectionContext? resolved = TryExtractConnectionContext(candidate);
            if (resolved is not null)
            {
                resolved.Source = ConnectionContextSource.ActiveEditor;
                resolved.IsFromActiveEditor = true;
                return resolved;
            }
        }

        return null;
    }

    private static ConnectionContext? TryResolveFromSqlEditorService()
    {
        try
        {
            Type? sqlEditorServiceType = FindLoadedType("Microsoft.SqlServer.Management.UI.VSIntegration.SSqlEditorService");
            if (sqlEditorServiceType is null)
            {
                return null;
            }

            object? sqlEditorService = Package.GetGlobalService(sqlEditorServiceType);
            if (sqlEditorService is null)
            {
                return null;
            }

            string? activeEditorMoniker = TryInvokeMember(sqlEditorService, "GetActiveEditorMoniker")?.ToString();
            if (!string.IsNullOrWhiteSpace(activeEditorMoniker))
            {
                ConnectionContext? fromSpecificEditor = TryBuildConnectionContext(
                    TryInvokeMember(sqlEditorService, "GetUIConnectionInfoForSpecificQueryEditor", activeEditorMoniker));
                if (fromSpecificEditor is not null)
                {
                    return fromSpecificEditor;
                }

                ConnectionContext? fromSpecificConnection = TryBuildConnectionContext(
                    TryInvokeMember(sqlEditorService, "GetConnectionForSpecificQueryEditor", activeEditorMoniker));
                if (fromSpecificConnection is not null)
                {
                    return fromSpecificConnection;
                }
            }

            ConnectionContext? currentConnection = TryBuildConnectionContext(
                TryInvokeMember(sqlEditorService, "GetCurrentConnection"));
            if (currentConnection is not null)
            {
                return currentConnection;
            }

            object? activeEditorDetails = TryInvokeMember(sqlEditorService, "GetActiveEditorDetails");
            string? activeDetailsMoniker = GetStringValue(activeEditorDetails, "Moniker");
            if (string.IsNullOrWhiteSpace(activeDetailsMoniker))
            {
                return null;
            }

            return TryBuildConnectionContext(
                TryInvokeMember(sqlEditorService, "GetConnectionForSpecificQueryEditor", activeDetailsMoniker));
        }
        catch
        {
            return null;
        }
    }

    private static ConnectionContext? TryResolveFromServiceCache()
    {
        try
        {
            Type? serviceCacheType = FindLoadedType("Microsoft.SqlServer.Management.UI.VSIntegration.ServiceCache");
            object? scriptFactory = serviceCacheType is null
                ? null
                : serviceCacheType.GetProperty("ScriptFactory", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);

            object? connectionInfo = scriptFactory is null
                ? null
                : TryGetPropertyValue(scriptFactory, "CurrentlyActiveWndConnectionInfo");

            ConnectionContext? directConnection = TryBuildConnectionContext(connectionInfo);
            if (directConnection is not null)
            {
                return directConnection;
            }

            object? uiConnectionInfo = TryGetPropertyValue(connectionInfo, "UIConnectionInfo");
            return TryBuildConnectionContext(uiConnectionInfo);
        }
        catch
        {
            return null;
        }
    }

    private static void AddDocumentPropertyCandidates(ICollection<object?> candidates, Document? document)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        object? properties = TryGetPropertyValue(document, "Properties");
        if (properties is null)
        {
            return;
        }

        foreach (string propertyName in CandidateDocumentPropertyNames)
        {
            try
            {
                object? property = TryInvokeMember(properties, "Item", propertyName);
                AddCandidate(candidates, TryGetPropertyValue(property, "Value"));
            }
            catch
            {
            }
        }
    }

    private static ConnectionContext? TryExtractConnectionContext(object? root)
    {
        if (root is null)
        {
            return null;
        }

        var queue = new Queue<(object Value, int Depth)>();
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        queue.Enqueue((root, 0));

        while (queue.Count > 0)
        {
            (object current, int depth) = queue.Dequeue();
            if (!visited.Add(current))
            {
                continue;
            }

            ConnectionContext? directMatch = TryBuildConnectionContext(current);
            if (directMatch is not null)
            {
                return directMatch;
            }

            if (depth >= 3)
            {
                continue;
            }

            foreach (string propertyName in CandidatePropertyNames)
            {
                object? child = TryGetPropertyValue(current, propertyName);
                if (child is not null)
                {
                    queue.Enqueue((child, depth + 1));
                }
            }

            foreach (PropertyInfo property in GetBrowsableProperties(current.GetType()))
            {
                if (!LooksRelevant(property.Name))
                {
                    continue;
                }

                object? child = TryGetPropertyValue(current, property);
                if (child is not null)
                {
                    queue.Enqueue((child, depth + 1));
                }
            }
        }

        return null;
    }

    private static ConnectionContext? TryBuildConnectionContext(object source)
    {
        if (source is DbConnection dbConnection)
        {
            ConnectionContext? fromDbConnection = TryBuildFromDbConnection(dbConnection);
            if (fromDbConnection is not null)
            {
                return fromDbConnection;
            }
        }

        object? uiConnectionInfo = TryGetPropertyValue(source, "UIConnectionInfo");
        if (uiConnectionInfo is not null)
        {
            ConnectionContext? nested = TryBuildConnectionContext(uiConnectionInfo);
            if (nested is not null)
            {
                return nested;
            }
        }

        string? connectionString = GetStringValue(source, "ConnectionString", "DisplayConnectionString");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            ConnectionContext? fromConnectionString = TryBuildFromConnectionString(connectionString, source);
            if (fromConnectionString is not null)
            {
                return fromConnectionString;
            }
        }

        string? serverName = GetStringValue(source, "ServerName", "Server", "DataSource", "InstanceName");
        string? databaseName = GetStringValue(source, "DatabaseName", "Database", "InitialCatalog");
        databaseName ??= TryGetDatabaseName(source);

        if (string.IsNullOrWhiteSpace(serverName) || string.IsNullOrWhiteSpace(databaseName))
        {
            return null;
        }

        bool integratedSecurity = GetBoolValue(source, "IntegratedSecurity", "UseIntegratedSecurity", "WindowsAuthentication");
        bool loginSecure = GetBoolValue(source, "LoginSecure");
        string? authenticationType = GetStringValue(source, "AuthenticationType", "AuthenticationMethod");
        string resolvedAuthenticationType = !string.IsNullOrWhiteSpace(authenticationType)
            ? authenticationType
            : integratedSecurity || loginSecure ? "Windows" : "Sql";

        return new ConnectionContext
        {
            ServerName = serverName,
            DatabaseName = databaseName,
            AuthenticationType = resolvedAuthenticationType,
            UserName = GetStringValue(source, "UserName", "User", "LoginName", "UserNameWithDomain")
        };
    }

    private static ConnectionContext? TryBuildFromConnectionString(string connectionString, object source)
    {
        try
        {
            var builder = new DbConnectionStringBuilder
            {
                ConnectionString = connectionString
            };

            string serverName = GetConnectionPart(builder, "Data Source", "Server", "Address", "Addr", "Network Address");
            string databaseName = GetConnectionPart(builder, "Initial Catalog", "Database");
            string userName = GetConnectionPart(builder, "User ID", "UID", "User");
            bool integratedSecurity = ParseIntegratedSecurity(builder);

            if (string.IsNullOrWhiteSpace(serverName) || string.IsNullOrWhiteSpace(databaseName))
            {
                return null;
            }

            string? authenticationType = GetStringValue(source, "AuthenticationType", "AuthenticationMethod");

            return new ConnectionContext
            {
                ServerName = serverName,
                DatabaseName = databaseName,
                AuthenticationType = !string.IsNullOrWhiteSpace(authenticationType)
                    ? authenticationType
                    : integratedSecurity ? "Windows" : "Sql",
                UserName = userName
            };
        }
        catch
        {
            try
            {
                var sqlBuilder = new SqlConnectionStringBuilder(connectionString);
                if (string.IsNullOrWhiteSpace(sqlBuilder.DataSource) || string.IsNullOrWhiteSpace(sqlBuilder.InitialCatalog))
                {
                    return null;
                }

                return new ConnectionContext
                {
                    ServerName = sqlBuilder.DataSource,
                    DatabaseName = sqlBuilder.InitialCatalog,
                    AuthenticationType = sqlBuilder.IntegratedSecurity ? "Windows" : "Sql",
                    UserName = sqlBuilder.UserID
                };
            }
            catch
            {
                return null;
            }
        }
    }

    private static ConnectionContext? TryBuildFromDbConnection(DbConnection dbConnection)
    {
        try
        {
            string serverName = string.Empty;
            string databaseName = string.Empty;

            if (dbConnection is SqlConnection sqlConnection)
            {
                serverName = sqlConnection.DataSource;
                databaseName = sqlConnection.Database;
            }
            else
            {
                serverName = GetStringValue(dbConnection, "DataSource", "Server", "ServerName") ?? string.Empty;
                databaseName = GetStringValue(dbConnection, "Database", "InitialCatalog") ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(serverName) || string.IsNullOrWhiteSpace(databaseName))
            {
                return null;
            }

            string connectionString = GetStringValue(dbConnection, "ConnectionString") ?? string.Empty;
            ConnectionContext? parsed = string.IsNullOrWhiteSpace(connectionString)
                ? null
                : TryBuildFromConnectionString(connectionString, dbConnection);
            if (parsed is not null)
            {
                if (string.IsNullOrWhiteSpace(parsed.ServerName))
                {
                    parsed.ServerName = serverName;
                }

                if (string.IsNullOrWhiteSpace(parsed.DatabaseName))
                {
                    parsed.DatabaseName = databaseName;
                }

                return parsed;
            }

            return new ConnectionContext
            {
                ServerName = serverName,
                DatabaseName = databaseName,
                AuthenticationType = "Sql",
                UserName = GetStringValue(dbConnection, "UserName")
            };
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetDatabaseName(object source)
    {
        object? advancedOptions = TryGetPropertyValue(source, "AdvancedOptions");
        string? fromAdvanced = TryGetDatabaseFromNameValueCollection(advancedOptions);
        if (!string.IsNullOrWhiteSpace(fromAdvanced))
        {
            return fromAdvanced;
        }

        string? otherParams = GetStringValue(source, "OtherParams");
        return ParseValueFromKeyValueText(otherParams, "database", "initial catalog");
    }

    private static string? TryGetDatabaseFromNameValueCollection(object? source)
    {
        if (source is null)
        {
            return null;
        }

        string? value = ParseValueFromKeyValueText(
            TryInvokeMember(source, "ToString")?.ToString(),
            "database",
            "initial catalog");
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        foreach (string key in DatabaseKeyCandidates)
        {
            object? item = TryInvokeMember(source, "Get", key)
                ?? TryInvokeMember(source, "get_Item", key);
            if (item is null)
            {
                continue;
            }

            string text = item.ToString() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return null;
    }

    private static string? ParseValueFromKeyValueText(string? text, params string[] keys)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string[] pairs = text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string pair in pairs)
        {
            int equalsIndex = pair.IndexOf('=');
            if (equalsIndex <= 0)
            {
                continue;
            }

            string key = pair.Substring(0, equalsIndex).Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            foreach (string candidate in keys)
            {
                if (!key.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string value = pair.Substring(equalsIndex + 1).Trim();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        return null;
    }

    private static string GetConnectionPart(DbConnectionStringBuilder builder, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (builder.TryGetValue(key, out object? value) && value is not null)
            {
                string text = value.ToString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return string.Empty;
    }

    private static bool ParseIntegratedSecurity(DbConnectionStringBuilder builder)
    {
        string value = GetConnectionPart(builder, "Integrated Security", "Trusted_Connection");
        return value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("sspi", StringComparison.OrdinalIgnoreCase)
            || value.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetStringValue(object source, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            object? value = TryGetPropertyValue(source, propertyName);
            if (value is null)
            {
                continue;
            }

            string text = value.ToString() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return null;
    }

    private static bool GetBoolValue(object source, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            object? value = TryGetPropertyValue(source, propertyName);
            if (value is bool boolValue)
            {
                return boolValue;
            }

            if (value is not null && bool.TryParse(value.ToString(), out bool parsed))
            {
                return parsed;
            }
        }

        return false;
    }

    private static void AddCandidate(ICollection<object?> candidates, object? candidate)
    {
        if (candidate is not null)
        {
            candidates.Add(candidate);
        }
    }

    private static object? TryGetPropertyValue(object? source, string propertyName)
    {
        if (source is null)
        {
            return null;
        }

        try
        {
            PropertyInfo? property = source.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return property is null || property.GetIndexParameters().Length > 0
                ? null
                : property.GetValue(source);
        }
        catch
        {
            return null;
        }
    }

    private static object? TryGetPropertyValue(object source, PropertyInfo property)
    {
        try
        {
            return property.GetIndexParameters().Length > 0 ? null : property.GetValue(source);
        }
        catch
        {
            return null;
        }
    }

    private static Type? FindLoadedType(string fullName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type? type = assembly.GetType(fullName, throwOnError: false, ignoreCase: false);
            if (type is not null)
            {
                return type;
            }
        }

        return null;
    }

    private static object? TryInvokeMember(object source, string methodName, params object[] arguments)
    {
        try
        {
            return source.GetType().InvokeMember(
                methodName,
                BindingFlags.InvokeMethod | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                target: source,
                args: arguments);
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<PropertyInfo> GetBrowsableProperties(Type type)
    {
        return type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            ?? Array.Empty<PropertyInfo>();
    }

    private static bool LooksRelevant(string propertyName)
    {
        return propertyName.IndexOf("connection", StringComparison.OrdinalIgnoreCase) >= 0
            || propertyName.IndexOf("sql", StringComparison.OrdinalIgnoreCase) >= 0
            || propertyName.IndexOf("database", StringComparison.OrdinalIgnoreCase) >= 0
            || propertyName.IndexOf("editor", StringComparison.OrdinalIgnoreCase) >= 0
            || propertyName.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0
            || propertyName.IndexOf("document", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static readonly string[] CandidatePropertyNames =
    [
        "ConnectionInfo",
        "CurrentConnectionInfo",
        "CurrentlyActiveWndConnectionInfo",
        "SqlConnectionInfo",
        "UIConnectionInfo",
        "Connection",
        "ConnectionContext",
        "DatabaseConnection",
        "ScriptFactory",
        "SqlEditorControl",
        "TextEditorControl",
        "Document",
        "Window",
        "ActiveWindow",
        "ActiveDocument",
        "Object"
    ];

    private static readonly string[] CandidateDocumentPropertyNames =
    [
        "Connection",
        "ConnectionInfo",
        "CurrentConnectionInfo",
        "SqlConnectionInfo",
        "DatabaseConnection",
        "ServerName",
        "DatabaseName"
    ];

    private static readonly string[] DatabaseKeyCandidates =
    [
        "Database",
        "Initial Catalog"
    ];

    private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        public static ReferenceEqualityComparer Instance { get; } = new();

        public new bool Equals(object? x, object? y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
}
