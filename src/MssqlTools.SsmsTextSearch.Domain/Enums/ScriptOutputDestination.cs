namespace MssqlTools.SsmsTextSearch.Domain.Enums;

/// <summary>
/// Donde debe mostrarse o persistirse el texto generado (F0 decisión 4).
/// </summary>
public enum ScriptOutputDestination
{
    /// <summary>Archivo .sql en disco (ruta elegida al generar o guardar).</summary>
    SqlFile = 0,

    /// <summary>Solo en el área de texto de la ventana de la herramienta.</summary>
    ToolBuffer = 1,

    /// <summary>Nueva ventana de consulta en SSMS.</summary>
    SsmsQueryWindow = 2
}
