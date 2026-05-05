# Plan de implementación: Script DataBase (DDL + DML, selección, orden por dependencias, transacciones)

## 1. Contexto y objetivo

La herramienta **Script DataBase** debe permitir generar scripts reproducibles que combinen:

- **DDL**: definición de objetos (tablas, vistas, procedimientos almacenados, funciones, triggers, etc.).
- **DML**: datos vía **INSERT** (u opciones equivalentes que el motor de scripting exponga) para tablas elegidas.

El usuario debe poder combinar **selección masiva** y **selección fina**:

- **Toda la base de datos** (objetos del catálogo soportado), o
- **Todas** las instancias de un **tipo** (tablas, vistas, procedimientos, funciones, triggers, etc.), o
- **Objeto a objeto** en la lista.

**Requisito avanzado:** el script debe emitirse en un **orden topológico** respecto a las dependencias, de modo que al ejecutarlo en una base vacía (o coherente con el escenario objetivo) no fallen por “objeto no existente” o por **orden de INSERT** que viole claves foráneas.

**Requisito de ejecución:** envolver la ejecución en **transacción(es)** orientadas a **todo o nada**, con límites claros documentados (ver sección 6).

Este documento define **fases iterables**; cada fase debe cerrarse con criterios de aceptación y, cuando aplique, pruebas manuales en SSMS.

---

## 2. Estado actual del código (punto de partida)

- Catálogo de objetos vía `SqlServerDatabaseObjectCatalogService` (`sys.objects`, triggers con padre).
- Generación vía `SsmsDatabaseScriptingService` (SMO por reflexión): bloque de esquema con `WithDependencies = true` y bloque opcional de datos (`ScriptData`) para tablas marcadas.
- `ScriptDatabaseViewModel` con lógica de conexión, carga de objetos, selección e `IncludeData`.
- **UI (XAML)** reducida a “paso conexión”; falta el paso de selección masiva/individual y botones de generación enlazados al code-behind existente.

El plan asume que primero se **completa la UI** y luego se refina el **motor de ordenación** y el **envoltorio transaccional**.

---

## 3. Alcance funcional por fases (resumen)

| Fase | Entrega principal |
|------|-------------------|
| F0 | ~~Decisiones de producto~~ **Cerrada** — ver sección 4 y `docs/decisions/20260427-script-database-f0-decisions.md`. |
| F1 | **Implementado (base):** UI con pasos conexion/objetos, presets masivos, modo DDL/DML, destino archivo|ventana|SSMS, pregunta dependencias (Si/No/Cancel), `GenerateScriptAsync` + `SsmsDatabaseScriptingService` por modo; pendiente refinamiento (filtro esquema, F2 dependencias reales). |
| F2 | Orden DDL determinista entre objetos **seleccionados** (grafo + orden topológico + fallback). |
| F3 | Orden DML (INSERT) según **FKs** entre tablas **seleccionadas con datos**. |
| F4 | Envoltorio `BEGIN TRY` / `TRAN` / `COMMIT` / `ROLLBACK` / `CATCH` y documentación de excepciones. |
| F5 | Endurecimiento: pruebas, mensajes de error, rendimiento, opciones avanzadas (opcional). |

---

## 4. Fase 0 — Decisiones y contrato del script (**CERRADA**)

Decisiones registradas también en `docs/decisions/20260427-script-database-f0-decisions.md`.

| # | Tema | Decisión |
|---|------|----------|
| 1 | Selección de objetos | **Toda la BD**, o **todas las tablas / vistas / SP / funciones / triggers** (etc.), o **objeto a objeto**. *(Decisión 1 revisada 2026-04-27; ver ADR.)* |
| 2 | Dependencias no marcadas | El sistema **pregunta** si se desean **incluir dependencias** aunque no estén seleccionadas explícitamente (sí/no antes de generar). |
| 3 | Versión SQL del script | **SQL Server 2014** como mínimo (`TRY/CATCH`, opciones de scripting alineadas a 2014). |
| 4 | DDL vs DML y destino | **No** DDL+DML en el mismo paso; **dos corridas** si se necesitan ambos. **Destino elegible:** (1) archivo `.sql`, (2) **memoria** (solo en la ventana de la herramienta), (3) **editor SSMS** (nueva ventana de consulta). Si el destino es archivo, DDL y DML van a **archivos separados** (una corrida cada uno). |

**Implícito en implementación**

- Transacción “todo o nada” (F4) aplica **por corrida** sobre el texto generado (mismo cuerpo vaya a archivo, a la ventana o al editor SSMS); el envoltorio TRY/TRAN se documenta según F4.
- Orden operativo documentado para usuarios: aplicar **primero** el script DDL; **después** el de DML (cuando corresponda).

**Criterios de aceptación F0**

- [x] Decisiones escritas en este documento y en ADR.
- [ ] Preguntas de la sección 13 resueltas o asumidas por defecto documentado.

**Pendiente de contrato detallado** (no bloquea codificar F1 si se asumen defaults en sección 13): formato de cabecera, `GO`, `SET XACT_ABORT ON`, y `docs/architecture/overview.md`.

---

## 5. Fase 1 — Completar la experiencia de usuario (selección y generación)

**Pasos**

1. **Asistente (wizard) de 6 pasos:** `WizardStep` 0 conexion, 1 DDL/DML, 2 objetos, 3 destino, 4 resumen + **Finalizar**, 5 resultado; barra de progreso (0–5) y pie de navegacion (`ScriptDatabaseToolWindowControl.xaml`).
   - **Acciones de selección masiva:** “Seleccionar toda la base de datos”, “Seleccionar todas las tablas”, “… todas las vistas”, “… todos los procedimientos”, “… todas las funciones”, “… todos los triggers” (alineado al catálogo v1). Deben actualizar `IsSelected` en la colección según el preset.
   - Lista o `DataGrid` enlazada a `VisibleObjects` para **marca objeto a objeto** y revisión del conjunto efectivo.
   - Casillas de **filtro de visualización** por tipo (`IncludeTables`, `IncludeViews`, …) y campo de texto (`ObjectFilterText`) para acotar la rejilla (no confundir con “seleccionar todas las X”: el preset marca selección; el filtro solo oculta filas si el diseño lo mantiene separado).
   - *(Opcional F1)* **Filtro por esquema** como refinamiento del catálogo o del alcance de “toda la BD”, si producto lo confirma (sección 13).
   - **Modo de generación** obligatorio: radio o similar — **Solo DDL** | **Solo DML** (mutuamente excluyente; en modo DML ocultar o deshabilitar opciones que no aplican excepto tablas con datos).
   - Acciones: seleccionar visibles / limpiar visibles; en modo DDL, mantener utilidades de datos desactivadas; en modo DML, foco en tablas e `IncludeData` / orden FK (F3).
   - Antes de generar: si aplica, **diálogo** “¿Incluir dependencias no seleccionadas?” (Sí/No) y, si Sí, mostrar resumen o conteo de objetos añadidos antes de confirmar.
2. **Destino del script** (decisión 4): controles para elegir **Archivo `.sql`**, **Memoria** (resultado en el `TextBox` de la herramienta, sin guardar), o **Editor SSMS** (abrir documento de texto / ventana de consulta con el script vía integración `SsmsIntegration` + DTE u API equivalente). Tras **Generar**, aplicar el destino elegido (escribir disco solo si corresponde).
3. Botones auxiliares: **Guardar como…** (cuando ya hay texto en memoria), **Copiar**, **Volver / Cambiar conexión**.
4. Mostrar contadores y mensajes de estado; si el destino fue archivo, indicar ruta; si fue editor SSMS, confirmar apertura.
5. Validaciones UX: conexión sin contraseña en SQL auth, ningún objeto seleccionado, modo DML sin tablas/datos, etc.
6. Ajustar `DatabaseScriptRequest` / use case / `SsmsDatabaseScriptingService` para **ScriptOutputKind** (DDL-only vs Data-only). El **destino** (archivo / memoria / editor) puede resolverse en la capa de integración o VM según diseño, sin mezclar DDL+DML en una invocación.

**Criterios de aceptación**

- Conexión → continuar → selección (presets y/o rejilla) → elegir **destino** → (pregunta dependencias si aplica) → generar **solo DDL** → según destino: archivo sin INSERT, o texto solo en ventana, o documento abierto en SSMS.
- Segunda corrida: **solo DML** → mismo flujo de destino; cuerpo solo INSERTs (orden F3 cuando exista), sin CREATE.
- Copiar / guardar desde memoria según sección 13 donde aplique.

---

## 6. Fase 2 — Orden correcto para DDL (entre objetos seleccionados)

**Idea central:** construir un **grafo dirigido** de dependencias entre los identificadores elegidos (esquema + nombre + tipo), usando metadatos del motor (no solo el orden en que SMO devuelve líneas sueltas).

**Pasos**

1. **Extraer dependencias en el servidor** (nueva consulta o servicio en `Infrastructure.SqlServer`), por ejemplo combinando:
   - `sys.sql_expression_dependencies` (referencias entre módulos),
   - relaciones de **tablas** vía `sys.foreign_keys` (tabla referenciada → tabla referenciadora: la referenciada debe crearse antes o al menos el orden de ALTER/CREATE debe ser coherente; para script de **creación** completo suele ordenarse: padre antes que hijo en FK para tablas, y para vistas/procs: objeto referenciado antes que el que referencia),
   - reglas especiales para **triggers** (dependen de la tabla/vista padre ya definida en el script).
2. **Normalizar nodos** al mismo modelo que usa `DatabaseScriptSelection` / descriptor (tipo `U`, `V`, `P`, …).
3. **Orden topológico** (Kahn o DFS con detección de ciclos). Si hay ciclo (p. ej. dependencias mutuas), **documentar estrategia**: advertencia en cabecera + orden estable por tipo/nombre como desempate, o exclusión con mensaje claro.
4. **Integración con SMO:**
   - Opción A: seguir generando por objeto (o por lote) pero **iterando en el orden calculado**, concatenando resultados.
   - Opción B: donde SMO ya respete dependencias al scriptar un conjunto, usar ese resultado pero **reordenar** las unidades lógicas (más trabajo de parsing); en general **Opción A** es más controlable.
5. Ajustar `SsmsDatabaseScriptingService` (o un nuevo `OrderedDatabaseScriptComposer`) para que el flujo sea: *ordenar selección DDL* → *generar en ese orden*.

**Criterios de aceptación**

- Caso de prueba manual: BD de ejemplo con tabla A, tabla B con FK a A, vista sobre B; orden en script: A antes que B antes que la vista (ajustar según convención documentada).
- Script generado para subconjunto no incluye objetos no seleccionados **salvo** que el usuario responda **Sí** al diálogo de dependencias (F0); en ese caso la lista efectiva incluye el cierre transitivo acordado en F2 (definir en sección 13 el alcance: solo metadatos referenciados vs también datos).

---

## 7. Fase 3 — Orden correcto para DML (INSERT entre tablas con datos)

**Pasos**

1. Entre tablas con `IncludeData = true`, construir grafo **solo de FKs** (`sys.foreign_keys`): arista **hijo → padre** para orden de INSERT (**padre antes que hijo**).
2. Orden topológico; manejar ciclos (pocas FKs recíprocas): advertencia + sugerencia (desactivar FK temporalmente **no** es objetivo inicial salvo decisión explícita).
3. La corrida **solo DML** es un archivo independiente (F0); el orden de INSERT es solo dentro de ese archivo. Asume que el DDL ya se aplicó en destino.
4. Si una tabla con datos no existe en destino o el usuario no aplicó antes el DDL: **advertencia** en cabecera del script DML y/o validación opcional (definir en sección 13).

**Criterios de aceptación**

- BD con cadena de FKs de 3 niveles: los INSERT aparecen en orden válido.
- Tabla sin FKs puede ir en cualquier posición coherente con el orden topológico.

---

## 8. Fase 4 — Transacciones (todo o nada)

**Pasos**

1. Generar plantilla alrededor del cuerpo:
   - `SET XACT_ABORT ON;`
   - `BEGIN TRY`
   - `BEGIN TRANSACTION;`
   - *script DDL/DML ya terminado en lotes válidos*
   - `COMMIT TRANSACTION;`
   - `END TRY` / `BEGIN CATCH` / `IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;` / `THROW` o `RAISERROR` con contexto.
2. **Compatibilidad con `GO`:** el separador `GO` no es T-SQL; SSMS lo interpreta. Decidir si el script usa **solo** `BEGIN TRAN` sin `GO` dentro del bloque transaccional, o divide en **varios lotes** y entonces la “atomicidad” es por lote, no global. **Recomendación inicial:** minimizar `GO` dentro de la transacción o documentar que la atomicidad real es “un solo lote” si se pega todo de una vez.
3. Listar en documentación **DDL que invalida transacciones multi-lote** o casos extremos (versiones, operaciones que hacen commit implícito).

**Criterios de aceptación**

- Ejecución intencional fallida (p. ej. segundo objeto inválido) deja la BD sin aplicar el bloque según la semántica acordada en F0/F4.
- Documento de limitaciones actualizado.

---

## 9. Fase 5 — Endurecimiento y extras (iteración final)

**Pasos**

1. Pruebas con bases grandes: tiempo de carga de dependencias, cancelación (`CancellationToken`).
2. Mensajes de advertencia agregados al script (objetos no resueltos, ciclos, tablas con datos sin DDL).
3. Tres destinos (F0 decisión 4) deben estar **soportados** en producto; pruebas de regresión por destino (archivo, memoria, editor SSMS).
4. Tests automatizados donde sea viable: orden topológico puro en proyecto de biblioteca (sin SMO), con grafos sintéticos.

**Criterios de aceptación**

- Lista de casos de prueba manual cubiertos.
- Sin regresiones en la ventana de búsqueda de texto existente.

---

## 10. Orden sugerido de iteración en el equipo

1. Cerrar **F0** (respuestas a preguntas).
2. Implementar **F1** (desbloquea validación end-to-end).
3. **F2** + **F3** en paralelo solo si hay dos frentes; si no, F2 antes que F3.
4. **F4** cuando el cuerpo del script sea estable.
5. **F5** continuo.

---

## 11. Preguntas F0 — estado

Respondidas: ver sección 4 y ADR `docs/decisions/20260427-script-database-f0-decisions.md`.

---

## 13. Preguntas pendientes para iniciar implementación (F1)

Estas no revierten F0; definen UX y contratos finos.

1. **Filtro por esquema (opcional):** ¿Se mantiene como refinamiento además de los presets “toda la BD / por tipo / objeto a objeto”? Si sí: ¿**multi-select** de esquemas, un combo, o “todos excepto sistema”? ¿`sys` / `INFORMATION_SCHEMA` siempre fuera del catálogo?
2. **Dependencias (diálogo Sí):** ¿cierre **transitivo** completo hasta no quedar referencias externas al conjunto, o solo **primer nivel**? ¿Las dependencias añadidas son siempre **solo DDL** en la corrida DDL, o puede añadirse también tabla para datos en una corrida DML (probablemente no, por F0)?
3. **Si el usuario responde No a dependencias** y la selección es inconsistente (vista sin tablas base): ¿**bloquear** generación con mensaje, o generar con **advertencias** en cabecera del script?
4. **Archivo (detalle):** cuando el destino es disco, ¿“Guardar como” solo al generar, o también desde memoria? ¿Nombre sugerido y **UTF-8 con BOM**? *(Destino memoria / editor SSMS ya fijados en decisión 4; aquí solo finos de archivo.)*
5. **v1 de catálogo:** ¿Excluimos explícitamente sinónimos, CLR, XML schema collections, etc., con texto “no soportado en v1”?
6. **Transacción + `GO`:** ¿Aceptamos para SQL 2014 que el envoltorio TRY/TRAN rodee un script que aún contenga `GO` insertados por SMO (atomicidad por lote al ejecutar en SSMS), o se exige post-proceso para reducir `GO` dentro del TRY?

---

## 12. Referencias de implementación en repo (para enlazar código en iteraciones posteriores)

- UI: `ScriptDatabaseToolWindowControl.xaml` / `.xaml.cs`
- VM: `ScriptDatabaseViewModel.cs`
- Scripting SMO: `SsmsDatabaseScriptingService.cs`
- Catálogo: `SqlServerDatabaseObjectCatalogService.cs`
- Casos de uso: `GenerateDatabaseScriptUseCase.cs`, `GetDatabaseObjectsUseCase.cs`

Cuando se cierre cada fase, actualizar `docs/architecture/overview.md` y, si cambian contratos de dominio, `docs/architecture/api-contracts.md` (o el archivo de contratos que use el repositorio).
