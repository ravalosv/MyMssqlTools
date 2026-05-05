using System.Collections.Generic;
using MssqlTools.SsmsTextSearch.Domain.Enums;

namespace MssqlTools.SsmsTextSearch.Domain.Models;

public sealed class DatabaseScriptRequest
{
    public ConnectionContext? Connection { get; set; }

    public IReadOnlyList<DatabaseScriptSelection> SelectedObjects { get; set; } = System.Array.Empty<DatabaseScriptSelection>();

    /// <summary>Una corrida solo DDL o solo datos (F0).</summary>
    public ScriptDatabaseGenerationMode GenerationMode { get; set; } = ScriptDatabaseGenerationMode.SchemaDdl;
}
