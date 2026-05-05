# MSSQL Tools — Resumen de arquitectura

## Extension SSMS (MssqlTools.SsmsTextSearch)

- **Text search:** búsqueda de texto sobre la conexión activa u conexiones guardadas.
- **Script DataBase (F1):** asistente en **6 pasos** (`WizardStep` 0–5 en `ScriptDatabaseViewModel`): (1) conexión, (2) modo DDL o DML, (3) objetos, (4) destino del script, (5) resumen y **Finalizar**, (6) resultado / vista previa. Generación **solo DDL** o **solo DML** por corrida (`ScriptDatabaseGenerationMode`). Salida: **archivo .sql**, **memoria en la herramienta** o **nueva ventana de consulta SSMS** (`ScriptOutputDestination` + `SsmsScriptTextPresentationService`).

## Capas

| Proyecto | Rol |
|----------|-----|
| Domain | Modelos (`DatabaseScriptRequest`, enums de modo/destino). |
| Application | Casos de uso (`GenerateDatabaseScriptUseCase`) y abstracciones (`IDatabaseScriptService`, `IScriptTextPresentationService`). |
| Infrastructure.SqlServer | Catálogo de objetos (`SqlServerDatabaseObjectCatalogService`). |
| UI (WPF) | `ScriptDatabaseToolWindowControl`, `ScriptDatabaseViewModel`. |
| SsmsIntegration | SMO vía reflexión (`SsmsDatabaseScriptingService`), apertura de editor (`SsmsScriptTextPresentationService`), `TextSearchPackage`, comandos de menú. |

## Dependencias de scripting

La pregunta por **incluir dependencias** está en UI; la expansión automática del conjunto de objetos está planificada en F2 (grafo + orden topológico).
