# Guia De Desarrollo - Buscador De Texto Para SSMS

## 1. Objetivo

Construir una aplicacion integrada con `SSMS 21/22` que permita buscar un texto dentro de la conexion activa y devolver un listado tabular con los objetos de base de datos que contengan dicha coincidencia.

Ejemplos de busqueda:

- nombre de columna
- nombre de tabla
- texto dentro de `views`
- texto dentro de `stored procedures`
- texto dentro de funciones o triggers

## 2. Alcance Del MVP

La primera version debe enfocarse en resolver el caso principal con el menor riesgo tecnico posible.

### Funcionalidad incluida

- abrir una ventana o panel desde `SSMS`
- ingresar un texto de busqueda
- ejecutar la busqueda contra la base de datos activa
- mostrar resultados en una grilla
- indicar tipo de objeto, esquema, nombre del objeto y texto encontrado
- permitir copiar el nombre completo del objeto
- permitir copiar el texto completo de la sentencia o definicion donde se encuentra la palabra buscada

### Funcionalidad fuera del MVP

- navegacion automatica al codigo del objeto dentro de `SSMS`
- resaltado de coincidencias dentro del script
- busqueda semantica avanzada por dependencias reales
- soporte multi-servidor o busqueda masiva en varias bases al mismo tiempo
- cache local o indexacion

## 3. Enfoque Tecnico Recomendado

Debido a que la extensibilidad de `SSMS` puede variar segun version, conviene separar el proyecto en dos capas:

- capa de integracion con `SSMS`
- capa de aplicacion y busqueda desacoplada

Esto permite desarrollar y probar la logica principal sin depender desde el inicio de todos los detalles del host.

## 4. Arquitectura Sugerida

### 4.1 Proyectos

- `MssqlTools.SsmsIntegration`
  - comandos de menu
  - apertura de ventana o tool window
  - obtencion del contexto activo de `SSMS`

- `MssqlTools.Application`
  - casos de uso
  - validaciones
  - contratos de servicios

- `MssqlTools.Domain`
  - modelos de negocio
  - enumeraciones
  - reglas basicas

- `MssqlTools.Infrastructure.SqlServer`
  - acceso a datos
  - ejecucion de consultas
  - mapeo de resultados

- `MssqlTools.UI`
  - ventana de busqueda
  - grilla de resultados
  - interaccion con el usuario

### 4.2 Modelos principales

- `SearchRequest`
  - `SearchText`
  - `IncludeColumns`
  - `IncludeDefinitions`
  - `DatabaseName`

- `SearchResultItem`
  - `MatchType`
  - `ObjectType`
  - `SchemaName`
  - `ObjectName`
  - `MatchText`
  - `Location`

## 5. Fases De Desarrollo

## Fase 1. Definicion Tecnica

Objetivo:
definir con precision la forma de integracion con `SSMS 21/22` y confirmar restricciones reales del host.

Tareas:

- identificar el modelo de extension soportado por la version objetivo
- definir si el comando abrira una ventana modal o una tool window
- validar si es posible leer la conexion activa de la ventana SQL actual
- definir un mecanismo fallback si no se puede obtener la conexion activa automaticamente

Entregable:

- documento tecnico corto con la decision de integracion

Riesgo principal:

- que la conexion activa no pueda obtenerse de forma confiable desde la API disponible

Mitigacion:

- permitir seleccion manual de conexion o uso de cadena de conexion configurada

## Fase 2. Diseno Del Contrato De Busqueda

Objetivo:
definir claramente que se va a buscar y como se presentaran los resultados.

Tareas:

- definir tipos de objeto incluidos en el MVP
- definir columnas exactas de la grilla
- establecer criterios minimos de filtrado
- decidir si la busqueda sera solo por `LIKE` o combinada con metadatos

Entregable:

- contrato de entrada y salida del caso de uso `SearchDatabaseText`

## Fase 3. Implementacion De La Consulta SQL

Objetivo:
crear la consulta que localizara coincidencias en metadatos y en definiciones de objetos.

Fuentes recomendadas:

- `sys.columns`
- `sys.objects`
- `sys.schemas`
- `sys.sql_modules`

Cobertura esperada:

- tablas
- views
- stored procedures
- funciones
- triggers

Tareas:

- crear consulta parametrizada
- evitar concatenacion de texto en SQL
- normalizar salida para que todas las coincidencias tengan el mismo formato tabular
- probar con distintos textos de ejemplo

Entregable:

- script SQL base validado manualmente

Nota:

la primera version puede usar coincidencia textual con `LIKE`. Una segunda version podria incorporar dependencias con `sys.sql_expression_dependencies` para mejorar precision. Si quieres ese enfoque desde el inicio, conviene aprobarlo antes porque aumenta el alcance.

## Fase 4. Implementacion De Infrastructure

Objetivo:
encapsular el acceso a SQL Server en una capa aislada.

Tareas:

- crear repositorio o servicio de consulta
- ejecutar comando con `Microsoft.Data.SqlClient`
- mapear resultados a `SearchResultItem`
- manejar errores de conexion, permisos y timeout

Entregable:

- servicio reutilizable de busqueda

## Fase 5. Implementacion Del Caso De Uso

Objetivo:
centralizar la logica de negocio fuera de la UI.

Tareas:

- validar que el texto de busqueda no este vacio
- definir longitud minima opcional
- decidir si la busqueda distingue mayusculas y minusculas
- preparar mensajes de error y estado vacio

Entregable:

- clase `SearchDatabaseTextHandler` o equivalente

## Fase 6. Construccion De La Interfaz

Objetivo:
crear una interfaz simple, clara y rapida para el usuario.

Componentes minimos:

- caja de texto de busqueda
- boton `Buscar`
- opcion para limpiar resultados
- grilla de resultados
- etiqueta de estado

Columnas sugeridas en la grilla:

- `TipoCoincidencia`
- `TipoObjeto`
- `Schema`
- `Objeto`
- `Texto`
- `Ubicacion`

Comportamientos recomendados:

- ejecutar con tecla `Enter`
- doble clic para copiar nombre completo del objeto
- ordenamiento por columnas
- mensaje claro cuando no haya resultados

Entregable:

- pantalla funcional conectada al caso de uso

## Fase 7. Integracion Con SSMS

Objetivo:
exponer la herramienta dentro de `SSMS`.

Tareas:

- registrar comando o menu
- abrir la ventana de busqueda desde `SSMS`
- intentar resolver la conexion activa del editor
- pasar el contexto de servidor y base de datos a la capa de aplicacion

Plan de fallback:

- si no se puede leer la conexion activa, mostrar selector de conexion o pedir servidor/base manualmente

Entregable:

- comando ejecutable desde `SSMS`

## Fase 8. Pruebas Funcionales

Objetivo:
validar que el flujo principal funcione con datos reales.

Casos minimos:

- buscar una columna existente en una tabla
- buscar una columna referenciada dentro de un `stored procedure`
- buscar texto dentro de una `view`
- buscar un texto inexistente
- probar con usuario sin permisos sobre algunos objetos
- probar con bases de datos medianas para revisar tiempos de respuesta

Entregable:

- checklist de pruebas completado

## Fase 9. Endurecimiento Y Mejoras

Objetivo:
mejorar estabilidad y usabilidad despues del MVP.

Mejoras posibles:

- filtros por tipo de objeto
- paginacion o limite de resultados
- cancelacion de busqueda
- exportar resultados
- abrir script del objeto seleccionado
- soporte para coincidencias exactas o expresiones regulares

## 6. Orden Recomendado De Trabajo

1. definir integracion con `SSMS`
2. disenar contrato de entrada y salida
3. crear y validar el script SQL
4. implementar infraestructura de acceso a datos
5. implementar caso de uso
6. construir UI local
7. integrar UI dentro de `SSMS`
8. ejecutar pruebas funcionales
9. ajustar rendimiento y experiencia de uso

## 7. Riesgos Tecnicos

- integracion no documentada o inestable con `SSMS`
- dificultad para leer la conexion activa del editor
- falsos positivos al buscar solo por texto
- tiempos altos en bases con muchos objetos
- diferencias de permisos entre usuarios

## 8. Criterios De Aceptacion Del MVP

- la herramienta se puede abrir desde `SSMS`
- permite escribir un texto y ejecutar la busqueda
- devuelve una grilla con resultados consistentes
- funciona al menos con tablas, views y stored procedures
- maneja errores de conexion y muestra mensajes claros
- no bloquea la experiencia normal del usuario en `SSMS`

## 9. Siguiente Paso Recomendado

Una vez aprobada esta guia, el siguiente paso debe ser elaborar el diseno tecnico corto del `MVP`, definiendo:

- tecnologia exacta del proyecto
- estructura de la solucion
- forma de integracion con `SSMS`
- consulta SQL base
- contrato de datos inicial
