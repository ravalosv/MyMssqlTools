# Fase 1 - Paso 3: Estrategia Para La Conexion Activa

## 1. Objetivo

Definir como la herramienta intentara obtener la conexion activa del editor SQL actual dentro de `SSMS 21/22`, y establecer un mecanismo de fallback confiable para el `MVP`.

## 2. Hallazgos

### 2.1 Soporte historico y tecnico

- Existen tipos y componentes historicamente asociados al editor SQL de `SSMS`, como `SqlScriptEditorControl` y `CurrentlyActiveWndConnectionInfo`.
- Eso sugiere que internamente el host maneja informacion de conexion ligada a la ventana activa.
- Sin embargo, Microsoft sigue indicando que la extensibilidad de terceros en `SSMS` no tiene soporte oficial completo ni APIs documentadas de manera estable para este tipo de integracion.

### 2.2 Riesgo real

- El problema no es conectarse a SQL Server, sino obtener de forma confiable el contexto de la ventana SQL que el usuario tiene activa.
- Incluso si algunas clases existen, no se debe asumir que sean estables, publicas o seguras para una integracion de terceros.
- Basar el `MVP` completo en esa lectura haria el proyecto mas fragil de lo necesario.

## 3. Decision Tecnica

La conexion activa del editor se tratara como una **optimizacion del flujo**, no como una dependencia obligatoria del `MVP`.

## 4. Estrategia Recomendada

### Nivel 1. Contexto activo preferido

La extension intentara detectar:

- servidor activo
- base de datos activa
- tipo de documento activo

Esta deteccion solo se utilizara si:

- el documento activo corresponde a una ventana SQL
- la informacion de conexion se puede leer de forma consistente

### Nivel 2. Fallback controlado

Si no se puede resolver el contexto activo, la herramienta debe seguir funcionando con alguna de estas opciones:

- seleccionar una conexion conocida
- elegir servidor y base manualmente
- reutilizar la ultima conexion valida usada por la herramienta

### Nivel 3. Fallback minimo garantizado

Si no existe una conexion previa:

- mostrar un formulario simple para capturar servidor, base de datos y autenticacion
- validar la conexion antes de habilitar la busqueda

## 5. Flujo De Resolucion De Conexion

1. Abrir la `tool window`.
2. Detectar si el documento activo es un editor SQL.
3. Intentar leer el contexto de conexion del documento activo.
4. Si la lectura es valida, usar ese contexto automaticamente.
5. Si la lectura falla, intentar cargar la ultima conexion valida guardada por la herramienta.
6. Si no existe una conexion valida, solicitar seleccion o ingreso manual.

## 6. Reglas Del MVP

- la herramienta nunca debe quedar inutilizable por no poder leer la conexion activa
- la busqueda debe poder ejecutarse aunque el editor activo no entregue contexto
- la UI debe informar claramente que se esta usando la conexion activa o una conexion manual
- la seleccion manual debe ser simple y rapida

## 7. Datos Minimos Del Contexto

Para ejecutar el buscador, el contexto debe resolver como minimo:

- `ServerName`
- `DatabaseName`
- `AuthenticationType`

Opcionalmente puede capturar:

- `UserName`
- `ConnectionDisplayName`
- `Source` con valores como `ActiveEditor`, `SavedConnection` o `Manual`

## 8. Modelo Sugerido

### `ConnectionContext`

- `ServerName`
- `DatabaseName`
- `AuthenticationType`
- `UserName`
- `Source`
- `IsFromActiveEditor`

### `IConnectionContextResolver`

Responsabilidad:

- intentar resolver la conexion activa desde `SSMS`

### `IConnectionContextProvider`

Responsabilidad:

- entregar una conexion utilizable, aplicando fallback si el resolver no puede obtener la activa

## 9. Comportamiento Visual Recomendado

La `tool window` debe mostrar arriba de la busqueda una banda de contexto, por ejemplo:

- `Conexion activa: SERVIDOR_X / BaseDeDatosY`
- o `Conexion manual: SERVIDOR_X / BaseDeDatosY`

Y debe permitir una accion como:

- `Cambiar conexion`

## 10. Criterio De Implementacion

Para la primera version:

- se implementa la abstraccion de resolucion de contexto
- se intenta resolver la conexion activa
- si falla, se usa inmediatamente el fallback

No se intentara forzar integraciones complejas ni dependencias con APIs internas no validadas si eso retrasa el `MVP`.

## 11. Validacion Manual Esperada

El paso quedara correctamente implementado si se puede demostrar alguno de estos escenarios:

- escenario ideal: la ventana detecta automaticamente servidor y base desde el editor activo
- escenario aceptable: la deteccion falla pero la herramienta permite elegir o recordar una conexion y continuar

## 12. Resultado Del Paso 3

Queda definida esta politica:

- `Active connection if possible`
- `Manual or saved connection if necessary`
- `MVP must not depend on undocumented editor integration`

## 13. Siguiente Paso

El siguiente paso de la fase 1 debe ser definir el **contrato tecnico del contexto de conexion y del caso de uso inicial**, para que la implementacion ya pueda arrancar sin depender del host.

## 14. Referencias

- FAQ oficial de SSMS: `https://learn.microsoft.com/en-us/ssms/faq`
- Namespace historico del editor SQL: `https://learn.microsoft.com/en-us/dotnet/api/microsoft.sqlserver.management.ui.vsintegration.editors`
- Developer Community sobre conexion activa en extension: `https://developercommunity.visualstudio.com/t/Set-a-Connection-to-the-active-window-in/10707749`
