# Depurar la extensión en SSMS con Visual Studio 2022

Con **VS 2022** puede depurar como cualquier aplicación: **F5** compila el VSIX en **Debug**, lo despliega y arranca **SSMS** con el depurador ya adjunto (breakpoints, Inspección, llamada a pila).

---

## 1. Componentes en el Instalador de Visual Studio 2022

1. Abra **Instalador de Visual Studio**.
2. En su instalación de **Visual Studio 2022**, pulse **Modificar**.
3. Pestaña **Cargas de trabajo** (*Workloads*).
4. Active **Desarrollo de extensiones de Visual Studio**  
   (*Visual Studio extension development* — suele estar en la categoría **“Otras herramientas”** / **Other toolsets**).
5. **Modificar** / **Aplicar** y espere a que termine.

Eso instala plantillas, MSBuild del VSIX y depuración de extensiones.

---

## 2. Abrir la solución y proyecto de inicio

1. En VS 2022: **Archivo** → **Abrir** → **Proyecto o solución** y abra el `.sln` del repo.
2. En el **Explorador de soluciones**, clic derecho en **`MssqlTools.SsmsTextSearch.SsmsIntegration`**.
3. **Configurar como proyecto de inicio** (*Set as Startup Project*).  
   Debe aparecer en **negrita** el nombre de ese proyecto.

---

## 3. Indicar que arranque SSMS (perfiles de inicio — lo que muestra su VS 2022)

En muchos equipos, en **Propiedades del proyecto → Depurar** solo aparece el enlace **Abrir la interfaz de perfiles de inicio de aplicación** (o **Open debug launch profiles UI**). **Eso es correcto**: ahí se define con qué programa se lanza el depurador.

### 3.1 Abrir la interfaz

1. Proyecto **`MssqlTools.SsmsTextSearch.SsmsIntegration`** seleccionado → **Alt + Entrar** → pestaña / sección **Depurar**.
2. Pulse **Abrir la interfaz de perfiles de inicio de aplicación**.

Se abrirá el editor de **`Properties\launchSettings.json`** o una ventana de **perfiles** (lista de perfiles y botones agregar/editar).

### 3.2 Si se abre el archivo JSON

En el repo ya existe **`src\MssqlTools.SsmsTextSearch.SsmsIntegration\Properties\launchSettings.json`** con un perfil llamado **`SQL Server Management Studio`**:

- **`commandName`**: debe ser **`Executable`** (programa externo).
- **`executablePath`**: ruta completa a **`Ssms.exe`**. El valor por defecto apunta a SSMS **21** en Program Files. Si su SSMS es **20**, **22** u otra carpeta, cambie solo esa ruta.

Ejemplos habituales:

- `C:\Program Files\Microsoft SQL Server Management Studio 21\Common7\IDE\Ssms.exe`
- `C:\Program Files\Microsoft SQL Server Management Studio 22\Common7\IDE\Ssms.exe`
- `C:\Program Files (x86)\Microsoft SQL Server Management Studio 20\Common7\IDE\Ssms.exe`

- **`commandLineArgs`**: puede dejarse `""`.

Guarde el archivo (**Ctrl+S**).

### 3.3 Si se abre una ventana con lista de perfiles (UI)

1. **Agregar perfil** / **Add** → elija tipo **Ejecutable** / **Executable** (no “Proyecto” ni instancia experimental de Visual Studio).
2. En **Ruta del ejecutable** / **Executable path**, busque **`Ssms.exe`** (mismas rutas que arriba).
3. Opcional: marque ese perfil como **predeterminado** si el asistente lo ofrece.

### 3.4 Elegir el perfil antes de F5

En la **barra de herramientas**, junto al botón verde **Iniciar**, hay un **desplegable** con el nombre del perfil. Elija **`SQL Server Management Studio`** (o el nombre que haya puesto al perfil que apunta a `Ssms.exe`). Luego **F5**.

### Dónde queda guardado

En **`Properties\launchSettings.json`** dentro del proyecto de integración. Si la ruta de SSMS es distinta en cada PC, puede ajustar solo `executablePath` en ese archivo (o mantener cambios locales sin subirlos al control de versiones, según su flujo de equipo).

---

## 4. Configuración Debug y símbolos

1. En la barra superior de VS 2022, en el desplegable de configuración, elija **Debug** (no **Release**).
2. En este repo, en **Debug**, el proyecto de integración ya activa **`IncludeDebugSymbolsInVSIXContainer`** para incluir **.pdb** en el VSIX y que los breakpoints enlacen con el código fuente.

---

## 5. Depurar (F5)

1. Ponga **breakpoints** donde quiera (por ejemplo `TextSearchPackage`, `ScriptDatabaseToolWindowPane`, `ScriptDatabaseViewModel`, código detrás del XAML).
2. **F5** o menú **Depurar** → **Iniciar depuración**.

VS 2022 debería compilar, generar/desplegar el VSIX de depuración e iniciar **Ssms.exe** con el depurador adjunto.

3. En SSMS use el menú o la ventana herramienta de su extensión; al ejecutarse esa línea, VS 2022 **parará** en el breakpoint.

---

## 6. Si el breakpoint no se activa (VS 2022)

1. **Compilar** → **Recompilar solución** en **Debug**.
2. Con SSMS en ejecución bajo depurador: menú **Depurar** → **Ventanas** → **Módulos** (*Modules*).  
   Busque las DLL de su extensión y compruebe la columna de **símbolos**; si dice que no cargó, use **Cargar símbolos** y apunte al `.pdb` de la salida del proyecto (por ejemplo `...\SsmsIntegration\bin\Debug\net48\`).
3. Desinstale o desactive **otra copia** del mismo VSIX (misma identidad) que pueda estar cargando SSMS en lugar de la build de depuración.

---

## 7. Alternativa: adjuntar a SSMS ya abierto (VS 2022)

1. Abra SSMS manualmente.
2. En VS 2022: **Depurar** → **Adjuntar al proceso…** (*Attach to Process*).
3. Tipo de código: **Automático** o **Administrado (.NET Framework, .NET Core)** según le pida el cuadro.
4. Seleccione **`Ssms.exe`** → **Adjuntar**.
5. Debe haber desplegado antes la misma build **Debug** del VSIX (por ejemplo un **F5** previo o instalación manual del `.vsix` de `bin\Debug`).

---

## 8. Compilar desde terminal (sin F5)

Para compilar **sin** el despliegue típico del depurador de extensiones de Visual Studio:

`dotnet build ruta\MssqlTools.SsmsTextSearch.SsmsIntegration.csproj -c Debug -p:DeployExtension=false`

La depuración interactiva con breakpoints sigue siendo **F5 desde Visual Studio 2022** con el ejecutable externo = `Ssms.exe`, como en los pasos anteriores.

---

## 9. Los cambios de pantalla (XAML / ViewModel) no se ven en SSMS

Es el comportamiento habitual de **.NET Framework** en el proceso de SSMS: las DLL de la extensión (`MssqlTools.SsmsTextSearch.UI.dll`, integración, etc.) se **cargan en memoria** la primera vez que se usa la extensión o se abre la ventana herramienta. **Sustituir archivos en disco no recarga** esas ensamblados hasta que **termine el proceso `Ssms.exe`**.

### Qué hacer

1. **Recompilar el proyecto de integración (VSIX), no solo la UI**  
   Tras editar XAML o el ViewModel, compile **`MssqlTools.SsmsTextSearch.SsmsIntegration`** o **toda la solución**. Solo compilar el proyecto UI no actualiza el VSIX que SSMS carga si no se vuelve a empaquetar el integrador.

2. **Cerrar SSMS por completo**  
   Use **Archivo → Salir** o cierre todas las ventanas de SSMS y confirme en el **Administrador de tareas** que no quede ningún proceso **`Ssms.exe`**. Luego vuelva a iniciar con **F5** desde Visual Studio o abra SSMS manualmente.

3. **No basta con cerrar la ventana “Script DataBase”**  
   Eso solo oculta la ventana; el ensamblado de la UI **sigue cargado** en el mismo proceso. Hace falta **reiniciar SSMS** (o reiniciar la depuración cerrando antes el proceso).

4. **Instalación manual del `.vsix`**  
   Si instala el paquete a mano, incremente la **versión** en `source.extension.vsixmanifest` entre instalaciones para evitar dudas de caché del instalador, o desinstale la extensión anterior en **Extensiones → Administrar extensiones** antes de volver a instalar.

5. **Compruebe la fecha de `MssqlTools.SsmsTextSearch.UI.dll`**  
   En la carpeta de la extensión bajo la instalación de SSMS (por ejemplo `...\Extensions\MssqlTools.SsmsTextSearch\` o la ruta que use su despliegue de depuración), verifique que la DLL tenga la **fecha/hora de la última compilación**. Si es antigua, el despliegue no está copiando la salida correcta (revise proyecto de inicio y configuración **Debug**).
