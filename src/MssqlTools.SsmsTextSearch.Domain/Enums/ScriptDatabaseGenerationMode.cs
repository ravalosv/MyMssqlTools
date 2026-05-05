namespace MssqlTools.SsmsTextSearch.Domain.Enums;

/// <summary>
/// Tipo de contenido generado en una corrida. DDL y DML no se combinan en el mismo paso (F0).
/// </summary>
public enum ScriptDatabaseGenerationMode
{
    /// <summary>CREATE/ALTER de esquema (tablas, vistas, SP, funciones, triggers).</summary>
    SchemaDdl = 0,

    /// <summary>Solo INSERT de datos para tablas marcadas con IncludeData.</summary>
    TableData = 1
}
