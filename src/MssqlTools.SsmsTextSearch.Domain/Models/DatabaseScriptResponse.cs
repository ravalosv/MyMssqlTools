using System.Collections.Generic;

namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class DatabaseScriptResponse
{
    public DatabaseScriptResponse(
        string scriptText,
        ConnectionContext connectionUsed,
        int selectedObjectCount,
        int dataTableCount,
        IReadOnlyList<string>? warnings = null)
    {
        ScriptText = scriptText;
        ConnectionUsed = connectionUsed;
        SelectedObjectCount = selectedObjectCount;
        DataTableCount = dataTableCount;
        Warnings = warnings ?? System.Array.Empty<string>();
    }

    public string ScriptText { get; }

    public ConnectionContext ConnectionUsed { get; }

    public int SelectedObjectCount { get; }

    public int DataTableCount { get; }

    public IReadOnlyList<string> Warnings { get; }
}
