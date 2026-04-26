# Fase 1 - Paso 1: Modelo De Extension Para SSMS 21/22

## 1. Objetivo

Identificar el modelo de integracion mas adecuado para desarrollar la aplicacion de busqueda dentro de `SSMS 21/22`, considerando el soporte real de la plataforma y el riesgo tecnico del proyecto.

## 2. Hallazgos

### 2.1 Base tecnologica de SSMS 21/22

- `SSMS 22` esta basado en Visual Studio moderno y se instala mediante `Visual Studio Installer`.
- Microsoft indica que `SSMS 22` fue actualizado a una version reciente de Visual Studio.
- En el ecosistema actual existen extensiones de terceros empaquetadas como `VSIX` para `SSMS 21/22`.

### 2.2 Soporte real para extensiones de terceros

- Microsoft indica que `SSMS` todavia no tiene soporte completo oficial para extensiones de terceros.
- Microsoft aclara que no bloquea extensiones de terceros, pero tampoco ofrece soporte oficial para desarrollarlas ni depurarlas.
- Microsoft menciona que el soporte formal de `VSIX`, administracion de extensiones y marketplace aun esta en investigacion y sin fechas publicas.

### 2.3 Implicacion para el proyecto

- Si bien es viable construir una extension para `SSMS 21/22`, debe considerarse una integracion con riesgo medio.
- La mayor incertidumbre no es la busqueda SQL, sino la interaccion con el contexto activo del editor y la estabilidad del punto de integracion.

## 3. Decision Tecnica

### Decision principal

Se adopta como enfoque inicial una **extension tipo `VSIX` para `SSMS 21/22`**, pero con arquitectura desacoplada para que la funcionalidad principal no dependa de APIs internas de `SSMS`.

### Decision de implementacion

La primera implementacion debe dividirse en:

- una capa `Host` o `SsmsIntegration`
- una capa de aplicacion independiente de `SSMS`
- una capa de infraestructura SQL Server
- una interfaz reutilizable que pueda funcionar dentro o fuera de `SSMS`

## 4. Justificacion

- Es el camino mas cercano a un add-in real dentro de `SSMS`.
- Permite agregar menu, comando y ventana propia si la integracion se comporta bien.
- Reduce el riesgo de rehacer logica si luego hay que mover la UI a una app auxiliar o a una ventana externa.
- Permite avanzar en el `MVP` aunque la conexion activa del editor no se pueda resolver de manera confiable al principio.

## 5. Restricciones Aceptadas

- No se asume soporte oficial completo por parte de Microsoft.
- No se asume disponibilidad publica de todas las APIs del editor SQL.
- No se asume que la conexion activa del query window pueda leerse desde el primer incremento.

## 6. Estrategia De Riesgo

### Camino principal

- crear la extension con comando propio
- abrir una ventana de busqueda
- intentar resolver contexto activo de servidor y base de datos

### Camino fallback

Si la extension no puede leer la conexion activa de forma confiable:

- permitir seleccionar la conexion manualmente
- permitir introducir servidor y base de datos
- mantener toda la logica de busqueda operativa sin depender del editor activo

## 7. Resultado Del Paso 1

El proyecto seguira esta linea base:

- `SSMS 21/22`
- extension tipo `VSIX`
- arquitectura desacoplada
- dependencia minima de APIs no documentadas
- plan de fallback para la conexion activa

## 8. Siguiente Paso

El siguiente paso de la fase 1 debe ser definir **si la herramienta abrira una ventana modal o una tool window**, junto con el flujo de usuario esperado dentro de `SSMS`.

## 9. Referencias

- FAQ oficial de SSMS: `https://learn.microsoft.com/en-us/ssms/faq`
- Instalacion de SSMS: `https://learn.microsoft.com/en-us/ssms/install-extensions-in-sql-server-management-studio-ssms`
- Release notes SSMS 22: `https://learn.microsoft.com/en-au/ssms/release-notes-22?view=fabric`
