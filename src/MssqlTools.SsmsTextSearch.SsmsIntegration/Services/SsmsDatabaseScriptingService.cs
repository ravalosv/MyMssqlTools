using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MssqlTools.SsmsTextSearch.Application.Abstractions;
using MssqlTools.SsmsTextSearch.Domain.Enums;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.SsmsIntegration.Services;

public sealed class SsmsDatabaseScriptingService : IDatabaseScriptService
{
    public Task<string> GenerateScriptAsync(DatabaseScriptRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => GenerateScriptCore(request, cancellationToken), cancellationToken);
    }

    private static string GenerateScriptCore(DatabaseScriptRequest request, CancellationToken cancellationToken)
    {
        if (request.Connection is null)
        {
            throw new InvalidOperationException("Debe seleccionar una conexion.");
        }

        if (request.SelectedObjects is null || request.SelectedObjects.Count == 0)
        {
            throw new InvalidOperationException("Debe seleccionar al menos un objeto.");
        }

        Type serverConnectionType = FindLoadedType("Microsoft.SqlServer.Management.Common.ServerConnection")
            ?? throw new InvalidOperationException("No fue posible localizar los componentes de scripting de SQL Server dentro de SSMS.");
        Type serverType = FindLoadedType("Microsoft.SqlServer.Management.Smo.Server")
            ?? throw new InvalidOperationException("No fue posible localizar el motor SMO de SQL Server.");
        Type urnType = FindLoadedType("Microsoft.SqlServer.Management.Sdk.Sfc.Urn")
            ?? throw new InvalidOperationException("No fue posible localizar el tipo URN de SMO.");
        Type scripterType = FindLoadedType("Microsoft.SqlServer.Management.Smo.Scripter")
            ?? throw new InvalidOperationException("No fue posible localizar el generador de scripts de SMO.");

        object serverConnection = CreateServerConnection(serverConnectionType, request.Connection);
        object server = CreateServer(serverType, serverConnection);
        string serverName = GetStringValue(server, "Name") ?? request.Connection.ServerName;
        string databaseName = request.Connection.DatabaseName;

        return request.GenerationMode switch
        {
            ScriptDatabaseGenerationMode.SchemaDdl => BuildSchemaDdlOnlyScript(
                request,
                scripterType,
                server,
                urnType,
                serverName,
                databaseName,
                cancellationToken),
            ScriptDatabaseGenerationMode.TableData => BuildTableDataOnlyScript(
                request,
                scripterType,
                server,
                urnType,
                serverName,
                databaseName,
                cancellationToken),
            _ => throw new InvalidOperationException("Modo de generacion no soportado.")
        };
    }

    private static string BuildSchemaDdlOnlyScript(
        DatabaseScriptRequest request,
        Type scripterType,
        object server,
        Type urnType,
        string serverName,
        string databaseName,
        CancellationToken cancellationToken)
    {
        var warnings = new List<string>();
        object[] schemaUrns = ResolveSelectedUrns(
            server,
            urnType,
            serverName,
            databaseName,
            request.SelectedObjects,
            warnings,
            includeOnlyTablesForData: false,
            cancellationToken);

        if (schemaUrns.Length == 0)
        {
            throw new InvalidOperationException("No fue posible resolver los objetos seleccionados para generar el script.");
        }

        string schemaScript = ScriptUrns(
            scripterType,
            server,
            urnType,
            schemaUrns,
            configureOptions: options =>
            {
                SetPropertyValue(options, "ScriptSchema", true);
                SetPropertyValue(options, "ScriptData", false);
                SetPropertyValue(options, "WithDependencies", true);
                SetPropertyValue(options, "ExtendedProperties", false);
                SetPropertyValue(options, "SchemaQualify", true);
                SetPropertyValue(options, "IncludeHeaders", true);
                SetPropertyValue(options, "Bindings", true);
                SetPropertyValue(options, "Indexes", true);
                SetPropertyValue(options, "DriAll", true);
                SetPropertyValue(options, "Triggers", true);
                SetPropertyValue(options, "Permissions", true);
                SetPropertyValue(options, "ScriptBatchTerminator", true);
                SetPropertyValue(options, "NoCommandTerminator", false);
            });

        var builder = new StringBuilder();
        builder.AppendLine($"-- DDL generado por MSSQL Tools para [{databaseName}] (SQL Server 2014+)");
        builder.AppendLine("-- Modo: solo esquema. Propiedades extendidas excluidas.");
        if (warnings.Count > 0)
        {
            builder.AppendLine("-- Advertencias:");
            foreach (string warning in warnings.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                builder.AppendLine($"-- {warning}");
            }
        }

        builder.AppendLine();
        builder.AppendLine("-- Esquema");
        builder.AppendLine(schemaScript.Trim());

        return builder.ToString().Trim();
    }

    private static string BuildTableDataOnlyScript(
        DatabaseScriptRequest request,
        Type scripterType,
        object server,
        Type urnType,
        string serverName,
        string databaseName,
        CancellationToken cancellationToken)
    {
        DatabaseScriptSelection[] dataSelections = request.SelectedObjects
            .Where(item => item.IncludeData && string.Equals(item.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (dataSelections.Length == 0)
        {
            throw new InvalidOperationException("En modo solo datos debe marcar al menos una tabla con la opcion de incluir datos.");
        }

        var warnings = new List<string>();
        object[] dataUrns = ResolveSelectedUrns(
            server,
            urnType,
            serverName,
            databaseName,
            dataSelections,
            warnings,
            includeOnlyTablesForData: true,
            cancellationToken);

        if (dataUrns.Length == 0)
        {
            throw new InvalidOperationException("No fue posible resolver las tablas seleccionadas para generar INSERT.");
        }

        string dataScript = ScriptUrns(
            scripterType,
            server,
            urnType,
            dataUrns,
            configureOptions: options =>
            {
                SetPropertyValue(options, "ScriptSchema", false);
                SetPropertyValue(options, "ScriptData", true);
                SetPropertyValue(options, "WithDependencies", false);
                SetPropertyValue(options, "ExtendedProperties", false);
                SetPropertyValue(options, "SchemaQualify", true);
                SetPropertyValue(options, "IncludeHeaders", true);
                SetPropertyValue(options, "ScriptBatchTerminator", true);
                SetPropertyValue(options, "NoCommandTerminator", false);
            });

        var builder = new StringBuilder();
        builder.AppendLine($"-- DML (INSERT) generado por MSSQL Tools para [{databaseName}] (SQL Server 2014+)");
        builder.AppendLine("-- Modo: solo datos. Ejecute antes el script DDL en el destino.");
        if (warnings.Count > 0)
        {
            builder.AppendLine("-- Advertencias:");
            foreach (string warning in warnings.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                builder.AppendLine($"-- {warning}");
            }
        }

        builder.AppendLine();
        builder.AppendLine("-- Datos");
        builder.AppendLine(dataScript.Trim());

        return builder.ToString().Trim();
    }

    private static object[] ResolveSelectedUrns(
        object server,
        Type urnType,
        string serverName,
        string databaseName,
        IReadOnlyList<DatabaseScriptSelection> selections,
        ICollection<string> warnings,
        bool includeOnlyTablesForData,
        CancellationToken cancellationToken)
    {
        var resolvedUrns = new List<object>();
        var seenUrns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (DatabaseScriptSelection selection in selections)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (includeOnlyTablesForData && !string.Equals(selection.ObjectTypeCode, "U", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            object? resolved = ResolveSingleUrn(server, urnType, serverName, databaseName, selection);
            if (resolved is null)
            {
                warnings.Add($"No se pudo resolver el objeto [{selection.SchemaName}].[{selection.ObjectName}] ({selection.ObjectTypeCode}).");
                continue;
            }

            string urnText = resolved.ToString() ?? string.Empty;
            if (seenUrns.Add(urnText))
            {
                resolvedUrns.Add(resolved);
            }
        }

        return resolvedUrns.ToArray();
    }

    private static object? ResolveSingleUrn(object server, Type urnType, string serverName, string databaseName, DatabaseScriptSelection selection)
    {
        foreach (string urnText in BuildUrnCandidates(serverName, databaseName, selection))
        {
            object? urn = CreateUrn(urnType, urnText);
            if (urn is null)
            {
                continue;
            }

            object? smoObject = TryInvokeMember(server, "GetSmoObject", urn);
            if (smoObject is null)
            {
                continue;
            }

            return TryGetPropertyValue(smoObject, "Urn") ?? urn;
        }

        return null;
    }

    private static IEnumerable<string> BuildUrnCandidates(string serverName, string databaseName, DatabaseScriptSelection selection)
    {
        string databaseRoot = $"Server[@Name='{EscapeUrnValue(serverName)}']/Database[@Name='{EscapeUrnValue(databaseName)}']";
        string schemaName = EscapeUrnValue(selection.SchemaName);
        string objectName = EscapeUrnValue(selection.ObjectName);
        string normalizedType = (selection.ObjectTypeCode ?? string.Empty).Trim().ToUpperInvariant();

        switch (normalizedType)
        {
            case "U":
                yield return $"{databaseRoot}/Table[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/TableFolder/Table[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "V":
                yield return $"{databaseRoot}/View[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/ViewFolder/View[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "P":
                yield return $"{databaseRoot}/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/StoredProcedureFolder/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/StoredProcedureFolder/StoredProcedure[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "FN":
            case "IF":
            case "TF":
                yield return $"{databaseRoot}/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/UserDefinedFunctionFolder/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/Programmability/UserDefinedFunctionFolder/UserDefinedFunction[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;

            case "TR":
                string? parentSchema = selection.ParentSchemaName;
                string? parentName = selection.ParentObjectName;
                if (!string.IsNullOrWhiteSpace(parentSchema) && !string.IsNullOrWhiteSpace(parentName))
                {
                    string escapedParentSchema = EscapeUrnValue(parentSchema);
                    string escapedParentName = EscapeUrnValue(parentName);
                    yield return $"{databaseRoot}/Table[@Name='{escapedParentName}' and @Schema='{escapedParentSchema}']/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                    yield return $"{databaseRoot}/View[@Name='{escapedParentName}' and @Schema='{escapedParentSchema}']/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                    yield return $"{databaseRoot}/TableFolder/Table[@Name='{escapedParentName}' and @Schema='{escapedParentSchema}']/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                    yield return $"{databaseRoot}/ViewFolder/View[@Name='{escapedParentName}' and @Schema='{escapedParentSchema}']/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                }

                yield return $"{databaseRoot}/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                yield return $"{databaseRoot}/TriggerFolder/Trigger[@Name='{objectName}' and @Schema='{schemaName}']";
                yield break;
        }
    }

    private static string ScriptUrns(Type scripterType, object server, Type urnType, object[] urns, Action<object> configureOptions)
    {
        object scripter = Activator.CreateInstance(scripterType, server)
            ?? throw new InvalidOperationException("No fue posible crear el motor de scripting.");
        object options = TryGetPropertyValue(scripter, "Options")
            ?? throw new InvalidOperationException("No fue posible configurar las opciones de scripting.");

        configureOptions(options);

        Array typedUrnArray = Array.CreateInstance(urnType, urns.Length);
        for (int i = 0; i < urns.Length; i++)
        {
            typedUrnArray.SetValue(urns[i], i);
        }

        object? result = TryInvokeMember(scripter, "Script", typedUrnArray);
        return ConvertScriptResultToText(result);
    }

    private static string ConvertScriptResultToText(object? result)
    {
        if (result is null)
        {
            return string.Empty;
        }

        if (result is string text)
        {
            return text;
        }

        if (result is IEnumerable enumerable)
        {
            var chunks = new List<string>();
            foreach (object? item in enumerable)
            {
                if (item is null)
                {
                    continue;
                }

                string chunk = item.ToString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(chunk))
                {
                    chunks.Add(chunk.TrimEnd());
                }
            }

            return string.Join(Environment.NewLine, chunks);
        }

        return result.ToString() ?? string.Empty;
    }

    private static object CreateServerConnection(Type serverConnectionType, ConnectionContext connection)
    {
        object serverConnection = Activator.CreateInstance(serverConnectionType, connection.ServerName)
            ?? throw new InvalidOperationException("No fue posible crear la conexion de scripting hacia SQL Server.");

        SetPropertyValue(serverConnection, "LoginSecure", connection.IsIntegratedSecurity());
        SetPropertyValue(serverConnection, "ServerInstance", connection.ServerName);
        SetPropertyValue(serverConnection, "DatabaseName", connection.DatabaseName);
        SetPropertyValue(serverConnection, "StatementTimeout", 0);

        if (!connection.IsIntegratedSecurity())
        {
            SetPropertyValue(serverConnection, "Login", connection.UserName ?? string.Empty);
            SetPropertyValue(serverConnection, "Password", connection.Password ?? string.Empty);
        }

        TryInvokeMember(serverConnection, "Connect");
        return serverConnection;
    }

    private static object CreateServer(Type serverType, object serverConnection)
    {
        return Activator.CreateInstance(serverType, serverConnection)
            ?? throw new InvalidOperationException("No fue posible crear el objeto servidor de SMO.");
    }

    private static object? CreateUrn(Type urnType, string urnText)
    {
        try
        {
            return Activator.CreateInstance(urnType, urnText);
        }
        catch
        {
            return null;
        }
    }

    private static string EscapeUrnValue(string value)
    {
        return value.Replace("'", "''");
    }

    private static string? GetStringValue(object source, string propertyName)
    {
        object? value = TryGetPropertyValue(source, propertyName);
        if (value is null)
        {
            return null;
        }

        string text = value.ToString() ?? string.Empty;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static object? TryGetPropertyValue(object? source, string propertyName)
    {
        if (source is null)
        {
            return null;
        }

        try
        {
            PropertyInfo? property = source.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return property is null || property.GetIndexParameters().Length > 0
                ? null
                : property.GetValue(source);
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
}
