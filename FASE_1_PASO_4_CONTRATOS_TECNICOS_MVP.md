# Fase 1 - Paso 4: Contratos Tecnicos Iniciales Del MVP

## 1. Objetivo

Definir los contratos tecnicos base del `MVP` para que la implementacion pueda comenzar con una estructura clara, desacoplada de `SSMS` y alineada con la arquitectura ya decidida.

## 2. Principios De Diseno

- la logica de negocio no debe depender de clases propias de `SSMS`
- la capa de UI no debe contener logica SQL
- la capa de integracion con `SSMS` solo debe resolver contexto y disparar flujos
- los modelos deben ser simples, serializables y faciles de probar

## 3. Modelos Base

### 3.1 `ConnectionContext`

Representa la conexion utilizable por la herramienta en un momento dado.

Campos sugeridos:

- `ServerName: string`
- `DatabaseName: string`
- `AuthenticationType: string`
- `UserName: string?`
- `ConnectionDisplayName: string?`
- `Source: ConnectionContextSource`
- `IsFromActiveEditor: bool`

### 3.2 `ConnectionContextSource`

Enum sugerido:

- `ActiveEditor`
- `SavedConnection`
- `Manual`

### 3.3 `SearchRequest`

Representa la solicitud de busqueda enviada por la UI al caso de uso.

Campos sugeridos:

- `SearchText: string`
- `Connection: ConnectionContext`
- `IncludeColumns: bool`
- `IncludeDefinitions: bool`
- `CaseSensitive: bool`
- `MaxResults: int?`

### 3.4 `SearchResultItem`

Representa una fila de resultado mostrada en la grilla.

Campos sugeridos:

- `MatchType: string`
- `ObjectType: string`
- `SchemaName: string`
- `ObjectName: string`
- `MatchText: string`
- `Location: string`
- `StatementText: string?`

### 3.5 `SearchResponse`

Representa la respuesta del caso de uso.

Campos sugeridos:

- `Items: IReadOnlyList<SearchResultItem>`
- `TotalCount: int`
- `ConnectionUsed: ConnectionContext`
- `Warnings: IReadOnlyList<string>`

## 4. Interfaces Base

### 4.1 `IConnectionContextResolver`

Responsabilidad:

- intentar resolver la conexion activa desde el host

Firma sugerida:

```csharp
public interface IConnectionContextResolver
{
    Task<ConnectionContext?> TryResolveAsync(CancellationToken cancellationToken);
}
```

### 4.2 `IConnectionContextProvider`

Responsabilidad:

- devolver un contexto de conexion utilizable, aplicando fallback si es necesario

Firma sugerida:

```csharp
public interface IConnectionContextProvider
{
    Task<ConnectionContext> GetCurrentAsync(CancellationToken cancellationToken);
}
```

### 4.3 `IDatabaseTextSearchService`

Responsabilidad:

- ejecutar la busqueda contra SQL Server y devolver resultados normalizados

Firma sugerida:

```csharp
public interface IDatabaseTextSearchService
{
    Task<IReadOnlyList<SearchResultItem>> SearchAsync(
        SearchRequest request,
        CancellationToken cancellationToken);
}
```

### 4.4 `ISearchDatabaseTextUseCase`

Responsabilidad:

- coordinar validaciones, acceso a datos y respuesta a la UI

Firma sugerida:

```csharp
public interface ISearchDatabaseTextUseCase
{
    Task<SearchResponse> ExecuteAsync(
        SearchRequest request,
        CancellationToken cancellationToken);
}
```

### 4.5 `IConnectionPersistenceService`

Responsabilidad:

- guardar y recuperar la ultima conexion valida usada por la herramienta

Firma sugerida:

```csharp
public interface IConnectionPersistenceService
{
    Task<ConnectionContext?> GetLastAsync(CancellationToken cancellationToken);
    Task SaveLastAsync(ConnectionContext context, CancellationToken cancellationToken);
}
```

## 5. Validaciones Minimas Del Caso De Uso

El caso de uso debe validar al menos:

- `SearchText` obligatorio
- longitud minima configurable, por ejemplo `2` o `3`
- `ConnectionContext` valido
- al menos un origen de busqueda habilitado:
  - columnas
  - definiciones

Mensajes minimos sugeridos:

- `Debe ingresar un texto a buscar.`
- `La conexion seleccionada no es valida.`
- `Debe habilitar al menos un tipo de busqueda.`

## 6. Flujo Entre Capas

1. La `tool window` solicita conexion actual al `IConnectionContextProvider`.
2. El usuario escribe el texto y ejecuta la busqueda.
3. La UI construye `SearchRequest`.
4. La UI llama al `ISearchDatabaseTextUseCase`.
5. El caso de uso valida la solicitud.
6. El caso de uso delega en `IDatabaseTextSearchService`.
7. El servicio ejecuta la consulta SQL y devuelve resultados.
8. El caso de uso compone `SearchResponse`.
9. La UI muestra la grilla y habilita acciones de copia.

## 7. Reglas Para `StatementText`

Dado que una solicitud previa definio que el usuario debe poder copiar la sentencia o definicion completa donde aparece la coincidencia, se establece lo siguiente:

- `StatementText` es parte del contrato desde el `MVP`
- para objetos definidos en `sys.sql_modules`, `StatementText` debe contener la definicion completa del objeto
- para coincidencias por columna, `StatementText` puede quedar vacio en la primera version o contener una representacion descriptiva del objeto

Nota:

si luego se desea extraer solo la sentencia exacta dentro de una definicion larga, eso debe tratarse como mejora posterior, porque aumenta la complejidad del parser de texto.

## 8. Reglas De Presentacion

La UI debe poder:

- mostrar `Items`
- indicar `TotalCount`
- informar `ConnectionUsed`
- mostrar advertencias si existen
- copiar `Location`
- copiar `StatementText`

## 9. Carpeta O Capa Recomendada Por Contrato

- `Domain`
  - `ConnectionContext`
  - `ConnectionContextSource`
  - `SearchRequest`
  - `SearchResultItem`
  - `SearchResponse`

- `Application`
  - `ISearchDatabaseTextUseCase`
  - `IConnectionContextProvider`
  - `IConnectionPersistenceService`

- `Infrastructure.SqlServer`
  - `IDatabaseTextSearchService`
  - implementacion SQL concreta

- `SsmsIntegration`
  - `IConnectionContextResolver`
  - implementacion basada en host

## 10. Pseudocodigo Del Caso De Uso

```csharp
public async Task<SearchResponse> ExecuteAsync(
    SearchRequest request,
    CancellationToken cancellationToken)
{
    Validate(request);

    var items = await _databaseTextSearchService.SearchAsync(request, cancellationToken);

    return new SearchResponse(
        items,
        items.Count,
        request.Connection,
        Array.Empty<string>());
}
```

## 11. Resultado Del Paso 4

Queda definido el contrato inicial para comenzar la implementacion del `MVP` con bajo acoplamiento al host y con soporte desde el inicio para:

- contexto de conexion
- busqueda por texto
- resultado tabular
- copia de definicion o sentencia completa

## 12. Siguiente Paso

El siguiente paso recomendado es definir la **estructura de la solucion y los nombres concretos de proyectos**, para pasar del analisis a la preparacion del desarrollo.
