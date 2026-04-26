# Fase 1 - Paso 2: Decision De UI Dentro De SSMS

## 1. Objetivo

Definir si la herramienta de busqueda debe abrirse como ventana modal o como `tool window` dentro de `SSMS 21/22`.

## 2. Alternativas Evaluadas

### Opcion A. Ventana modal

#### Ventajas

- implementacion inicial mas simple
- menor complejidad visual
- util para pruebas rapidas del flujo principal

#### Desventajas

- interrumpe el trabajo del usuario
- dificulta comparar resultados con el editor SQL abierto
- es menos comoda para busquedas repetidas
- no aprovecha el estilo natural de herramientas acoplables del shell

### Opcion B. Tool window

#### Ventajas

- experiencia mas natural dentro de `SSMS`
- permite dejar visible la busqueda mientras el usuario sigue trabajando
- facilita escenarios de varias consultas consecutivas
- permite acoplar, ocultar o mover la herramienta
- encaja mejor con una grilla de resultados y acciones de copia

#### Desventajas

- requiere mas trabajo de integracion que una ventana modal
- puede requerir mas cuidado en ciclo de vida y estado visual
- depende mas del comportamiento del host

## 3. Hallazgos Relevantes

- En `SSMS 21/22` existen extensiones de terceros que se abren desde el menu `View` y se comportan como ventanas integradas o acoplables.
- En Visual Studio, el patron recomendado para herramientas de busqueda y resultados persistentes es una `tool window`.
- La necesidad de mostrar una grilla, permitir copiar datos y mantener visible el contexto favorece claramente una ventana acoplable frente a una modal.

## 4. Decision

Para el `MVP`, la herramienta se implementara como una **`tool window`**.

La ventana modal no se descarta por completo, pero queda solo como opcion de respaldo si durante la implementacion aparece una limitacion tecnica del host.

## 5. Justificacion

- La aplicacion no es un cuadro de dialogo puntual, sino una herramienta de trabajo recurrente.
- El usuario necesita consultar resultados y volver al editor varias veces durante una misma sesion.
- La grilla de resultados y las acciones de copia se aprovechan mejor en una superficie persistente.
- Permite crecer luego con filtros, preview de definicion, historial y acciones contextuales sin redisenar toda la UX.

## 6. Flujo De Usuario Esperado

1. El usuario abre la herramienta desde `View` o desde un comando del add-in.
2. La `tool window` queda visible y acoplable dentro de `SSMS`.
3. El usuario escribe el texto a buscar.
4. La herramienta ejecuta la busqueda sobre la conexion activa o el contexto resuelto.
5. Los resultados se muestran en una grilla.
6. El usuario puede copiar:
   - nombre completo del objeto
   - texto completo de la sentencia o definicion donde se encontro la coincidencia

## 7. Componentes Minimos De La Tool Window

- caja de texto para criterio de busqueda
- boton `Buscar`
- boton `Limpiar`
- grilla de resultados
- etiqueta de estado
- menu contextual para copiar datos

## 8. Comportamientos Minimos

- permitir ejecutar con `Enter`
- mantener resultados visibles hasta nueva busqueda o limpieza
- soportar doble clic o menu contextual sobre resultados
- permitir copiar la sentencia o definicion completa encontrada

## 9. Riesgos

- comportamiento visual distinto entre versiones menores de `SSMS`
- problemas de carga o registro del paquete de extension
- menus o comandos no visibles por configuracion del host

## 10. Mitigacion

- mantener la UI desacoplada de la logica
- implementar primero una ventana simple con grilla y acciones basicas
- evitar dependencias innecesarias con APIs internas del editor
- dejar preparada una ventana modal fallback solo si llega a ser necesaria

## 11. Resultado Del Paso 2

Queda definida la siguiente linea:

- host visual del `MVP`: `tool window`
- ubicacion esperada: menu `View` o comando propio
- patron de uso: persistente y no bloqueante
- fallback: ventana modal solo si la integracion falla

## 12. Siguiente Paso

El siguiente paso de la fase 1 debe ser validar la estrategia para **obtener la conexion activa de la ventana SQL actual** y definir el fallback si esa lectura no resulta confiable.

## 13. Referencias

- SQL Scripts Explorer: `https://github.com/joaoribe/SQLScriptsExplorer/`
- SSMS Schema Folders releases: `https://github.com/nicholas-ross/SSMS-Schema-Folders/releases`
- Visual Studio Tool Window Search: `https://learn.microsoft.com/visualstudio/extensibility/adding-search-to-a-tool-window`
