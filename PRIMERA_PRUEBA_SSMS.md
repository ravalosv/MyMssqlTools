# Primera Prueba En SSMS

## Objetivo

Validar dos cosas:

- que el `VSIX` se deje instalar en `SSMS 21/22`
- que la ventana del add-in se abra y muestre la pantalla inicial

## Que ya quedo preparado

- proyecto de integracion con empaquetado `VSIX`
- `manifest` orientado a `SSMS 21/22`
- comando de menu `Herramientas > Busqueda de texto SQL`
- `ToolWindow` con pantalla visible para la prueba inicial

## Como generar el VSIX

Desde Visual Studio 2022:

1. abrir `MssqlTools.SsmsTextSearch.sln`
2. restaurar paquetes NuGet si Visual Studio lo solicita
3. compilar el proyecto `MssqlTools.SsmsTextSearch.SsmsIntegration`
4. ubicar el archivo `.vsix` generado en `bin\Debug` o `bin\Release` del proyecto de integracion

## Como instalar en SSMS

1. cerrar todas las instancias de `SSMS`
2. ejecutar el archivo `.vsix`
3. confirmar que el instalador detecte `SSMS 21` o `SSMS 22`
4. completar la instalacion
5. abrir `SSMS` nuevamente

## Como validar la pantalla

1. abrir `SSMS`
2. ir al menu `Herramientas`
3. hacer clic en `Busqueda de texto SQL`
4. confirmar que se abra la ventana `MSSQL Text Search`
5. confirmar que se vea la grilla, cajas de texto y mensaje de estado inicial

## Resultado esperado

La primera prueba se considera exitosa si:

- el instalador permite instalar el `VSIX` en `SSMS`
- aparece la opcion `Busqueda de texto SQL` en el menu
- la ventana abre sin error
- se muestra la pantalla aunque la conexion activa no se resuelva todavia

## Nota

Si la ventana abre pero no detecta la conexion activa, para esta primera prueba sigue siendo valido. En ese caso la pantalla ya sirve como evidencia de integracion y el siguiente paso seria validar la resolucion de contexto y la ejecucion real de la busqueda.
