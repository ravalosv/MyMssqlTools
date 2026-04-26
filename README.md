# MSSQL Tools - SQL Text Search

Extension para `SQL Server Management Studio (SSMS)` que permite buscar texto en nombres de objetos, columnas y definiciones SQL dentro de la base de datos activa o mediante una conexion guardada.

## Descripcion

El proyecto implementa una herramienta integrada en `SSMS 21/22` para localizar coincidencias de texto dentro de objetos de `SQL Server` y presentar los resultados en una ventana tipo `ToolWindow`.

Casos de uso cubiertos actualmente:

- buscar por nombre de objeto
- buscar por nombre de columna
- buscar coincidencias dentro de definiciones `DDL`
- mostrar resultados tabulares con informacion util del objeto encontrado
- reutilizar la conexion activa de `SSMS` o una conexion guardada por el usuario
- preparar la base para navegacion futura hacia `Object Explorer`

## Caracteristicas

- integracion con `SSMS` mediante paquete `VSIX`
- menu en `Herramientas > Busqueda de texto SQL`
- interfaz `WPF` para ejecutar busquedas y revisar resultados
- soporte para:
  - tablas
  - vistas
  - procedimientos almacenados
  - funciones escalares
  - funciones con valor de tabla
  - triggers
- opcion para incluir columnas en la busqueda
- opcion para incluir definiciones SQL en la busqueda
- opcion de busqueda sensible a mayusculas/minusculas
- limite configurable de resultados
- persistencia local de conexiones usadas con proteccion de password mediante `DPAPI`

## Arquitectura

La solucion sigue una separacion por capas para desacoplar la integracion con `SSMS` de la logica de negocio y del acceso a datos:

- `MssqlTools.SsmsTextSearch.Domain`
  - modelos y enums del dominio
- `MssqlTools.SsmsTextSearch.Application`
  - contratos, validaciones y casos de uso
- `MssqlTools.SsmsTextSearch.Infrastructure.SqlServer`
  - consultas y acceso a `SQL Server`
- `MssqlTools.SsmsTextSearch.UI`
  - vistas y view models `WPF`
- `MssqlTools.SsmsTextSearch.SsmsIntegration`
  - empaquetado `VSIX`, comandos, `ToolWindow` e integracion con `SSMS`

## Estructura Del Repositorio

```text
src/
  MssqlTools.SsmsTextSearch.Domain/
  MssqlTools.SsmsTextSearch.Application/
  MssqlTools.SsmsTextSearch.Infrastructure.SqlServer/
  MssqlTools.SsmsTextSearch.UI/
  MssqlTools.SsmsTextSearch.SsmsIntegration/
MssqlTools.SsmsTextSearch.sln
```

## Stack Tecnologico

- `.NET Framework 4.8` para UI e integracion con `SSMS`
- `.NET Standard 2.0` para `Domain`, `Application` e `Infrastructure`
- `WPF` para la interfaz
- `Microsoft.Data.SqlClient` para la conexion a `SQL Server`
- `Microsoft.VisualStudio.SDK` y `Microsoft.VSSDK.BuildTools` para la extension

## Requisitos

- `Windows`
- `Visual Studio 2022` para abrir, restaurar y compilar la solucion
- `SSMS 21` o `SSMS 22` para instalar y ejecutar la extension
- `.NET Framework 4.8`
- acceso a una instancia de `SQL Server`

## Como Funciona

La extension intenta resolver primero la conexion activa del editor SQL dentro de `SSMS`. Si no la encuentra o si la autenticacion requiere datos que no estan disponibles, el usuario puede seleccionar o guardar una conexion manual.

La busqueda genera una consulta SQL parametrizada que combina distintas fuentes del sistema, principalmente:

- `sys.objects`
- `sys.schemas`
- `sys.columns`
- `sys.sql_modules`

Los resultados devuelven, entre otros, estos datos:

- tipo de coincidencia
- tipo de objeto
- esquema
- nombre del objeto
- texto coincidente
- ubicacion del objeto
- texto `DDL`
- texto `DML` sugerido o relacionado

## Compilacion

Desde `Visual Studio 2022`:

1. abrir `MssqlTools.SsmsTextSearch.sln`
2. restaurar los paquetes `NuGet` si el IDE lo solicita
3. compilar la solucion o, como minimo, el proyecto `MssqlTools.SsmsTextSearch.SsmsIntegration`

El artefacto principal de distribucion es un archivo `VSIX`.

## Instalacion En SSMS

1. cerrar todas las instancias de `SSMS`
2. ubicar el archivo `.vsix` generado por `MssqlTools.SsmsTextSearch.SsmsIntegration`
3. ejecutar el instalador del `VSIX`
4. confirmar que el instalador detecte `SSMS 21` o `SSMS 22`
5. completar la instalacion y volver a abrir `SSMS`

## Uso

1. abrir `SSMS`
2. ir a `Herramientas > Busqueda de texto SQL`
3. confirmar que se abra la ventana `MSSQL Text Search`
4. usar la conexion activa detectada o seleccionar/crear una conexion guardada
5. escribir el texto a buscar
6. ajustar opciones como columnas, definiciones, sensibilidad a mayusculas y limite de resultados
7. ejecutar la busqueda
8. revisar la grilla de resultados y el panel de detalle `DDL/DML`

## Persistencia Local

El historial de conexiones se guarda en:

`%LocalAppData%\MssqlTools.SsmsTextSearch\connections.xml`

Detalles importantes:

- se mantiene un historico de hasta `30` conexiones
- la password se protege con `DataProtectionScope.CurrentUser`
- la conexion usada mas recientemente tambien se conserva como referencia

## Estado Actual

El repositorio ya contiene:

- solucion estructurada por capas
- integracion con `SSMS` mediante `ToolWindow`
- comando de menu para abrir la herramienta
- logica de resolucion de conexion activa
- busqueda SQL parametrizada
- UI para ejecutar busquedas, revisar resultados y administrar conexiones guardadas
- integracion base para futura navegacion al objeto en `Object Explorer`

Posibles limitaciones a considerar:

- la resolucion de la conexion activa depende de APIs internas o refleccion sobre componentes de `SSMS`
- actualmente no puede seleccionar el objeto encontrado en `Object Explorer`
- la integracion necesaria para esa navegacion aun requiere validacion y ajustes segun la version del host y el tipo de objeto
- el comportamiento final debe validarse en instalaciones reales de `SSMS 21/22`

## Documentacion Relacionada

- `GUIA_DESARROLLO_ADDIN_SSMS.md`: guia funcional y tecnica del MVP
- `FASE_1_PASO_1_MODELO_EXTENSION_SSMS.md` a `FASE_1_PASO_5_ESTRUCTURA_SOLUCION_MVP.md`: decisiones tecnicas de la fase inicial
- `PRIMERA_PRUEBA_SSMS.md`: guia para la primera validacion del `VSIX` en `SSMS`

## Version Del Paquete

Segun el manifiesto actual del `VSIX`:

- identificador: `MssqlTools.SsmsTextSearch`
- nombre visible: `MSSQL Tools - SQL Text Search`
- version: `0.1.22`
- publisher: `ravalosv@gmail.com`

## Licencia

Este proyecto se distribuye bajo licencia `MIT`. Consulte el archivo `LICENSE` para el texto completo.
