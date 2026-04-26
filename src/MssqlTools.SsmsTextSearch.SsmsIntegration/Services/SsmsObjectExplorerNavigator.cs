using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Services;

public sealed class SsmsObjectExplorerNavigator : IObjectExplorerNavigator
{
    public async Task<bool> TrySelectObjectAsync(
        ConnectionContext connection,
        SearchResultItem result,
        CancellationToken cancellationToken)
    {
        if (connection is null)
        {
            throw new ArgumentNullException(nameof(connection));
        }

        if (result is null)
        {
            throw new ArgumentNullException(nameof(result));
        }

        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        object? objectExplorerService = TryGetObjectExplorerService();
        if (objectExplorerService is null)
        {
            return false;
        }

        if (TrySelectObject(objectExplorerService, connection, result))
        {
            return true;
        }

        EnsureServerConnection(objectExplorerService, connection);

        return TrySelectObject(objectExplorerService, connection, result);
    }

    private static bool TrySelectObject(object objectExplorerService, ConnectionContext connection, SearchResultItem result)
    {
        foreach (string urn in BuildCandidateUrns(connection, result))
        {
            object? node = TryInvokeMember(objectExplorerService, "FindNode", urn);
            if (node is null)
            {
                continue;
            }

            if (TryInvokeMember(objectExplorerService, "SynchronizeTree", node) is not null)
            {
                return true;
            }

            return true;
        }

        return false;
    }

    private static void EnsureServerConnection(object objectExplorerService, ConnectionContext connection)
    {
        try
        {
            object? connectionInfo = CreateConnectionInfo(connection);
            if (connectionInfo is not null)
            {
                TryInvokeMember(objectExplorerService, "TryConnectToServer", connectionInfo);
                return;
            }

            if (!string.IsNullOrWhiteSpace(connection.ServerName))
            {
                TryInvokeMember(objectExplorerService, "TryConnectToServer", connection.ServerName);
            }
        }
        catch
        {
        }
    }

    private static object? TryGetObjectExplorerService()
    {
        try
        {
            Type? serviceCacheType = FindLoadedType("Microsoft.SqlServer.Management.UI.VSIntegration.ServiceCache");
            object? fromCache = serviceCacheType is null
                ? null
                : TryInvokeStaticMember(serviceCacheType, "GetObjectExplorer");
            if (fromCache is not null)
            {
                return fromCache;
            }

            object? fromProperty = serviceCacheType is null
                ? null
                : serviceCacheType.GetProperty("ObjectExplorer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
            if (fromProperty is not null)
            {
                return fromProperty;
            }

            Type? objectExplorerServiceType = FindLoadedType("Microsoft.SqlServer.Management.UI.VSIntegration.ObjectExplorer.IObjectExplorerService");
            return objectExplorerServiceType is null
                ? null
                : Package.GetGlobalService(objectExplorerServiceType);
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> BuildCandidateUrns(ConnectionContext connection, SearchResultItem result)
    {
        if (string.IsNullOrWhiteSpace(connection.ServerName)
            || string.IsNullOrWhiteSpace(connection.DatabaseName)
            || string.IsNullOrWhiteSpace(result.SchemaName)
            || string.IsNullOrWhiteSpace(result.ObjectName))
        {
            yield break;
        }

        string databaseName = EscapeUrnValue(connection.DatabaseName);
        string schemaName = EscapeUrnValue(result.SchemaName);
        string objectName = EscapeUrnValue(result.ObjectName);
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string serverCandidate in GetServerNameCandidates(connection.ServerName))
        {
            string serverName = EscapeUrnValue(serverCandidate);

            foreach (string urn in GetObjectUrnCandidates(serverName, databaseName, schemaName, objectName, result.ObjectType))
            {
                if (seen.Add(urn))
                {
                    yield return urn;
                }
            }
        }
    }

    private static object? CreateConnectionInfo(ConnectionContext connection)
    {
        Type? connectionInfoType = FindLoadedType("Microsoft.SqlServer.Management.Smo.RegSvrEnum.UIConnectionInfo");
        if (connectionInfoType is null)
        {
            return null;
        }

        object? connectionInfo;
        try
        {
            connectionInfo = Activator.CreateInstance(connectionInfoType);
        }
        catch
        {
            return null;
        }

        if (connectionInfo is null)
        {
            return null;
        }

        SetPropertyValue(connectionInfo, "ServerName", connection.ServerName);
        SetPropertyValue(connectionInfo, "DisplayName", connection.ConnectionDisplayName ?? connection.DisplayText);
        SetPropertyValue(connectionInfo, "PersistPassword", !string.IsNullOrWhiteSpace(connection.Password));

        bool useSqlAuthentication = !string.IsNullOrWhiteSpace(connection.UserName);
        SetPropertyValue(connectionInfo, "AuthenticationType", useSqlAuthentication ? 1 : 0);

        if (useSqlAuthentication)
        {
            SetPropertyValue(connectionInfo, "UserName", connection.UserName);
            SetPropertyValue(connectionInfo, "Password", connection.Password);
        }

        return connectionInfo;
    }

    private static IEnumerable<string> GetObjectTypeCandidates(string? objectType)
    {
        string normalized = (objectType ?? string.Empty).Trim().ToUpperInvariant();
        return normalized switch
        {
            "USER_TABLE" => ["Table"],
            "VIEW" => ["View"],
            "SQL_STORED_PROCEDURE" => ["StoredProcedure"],
            "SQL_SCALAR_FUNCTION" => ["UserDefinedFunction"],
            "SQL_INLINE_TABLE_VALUED_FUNCTION" => ["UserDefinedFunction"],
            "SQL_TABLE_VALUED_FUNCTION" => ["UserDefinedFunction"],
            "SQL_TRIGGER" => ["Trigger", "DatabaseDdlTrigger"],
            _ => ["Table", "View", "StoredProcedure", "UserDefinedFunction", "Trigger", "DatabaseDdlTrigger"]
        };
    }

    private static IEnumerable<string> GetObjectUrnCandidates(
        string serverName,
        string databaseName,
        string schemaName,
        string objectName,
        string? objectType)
    {
        string databaseRoot = $"Server[@Name='{serverName}']/Database[@Name='{databaseName}']";
        string normalized = (objectType ?? string.Empty).Trim().ToUpperInvariant();

        switch (normalized)
        {
            case "USER_TABLE":
                yield return $"{databaseRoot}/Table[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/TableFolder/Table[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Tables/Table[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "VIEW":
                yield return $"{databaseRoot}/View[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/ViewFolder/View[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Views/View[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "SQL_STORED_PROCEDURE":
                yield return $"{databaseRoot}/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/StoredProcedureFolder/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/StoredProcedureFolder/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "SQL_SCALAR_FUNCTION":
            case "SQL_INLINE_TABLE_VALUED_FUNCTION":
            case "SQL_TABLE_VALUED_FUNCTION":
                yield return $"{databaseRoot}/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/UserDefinedFunctionFolder/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/UserDefinedFunctionFolder/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "SQL_TRIGGER":
                yield return $"{databaseRoot}/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/TriggerFolder/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/DatabaseDdlTrigger[@Name='{objectName}']";
                yield return $"{databaseRoot}/DatabaseDdlTriggerFolder/DatabaseDdlTrigger[@Name='{objectName}']";
                yield break;
        }

        foreach (string typeName in GetObjectTypeCandidates(objectType))
        {
            yield return $"{databaseRoot}/{typeName}[@Name='{objectName}' and @Schema='{schemaName}']";
            yield return $"{databaseRoot}/{typeName}Folder/{typeName}[@Name='{objectName}' and @Schema='{schemaName}']";
            yield return $"{databaseRoot}/Programmability/{typeName}[@Name='{objectName}' and @Schema='{schemaName}']";
            yield return $"{databaseRoot}/Programmability/{typeName}Folder/{typeName}[@Name='{objectName}' and @Schema='{schemaName}']";
        }
    }

    private static IEnumerable<string> GetServerNameCandidates(string serverName)
    {
        if (string.IsNullOrWhiteSpace(serverName))
        {
            yield break;
        }

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string candidate in ExpandServerNameCandidates(serverName))
        {
            if (seen.Add(candidate))
            {
                yield return candidate;
            }
        }
    }

    private static IEnumerable<string> ExpandServerNameCandidates(string serverName)
    {
        string trimmed = serverName.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            yield break;
        }

        yield return trimmed;

        int protocolSeparatorIndex = trimmed.IndexOf(':');
        if (protocolSeparatorIndex > 0)
        {
            string withoutProtocol = trimmed.Substring(protocolSeparatorIndex + 1);
            if (!string.IsNullOrWhiteSpace(withoutProtocol))
            {
                yield return withoutProtocol;
            }
        }

        int portSeparatorIndex = trimmed.LastIndexOf(',');
        if (portSeparatorIndex > 0)
        {
            string withoutPort = trimmed.Substring(0, portSeparatorIndex);
            if (!string.IsNullOrWhiteSpace(withoutPort))
            {
                yield return withoutPort;
            }
        }

        if (trimmed == ".")
        {
            yield return "(local)";
            yield return "localhost";
            yield return Environment.MachineName;
            yield break;
        }

        if (string.Equals(trimmed, "(local)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            yield return ".";
            yield return Environment.MachineName;
            yield break;
        }

        if (trimmed.StartsWith(@".\", StringComparison.OrdinalIgnoreCase))
        {
            string instanceName = trimmed.Substring(2);
            yield return $@"(local)\{instanceName}";
            yield return $@"localhost\{instanceName}";
            yield return $@"{Environment.MachineName}\{instanceName}";
        }
        else if (trimmed.StartsWith(@"(local)\", StringComparison.OrdinalIgnoreCase))
        {
            string instanceName = trimmed.Substring("(local)\\".Length);
            yield return $@".\{instanceName}";
            yield return $@"localhost\{instanceName}";
            yield return $@"{Environment.MachineName}\{instanceName}";
        }
        else if (trimmed.StartsWith(@"localhost\", StringComparison.OrdinalIgnoreCase))
        {
            string instanceName = trimmed.Substring("localhost\\".Length);
            yield return $@".\{instanceName}";
            yield return $@"(local)\{instanceName}";
            yield return $@"{Environment.MachineName}\{instanceName}";
        }
    }

    private static string EscapeUrnValue(string value)
    {
        return value.Replace("'", "''");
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

    private static object? TryInvokeStaticMember(Type sourceType, string methodName, params object[] arguments)
    {
        try
        {
            return sourceType.InvokeMember(
                methodName,
                BindingFlags.InvokeMethod | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                target: null,
                args: arguments);
        }
        catch
        {
            return null;
        }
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

    private static void SetPropertyValue(object target, string propertyName, object? value)
    {
        try
        {
            PropertyInfo? property = target.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property is null || !property.CanWrite)
            {
                return;
            }

            property.SetValue(target, value);
        }
        catch
        {
        }
    }
}
