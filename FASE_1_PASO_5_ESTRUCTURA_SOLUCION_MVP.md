# Fase 1 - Paso 5: Estructura De La Solucion Del MVP

## 1. Objetivo

Definir la estructura concreta de la solucion y los proyectos del `MVP`, respetando la arquitectura desacoplada ya acordada y evitando complejidad innecesaria en la primera version.

## 2. Criterios De Diseno

- mantener separacion clara entre dominio, aplicacion, infraestructura y host
- evitar capas extra que no aporten valor en el `MVP`
- permitir evolucionar a una extension mas completa sin rehacer la logica principal
- facilitar pruebas futuras aunque en la primera iteracion no se implementen aun

## 3. Nombre Sugerido De La Solucion

Se propone usar:

- `MssqlTools.SsmsTextSearch.sln`

Justificacion:

- refleja claramente el foco funcional del `MVP`
- permite agregar otras herramientas de `SSMS` en el futuro bajo el prefijo `MssqlTools`

## 4. Proyectos Sugeridos

### 4.1 `MssqlTools.SsmsTextSearch.Domain`

Responsabilidad:

- modelos de negocio
- enums
- objetos de respuesta y solicitud

Contenido esperado:

- `ConnectionContext`
- `ConnectionContextSource`
- `SearchRequest`
- `SearchResultItem`
- `SearchResponse`

Dependencias:

- ninguna

### 4.2 `MssqlTools.SsmsTextSearch.Application`

Responsabilidad:

- interfaces
- casos de uso
- validaciones de negocio
- coordinacion del flujo principal

Contenido esperado:

- `ISearchDatabaseTextUseCase`
- `SearchDatabaseTextUseCase`
- `IConnectionContextProvider`
- `IConnectionPersistenceService`
- `IDatabaseTextSearchService`

Dependencias:

- `Domain`

### 4.3 `MssqlTools.SsmsTextSearch.Infrastructure.SqlServer`

Responsabilidad:

- acceso a SQL Server
- ejecucion de consultas
- implementacion del servicio de busqueda
- persistencia simple de la ultima conexion si se decide guardar en archivo local o settings

Contenido esperado:

- `SqlServerDatabaseTextSearchService`
- `ConnectionPersistenceService`
- mapeadores o helpers de acceso a datos

Dependencias:

- `Application`
- `Domain`

### 4.4 `MssqlTools.SsmsTextSearch.UI`

Responsabilidad:

- componentes visuales reutilizables
- vista de busqueda
- grilla de resultados
- comandos de copiar

Contenido esperado:

- `SearchToolWindowControl`
- `SearchViewModel`
- modelos de presentacion si hacen falta

Dependencias:

- `Application`
- `Domain`

Nota:

si durante la implementacion resulta mas simple integrar la UI directamente en el proyecto host, podria evitarse este proyecto separado. Sin embargo, mantenerlo desde el inicio ayuda a no mezclar codigo visual con la capa de integracion.

### 4.5 `MssqlTools.SsmsTextSearch.SsmsIntegration`

Responsabilidad:

- `VSIX`
- registro del paquete
- comando para abrir la `tool window`
- integracion con el host `SSMS`
- resolucion de conexion activa si es posible

Contenido esperado:

- paquete de extension
- comando `OpenTextSearchToolWindowCommand`
- implementacion de `IConnectionContextResolver`

Dependencias:

- `Application`
- `Domain`
- `UI`

## 5. Dependencias Entre Proyectos

La direccion recomendada de dependencias es:

- `Domain` -> sin dependencias
- `Application` -> depende de `Domain`
- `Infrastructure.SqlServer` -> depende de `Application` y `Domain`
- `UI` -> depende de `Application` y `Domain`
- `SsmsIntegration` -> depende de `Application`, `Domain` y `UI`

## 6. Estructura De Carpetas Sugerida

```text
MssqlTools.SsmsTextSearch.sln
src/
  MssqlTools.SsmsTextSearch.Domain/
  MssqlTools.SsmsTextSearch.Application/
  MssqlTools.SsmsTextSearch.Infrastructure.SqlServer/
  MssqlTools.SsmsTextSearch.UI/
  MssqlTools.SsmsTextSearch.SsmsIntegration/
docs/
  GUIA_DESARROLLO_ADDIN_SSMS.md
  FASE_1_PASO_1_MODELO_EXTENSION_SSMS.md
  FASE_1_PASO_2_DECISION_UI_SSMS.md
  FASE_1_PASO_3_ESTRATEGIA_CONEXION_ACTIVA.md
  FASE_1_PASO_4_CONTRATOS_TECNICOS_MVP.md
  FASE_1_PASO_5_ESTRUCTURA_SOLUCION_MVP.md
```

## 7. Estructura Interna Recomendada Por Proyecto

### `Domain`

- `Models/`
- `Enums/`

### `Application`

- `Abstractions/`
- `UseCases/`
- `Validation/`

### `Infrastructure.SqlServer`

- `Services/`
- `Persistence/`
- `Queries/`
- `Mapping/`

### `UI`

- `Views/`
- `ViewModels/`
- `Commands/`

### `SsmsIntegration`

- `Commands/`
- `ToolWindows/`
- `Services/`
- `Package/`

## 8. Paquetes O Librerias Esperadas

Sin cerrar aun versiones exactas, la solucion probablemente necesitara:

- `Microsoft.Data.SqlClient`
- SDK de extensibilidad o componentes requeridos por el proyecto `VSIX`
- bibliotecas WPF propias del target elegido

## 9. Decisiones De Simplificacion Para El MVP

Para no sobredisenar la primera version:

- no se crea proyecto de pruebas todavia, salvo que luego se decida agregar uno puntual
- no se agrega capa de repositorios generica
- no se usa mediador ni patrones adicionales
- no se agrega base de datos local ni cache persistente compleja

## 10. Resultado Del Paso 5

Queda definida una solucion con cinco proyectos, suficientemente limpia para crecer y suficientemente simple para arrancar el `MVP` sin friccion innecesaria.

## 11. Siguiente Paso

El siguiente paso recomendado es definir la **consulta SQL base del buscador**, incluyendo:

- origenes a consultar
- columnas de salida
- reglas para poblar `StatementText`
- primeros filtros del `MVP`
