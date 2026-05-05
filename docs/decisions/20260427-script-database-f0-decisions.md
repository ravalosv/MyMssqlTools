# ADR: Decisiones F0 — Script DataBase (filtros, dependencias, SQL 2014, DDL/DML separados)

**Fecha:** 2026-04-27  
**Estado:** Aceptado (F0 cerrado; decisiones 1 y 4 actualizadas 2026-04-27)

## Contexto

La herramienta Script DataBase requiere reglas de producto claras antes de implementar orden por dependencias, transacciones y **destino del script generado**.

## Decisiones

1. **Modos de selección de objetos** *(ajustada respecto al borrador inicial de “filtro por esquema” como decisión única)*  
   El usuario debe poder elegir **una** de estas estrategias (complementarias con la rejilla de objetos):

   - **Toda la base de datos:** incluir todos los objetos del catálogo soportado (p. ej. usuario / no `ms_shipped`, según reglas de v1).
   - **Por tipo:** incluir **todas las tablas**, o **todas las vistas**, o **todos los procedimientos almacenados**, o **todas las funciones**, o **todos los triggers**, etc. (cada categoría como acción de selección masiva).
   - **Objeto a objeto:** marcar o desmarcar individualmente en la lista, sin depender solo de los presets anteriores.

   Los presets masivos deben traducirse en la misma lista efectiva de selección que usa la generación (ordenación y dependencias operan sobre ese conjunto). Un **refinamiento por esquema** (si se mantiene como requisito de producto) se define en F1 como capa opcional sobre el catálogo visible o sobre el alcance de “toda la BD”; no sustituye los tres modos anteriores.

2. **Dependencias no seleccionadas**  
   El sistema debe **preguntar** al usuario si desea **incluir dependencias** aunque no se hayan seleccionado explícitamente (comportamiento confirmado explícitamente frente a autoinclusión silenciosa).

3. **Versión objetivo del script**  
   Compatibilidad mínima del T-SQL / opciones generadas: **SQL Server 2014**.

4. **DDL y DML en pasos distintos; destino del script elegible**  
   - No se permite generar **DDL y DML en el mismo paso** de generación.  
   - Cada corrida produce **un solo tipo** de contenido (DDL **o** DML). Si se necesitan ambos, el usuario **ejecuta el proceso dos veces** (una para DDL, otra para DML).  
   - Cada generación debe permitir elegir el **destino del script** (mutuamente excluyente o con prioridad clara en UX, según F1):  
     1. **Archivo `.sql`** en disco (ruta elegida por el usuario, p. ej. diálogo “Guardar como”).  
     2. **En memoria:** resultado solo en el **área de la herramienta** (buffer de texto de la ventana), sin persistir a disco hasta que el usuario decida guardar o copiar.  
     3. **Editor propio de SSMS:** abrir el texto generado en una **ventana de consulta** nueva (u hoja de script) integrada en SSMS, para editar o ejecutar desde el host.  
   - Regla de persistencia: cuando el destino es **archivo**, DDL y DML siguen yendo a **archivos distintos** en las dos corridas respectivas (no un solo archivo mezclado).

## Consecuencias

- La UI y el modelo de generación deben exponer un **modo de generación** explícito: solo DDL o solo DML (mutuamente excluyente en una corrida).
- La UI debe exponer el **destino del script** (archivo / memoria en ventana / editor SSMS) antes o al generar, según diseño F1.
- La integración “editor SSMS” implica uso de APIs del host (DTE / `EnvDTE` / servicios de documentos) desde el proyecto `SsmsIntegration`; no basta con solo el control WPF.
- El flujo de “incluir dependencias” debe combinar con el grafo de ordenación (F2/F3) y con la lista final de objetos a scriptar.
- La documentación de usuario debe dejar claro el orden operativo recomendado: **primero DDL**, aplicar en destino, **luego DML** (cuando aplique).
- Detalles de UX pendientes (cómo se combinan presets con la rejilla, texto del diálogo de dependencias, convención de nombres de archivo al guardar desde “memoria”, filtro por esquema si aplica) se cierran en iteración inmediata sin revertir las decisiones 2–4.
