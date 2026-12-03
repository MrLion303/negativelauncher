# Matriz funcional para la portabilidad de Negative Launcher

Esta matriz registra la superficie visible y los puntos de entrada funcionales que deben conservarse durante la migración. La versión WPF actual sigue siendo la referencia de comportamiento. No se debe eliminar una pantalla ni sustituir una función por un marcador provisional para conseguir que compile.

## Criterios de aceptación globales

- [ ] Conservar las funciones actuales, los flujos de navegación y el orden de las operaciones.
- [ ] Conservar textos, iconos, imágenes, paleta, tamaños, espaciados, estados visuales y temas.
- [ ] Conservar los datos existentes del usuario y la compatibilidad con las instalaciones de Minecraft ya creadas.
- [ ] Mantener los flujos de cuenta Microsoft y cuenta sin conexión, incluidos sus mensajes de error.
- [ ] Mantener la instalación, configuración, actualización, verificación y lanzamiento de instancias.
- [ ] Mantener pausa/reanudación y detención de operaciones. Los modpacks y la preparación de Minecraft cuentan con controlador pausable/detenible; CI ya prueba la pausa inicial y la detención desde pausado. Sigue pendiente la aceptación manual de las pantallas en equipos reales.
- [ ] Mantener la consola de juego, las preferencias, las capturas, los temas festivos, los modpacks y las herramientas de desarrollador.
- [ ] Mantener la misma semántica de rutas y archivos, adaptando la ubicación al sistema operativo sin sobrescribir ni mover silenciosamente los datos antiguos.
- [ ] No considerar terminada una pantalla hasta comprobar sus estados vacío, cargando, éxito, error y acciones secundarias aplicables.
- [x] Mantener la publicación de paquetes Linux x64 y Linux ARM64 mediante GitHub Actions.
- [ ] Confirmar los paquetes universales macOS x64 y ARM64 con el último código de interfaz y completar su smoke test antes de declarar la portabilidad terminada.

## Matriz de pantallas

### 1. Ventana principal — `MainWindow.xaml` y archivos parciales

**Responsabilidad:** pantalla central y navegación principal del launcher.

Superficie identificada en XAML:
- Barra superior personalizada: logo, controles de ventana y arrastre.
- Navegación principal: Inicio, galería y accesos de cuenta/configuración.
- Catálogo/listado de instancias o modpacks, fondos y elementos visuales asociados.
- Acciones para agregar modpack, abrir opciones de instancia y jugar.
- Indicadores de operaciones con acciones de pausar/reanudar y detener.
- Galería de capturas: filtros, selección, visor, anterior/siguiente, actualización y eliminación.

Eventos XAML identificados:
- `HomeButton_Click`, `GalleryButton_Click`
- `AccountQuickButton_Click`, `AccountSettingsButton_Click`, `QuickAddAccountButton_Click`
- `AddModpackButton_Click`, `InstanceOptionsButton_Click`, `PlayButton_Click`
- `OperationPauseResumeButton_Click`, `OperationStopButton_Click`
- `GalleryCloseViewerButton_Click`, `GalleryDeleteSelectedButton_Click`, `GalleryNextButton_Click`, `GalleryPreviousButton_Click`, `GalleryRefreshButton_Click`, `GallerySelectionModeButton_Click`, `GalleryViewerDeleteButton_Click`, `GalleryFilters_Changed`, `ScreenshotCard_Click`
- `DeveloperVersionComboBox_SelectionChanged`, `DeveloperVersionFilter_Changed`
- `Close_Click`, `Maximize_Click`, `Minimize_Click`, `TitleBar_MouseLeftButtonDown`

Archivos parciales relacionados que deben revisarse y migrarse:
- `MainWindow.Countdowns.cs`
- `MainWindow.DeveloperMode.cs`
- `MainWindow.DeveloperVanillaBackground.cs`
- `MainWindow.EmbeddedSettings.cs`
- `MainWindow.Gallery.cs`
- `MainWindow.HolidayTheme.cs`
- `MainWindow.ResourcePackSelection.cs`
- `MainWindow.UiPolish.cs`

**Pruebas de aceptación:** navegación entre secciones; selección y lanzamiento de instancia; agregar modpack; opciones de instancia; operaciones largas y sus controles; galería con filtros, visor y borrado; tema estacional; funciones de desarrollador; redimensionado/minimizado/cierre de ventana.

### 2. Ajustes integrados — `SettingsPage.xaml`

Superficie identificada:
- Pestañas de ajustes generales y cuentas.
- Memoria RAM y selección de Java.
- Java automático, ruta de Java personalizada y argumentos personalizados.
- Cierre del launcher al iniciar el juego y visibilidad de la consola.
- Ubicación de instalaciones y datos de almacenamiento.
- Temas festivos y modo de desarrollador.
- Guardado automático, limpieza de archivos no usados y estado de preferencias.
- Gestión de cuentas Microsoft y perfiles sin conexión; selección, alta, uso, reautenticación, cierre de sesión y piel sin conexión.

Eventos identificados:
- `NormalSettingsTabButton_Click`, `AccountsTabButton_Click`
- `RamSlider_ValueChanged`, `AutomaticJavaCheckBox_Changed`, `CustomJavaArgumentsEnabledCheckBox_Changed`
- `BrowseInstallationsLocationButton_Click`, `BrowseJavaButton_Click`
- `HolidayThemesCheckBox_Changed`, `DeveloperModeText_MouseLeftButtonUp`
- `AutoSaveText_Changed`, `AutoSaveToggle_Changed`, `CleanupUnusedFilesButton_Click`
- `AccountsListBox_SelectionChanged`, `AddAccountButton_Click`, `UseAccountButton_Click`, `ReauthenticateButton_Click`, `SignOutButton_Click`
- `PremiumAccountModeRadioButton_Checked`, `OfflineAccountModeRadioButton_Checked`, `OfflineUsernameTextBox_TextChanged`, `SaveOfflineProfileButton_Click`
- `BrowseOfflineSkinButton_Click`, `RemoveOfflineSkinButton_Click`, `AutomaticJavaCheckBox_Changed`

**Pruebas de aceptación:** persistencia tras reinicio; validación de rutas; selección de Java y argumentos; cambios de RAM; perfiles premium/sin conexión; estados de autenticación; selector de archivos; limpieza con confirmación y resultado; ajustes accesibles desde la ventana principal.

### 3. Ventana de ajustes — `SettingsWindow.xaml` (legado)

`SettingsWindow.xaml` sigue existiendo en el proyecto WPF como ventana heredada, pero no es la interfaz activa de Ajustes. `MainWindow.EmbeddedSettings.cs` desconecta el antiguo manejador que abría esa ventana e integra `SettingsPage` en la ventana principal.

**Regla de portabilidad:** no mostrar una ventana de Ajustes independiente. Avalonia debe mantener `SettingsPage` dentro de `MainWindow`; el smoke test comprueba que su raíz visual sea la propia ventana principal.

### 4. Agregar modpack — `AddModpackWindow.xaml`

- Entrada de código de modpack.
- Instalación y presentación de errores.
- Cierre y cancelación.
- Envío mediante teclado desde `CodeTextBox_KeyDown`.

**Pruebas:** código válido/inválido, error de red, operación en curso, cancelación, cierre y envío con teclado.

### 5. Inicio de sesión de desarrollador — `DeveloperLoginWindow.xaml`

- Campos de usuario y contraseña.
- Acción de inicio de sesión y cierre de ventana.

**Pruebas:** credenciales válidas e inválidas, mensajes de error, campos vacíos, teclado y cierre.

### 6. Consola del juego — `GameConsoleWindow.xaml`

- Salida de texto del juego, estado de consola y acción para limpiar.
- Minimizar/cerrar y tratamiento del evento de cierre.

**Pruebas:** salida incremental, gran volumen de texto, juego terminado, minimización y cierre según las preferencias configuradas.

### 7. Opciones de instancia — `InstanceOptionsWindow.xaml`

- Verificación de integridad.
- Comprobación de actualizaciones.
- Eliminación de instancia y cierre.

**Pruebas:** instancia válida/incompleta, errores de acceso o red, confirmación de borrado, cancelación y actualización del listado tras finalizar.

## Inventario de servicios que deben seguir funcionando

| Servicio | Área que hay que preservar |
|---|---|
| `MinecraftGameService` | Preparación y lanzamiento de Minecraft, Java y loaders |
| `MicrosoftAccountService` | Autenticación y gestión de cuenta Microsoft |
| `OfflineAccountService` | Perfiles locales sin conexión |
| `InstanceService` | Instancias, rutas y datos locales |
| `ModpackCatalogService` | Catálogo de modpacks |
| `ModpackInstallerService` | Instalación de modpacks |
| `LauncherPreferencesService` | Preferencias persistentes |
| `LauncherStateService` | Estado del launcher |
| `DownloadOperationController` | Control de operaciones largas |
| `GlobalCountdownService` | Contadores |
| `GoogleDriveService` | Integración con Google Drive |
| `ResourcePackSelectionService` | Selección y gestión de paquetes de recursos |
| `SharedMinecraftStorageService` | Almacenamiento compartido de Minecraft |
| `UnusedFilesCleanupService` | Limpieza de archivos no usados |
| `ScreenshotArchiveService`, `ScreenshotGalleryService` | Archivo y galería de capturas |
| `MinecraftSkinService`, `OfflineSkinService` | Pieles de usuario |
| `MinecraftNameLookupService` | Consulta de nombres |
| `ImageCacheService` | Caché de imágenes |
| `HolidayThemeService` | Temas estacionales |

Otros componentes transversales: `MainWindow.HolidayTheme.cs`, `MainWindow.ResourcePackSelection.cs`, `MainWindow.DeveloperMode.cs`, `MainWindow.Countdowns.cs`, `MainWindow.Gallery.cs` y `MainWindow.EmbeddedSettings.cs`.

## Auditoría de paridad visual Avalonia ↔ Main (3 de diciembre de 2026)

La fuente autoritativa de comparación es la rama `main` actual, no la copia WPF que quedó dentro de esta rama al iniciar el port. El workflow de compilación obtiene los XAML de `origin/main` antes de ejecutar las comprobaciones.

Correcciones aplicadas en `portabilidad-fiel-0.1.1`:

- [x] Mantener Ajustes y Cuentas dentro de la ventana principal; el smoke test verifica que `SettingsPage.GetVisualRoot()` sea `MainWindow`.
- [x] Igualar la barra superior, mostrar el logo y su alternativa, y conservar el icono vectorial de Inicio de Main.
- [x] Reproducir los estilos de ComboBox, elementos desplegables y barras de desplazamiento de WPF.
- [x] Reproducir los estados visuales de botones circulares, controles de ventana, botón JUGAR y botones de operación.
- [x] Reproducir las casillas específicas de filtros del modo desarrollador.
- [x] Adaptar las plantillas de botones de los diálogos de instalación, opciones de instancia e inicio de sesión de desarrollador.
- [x] Igualar el estado vacío de Galería, quitar placeholders que no existen en Main y corregir la capa del aviso de actualización.
- [x] Ampliar CI para comparar propiedades contra el XAML actual de `main` y validar los estilos portados.

**Límite importante:** WPF y Avalonia no comparten el mismo motor de controles. El diseño, la jerarquía, las medidas y los estados se reproducen en Avalonia; el renderizado de fuentes, el marco nativo de macOS y los diálogos propios del sistema pueden variar entre plataformas. La paridad visual final debe confirmarse con el smoke test y una revisión en macOS real.

## Riesgos técnicos conocidos

1. **Interfaz:** WPF y sus controles/plantillas XAML no se ejecutan de forma nativa en Linux o macOS. Cambiar únicamente el identificador de runtime no hace multiplataforma la aplicación.
2. **Diálogos y ventanas:** hay usos de `MessageBox`, `Microsoft.Win32.OpenFileDialog` y APIs de ventana/Dispatcher. Deben mapearse a equivalentes de la nueva UI conservando resultados, cancelación y mensajes.
3. **Lógica acoplada a la UI:** los code-behind principales son grandes y conectan directamente eventos, controles y servicios. El portado requiere pruebas de regresión por flujo, no una conversión automática masiva.
4. **Minecraft/Java/loaders:** el port incorpora instaladores para Vanilla, Forge, NeoForge, Fabric y Quilt. Deben verificarse en equipos Linux/macOS las reglas de rutas, nombres de perfiles, permisos, selección de Java, descargas y lanzamiento de modpacks reales.
5. **Datos existentes:** las rutas actuales usan carpetas especiales de Windows. La migración debe elegir directorios apropiados por sistema y documentar cualquier importación de datos, sin borrar ni mover automáticamente los datos existentes.
6. **Paquetes nativos y publicación:** autenticación, librerías nativas y empaquetado deben validarse por cada RID de destino. No declarar soporte estable hasta ejecutar builds y pruebas reales en Linux x64/ARM64 y macOS x64/ARM64.

## Orden de ejecución propuesto

1. [x] Inventariar pantallas, eventos visibles y servicios principales.
2. [x] Añadir workflow de compilación de referencia Windows en la rama de portabilidad.
3. [x] Confirmar compilación de referencia Windows en GitHub Actions.
4. [x] Confirmar la estrategia de UI multiplataforma mediante un prototipo Avalonia aislado, sin sustituir la versión WPF.
5. [ ] Portar y validar cada pantalla y ventana auxiliar conservando el comportamiento.
6. [ ] Completar la comparación de los parciales de la ventana principal, incluidos contadores globales y temas estacionales, para Linux.
7. [x] Generar paquetes autocontenidos para Linux x64 y Linux ARM64 mediante GitHub Actions.
8. [ ] Completar la compilación y el smoke test de los paquetes macOS x64/ARM64.
9. [ ] Probar instalación, actualización, autenticación y lanzamiento de Minecraft en equipos Linux y macOS reales, y comparar visualmente con la referencia Windows.

**Estado:** esta matriz es un inventario de trabajo, no una afirmación de que las pruebas ya se hayan realizado. El proyecto WPF original continúa sin cambios en esta rama aparte de los documentos y workflows de portabilidad.

## Hallazgos de la comparación directa WPF ↔ Avalonia (2026-10-09)

La comparación directa confirma que la paridad funcional sigue en progreso. El prototipo Avalonia ya incluye la pantalla de acceso, navegación principal, instancias, modpacks, galería con visor, preferencias y un primer pase del modo desarrollador. No se considera completa la migración de todos los parciales WPF.

### Modo desarrollador: primer pase implementado

La versión Avalonia ya incorpora:
- Activar o desactivar el modo desarrollador desde preferencias persistentes.
- Mostrar u ocultar el acceso **DEV** en la navegación.
- Página **MINECRAFT VANILLA** con catálogo oficial de versiones.
- Filtros de snapshots y versiones beta/alpha antiguas.
- Guardado de versión seleccionada y filtros.
- Preparación y lanzamiento mediante el runtime compartido.
- Cancelación visible de la preparación Vanilla, con uso del token de cancelación del runtime.
- Errores de guardado de filtros y versión seleccionada gestionados desde la interfaz, restaurando la selección anterior.

**Pendiente de aceptación:** validar visualmente el fondo y los estados de la página, probar errores del catálogo, confirmar que Vanilla no se inicia junto a otra instancia, y comprobar el comportamiento al cerrar el proceso en Linux x64 y Linux ARM64 durante esta fase.

### Preparación de resource packs y skins: portado en validación

Antes de iniciar una instancia normal, Avalonia ya invoca el servicio compartido de selección de resource packs del modpack y prepara o desactiva la skin local según el perfil. Si faltan packs requeridos o la preparación falla, muestra el motivo y cancela el lanzamiento en vez de abrir el juego con una configuración incompleta. Esta ruta requiere confirmar la compilación de los nuevos servicios vinculados y probar instancias reales.

### Ciclo de vida de operaciones pausadas — corrección y regresión

- [x] Al disponer un controlador de descarga/preparación, cancelar el token global y la fase activa antes de liberar sus recursos.
- [x] Liberar la espera de reanudación si el controlador se dispone mientras la operación está pausada, evitando tareas bloqueadas indefinidamente durante cierre o limpieza.
- [x] Hacer idempotente `Dispose()` para permitir que la limpieza de recursos se invoque más de una vez.
- [x] Añadir una regresión automatizada al conjunto de pruebas del núcleo para comprobar que una espera pausada termina con cancelación al disponer el controlador.
- [x] Confirmado en [CI Linux x64 + ARM64, ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183): pruebas del núcleo y publicación completadas en ambas arquitecturas.

### Regla de trabajo

Cada tanda de portabilidad debe partir de una función comprobada de la versión WPF, conservar su comportamiento y registrar las diferencias reales. No añadir acciones, botones ni preferencias que no existan en la referencia. La compilación satisfactoria, por sí sola, no demuestra paridad funcional.

### Corrección de actualización de archivos administrados

La prueba multiplataforma encontró un caso real: el instalador podía considerar iguales dos archivos solo porque compartían tamaño y fecha, aunque su contenido hubiera cambiado. En la rama de portabilidad, la comparación ahora calcula el hash cuando ambos archivos tienen el mismo tamaño; así no se omiten actualizaciones válidas. La rama de referencia Windows se dejó restaurada sin este cambio.



### Contadores globales y temas estacionales — primer pase en Avalonia

- [x] Consultar el feed remoto compartido de contadores y conservar el último estado si hay un fallo temporal de red.
- [x] Renderizar contadores activos y vigentes en el área de contenido, con actualización local cada segundo y refresco remoto periódico.
- [x] Reducir su opacidad en Galería y Ajustes.
- [x] Aplicar los colores base de los temas automáticos en la fecha de Monterrey (UTC-6) cuando la preferencia de temas esté activada.
- [ ] Verificar comportamiento visual y refresco en ejecución real.
- [x] Añadir efectos animados de partículas para globos de aniversario y fuegos artificiales de Año Nuevo.
- [x] Portar las franjas decorativas superior e inferior para los temas festivos.
- [x] Portar el ciclo de vista previa de temas de desarrollador (automático, Navidad, Halloween, San Valentín, Día de la Mujer, aniversario y Año Nuevo).
- [ ] Comparar visualmente las franjas, el control de vista previa y los efectos con WPF.


## Persistencia y recuperación segura (2026-10-10)

- [x] Guardar preferencias, estado de última instancia e información de instancias mediante archivos temporales únicos y reemplazo atómico.
- [x] Conservar una copia del archivo de preferencias JSON dañado antes de recuperar valores predeterminados.
- [x] Añadir pruebas para recuperación de preferencias corruptas y limpieza de temporales tras guardados completados.
- [ ] Verificar las rutas de recuperación y reemplazo atómico en ejecuciones reales de Linux x64 y ARM64; Windows queda como referencia y macOS se abordará después.

### Medición de almacenamiento — tolerancia a archivos inaccesibles

La pantalla de ajustes calcula el tamaño de las instancias, los archivos compartidos de Minecraft, la caché y los temporales por separado. El recorrido ahora omite carpetas o archivos a los que el sistema no permita acceder, no sigue enlaces simbólicos a ubicaciones externas y evita que un archivo inaccesible interrumpa toda la medición. Si el total excede el rango de un entero de 64 bits, se satura en el máximo representable en lugar de desbordarse.

**Pendiente de aceptación:** probar el cálculo con carpetas protegidas, archivos eliminados durante la lectura, enlaces simbólicos y árboles grandes en Windows, Linux y macOS.

### Guardado automático al cerrar — ajustes integrados

La página de ajustes marca los cambios como pendientes y, si se solicita cerrar el launcher durante la espera de guardado automático, cancela el cierre momentáneamente, espera a que termine la tarea anterior y persiste los valores visibles antes de cerrar. Si el guardado falla, el launcher permanece abierto y permite reintentar; los cambios no se dan por guardados hasta que el servicio confirma la escritura.

**Pendiente de aceptación:** probar cierre con cambios recientes, cierre durante una escritura activa y fallo de permisos/almacenamiento en Linux x64 y Linux ARM64 durante esta fase.

### Instalación de modpack y preparación del runtime

El flujo de instalación de Avalonia ahora continúa con la preparación de Minecraft, Java y el cargador, en lugar de finalizar tras descargar los archivos del modpack. El progreso se divide entre descarga y preparación; las acciones de pausar, reanudar y detener también se aplican a la fase de runtime. Si se cancela o falla la preparación, la instancia descargada se conserva y puede recuperarse desde la lista para continuar con **JUGAR**.

**Pendiente de aceptación:** probar instalación nueva y actualización existente, pausa/reanudación durante descarga y durante preparación, cancelación en ambas fases y fallo de red/runtime en Linux x64 y Linux ARM64 durante esta fase.

### Mantenimiento de archivos durante ejecución

Las acciones de limpieza de caché, temporales y archivos no utilizados ahora se bloquean mientras haya una descarga/instalación, una preparación de runtime o un proceso de Minecraft activo. Esto evita borrar archivos que una operación en curso pueda necesitar.

**Pendiente de aceptación:** comprobar los tres bloqueos durante descarga, preparación, juego abierto y después de cerrar el juego.

El cambio de la carpeta de instalaciones también queda bloqueado mientras se descargan archivos, se prepara el runtime o Minecraft sigue abierto, evitando que una operación cambie de raíz a mitad del proceso.

### Eliminación segura de instancias

La interfaz ahora rastrea el ID de la instancia asociada al proceso de Minecraft y bloquea el borrado cuando esa instancia está abierta, durante una preparación o mientras otra operación de modpack está activa. El seguimiento del proceso se limpia al salir del juego, incluso si se cierra desde el launcher.

### Exclusión de operaciones de Minecraft

Se bloquea el inicio de una segunda instancia mientras exista una descarga/instalación o preparación activa, y se evita actualizar/verificar una instancia que se está ejecutando. Al cerrar Vanilla desde el launcher también se restablece el estado de su botón, evitando que quede visualmente atascado en **CERRAR**.


## Revisión funcional consolidada (10 de octubre de 2026)

La rama ya cuenta con estas áreas conectadas en el prototipo: acceso Microsoft y sin conexión; gestión de cuentas; ajustes y persistencia; limpieza y medición de almacenamiento; instalación/actualización de modpacks seguida de preparación del runtime; selección de resource packs y skin antes del lanzamiento; consola; galería de capturas; contadores globales; temas de temporada; modo desarrollador; y protecciones frente a operaciones de mantenimiento concurrentes.

La ejecución [273](https://github.com/MrLion303/negativelauncher/actions/runs/38082616063) validó la publicación para Windows x64, Linux x64, Linux ARM64, macOS Intel y macOS Apple Silicon, junto con las pruebas compartidas en Windows, Linux y macOS.

**Pendiente de aceptación:** validar inicio de sesión y retorno del navegador, inicio/cierre real de Minecraft, instalación y actualización con modpacks representativos, comportamiento de Forge y comparación visual completa con WPF en equipos reales. Los checks de CI no equivalen a una prueba de juego de extremo a extremo.


### Revisión de compilación y dependencias (10 de octubre de 2026)

La validación de portapapeles detectó una incompatibilidad de API en el prototipo. Se cambió la llamada a la API tipada `SetValueAsync(DataFormat.Bitmap, bitmap)`, se alinearon los paquetes de Avalonia en 11.3.13 y se fijó `Tmds.DBus.Protocol` en la versión corregida 0.21.3. La firma del instalador acepta ahora una instancia actual nula para reflejar que el mismo servicio admite instalaciones nuevas y actualizaciones. Estas modificaciones quedan pendientes de la ejecución multiplataforma posterior a este commit; no se marcan como validadas hasta que Actions termine.


### Resultado CI — 10 de octubre de 2026

- [x] Compilar los cinco paquetes de destino y ejecutar las pruebas compartidas en Windows, Linux y macOS: [ejecución 282](https://github.com/MrLion303/negativelauncher/actions/runs/38083530559).
- [x] Compilar la referencia de Windows: [ejecución 93](https://github.com/MrLion303/negativelauncher/actions/runs/38083530558).
- [x] Corregir la API de copia de capturas al portapapeles y actualizar las dependencias de Avalonia; el pin de `Tmds.DBus.Protocol 0.21.3` evita la versión vulnerable 0.21.2.
- [ ] Probar visualmente el portapapeles y la galería en equipos reales, así como el flujo de inicio de sesión y el lanzamiento de Minecraft en Linux x64 y Linux ARM64 durante esta fase.


### Fidelidad visual y actualización de versión — validación CI

- [x] Centrar el texto de versión sobre el ancho completo de la barra superior, independientemente de los controles laterales.
- [x] Cargar `Assets/home_icon.png` como icono circular del botón Inicio, conservando un fallback si el recurso no se puede cargar.
- [x] Mostrar en el aviso de actualización el número de la versión detectada en GitHub Releases; el formato admite versiones con distinta cantidad de componentes.
- [x] Cargar y cachear los iconos de cada instancia en la barra lateral, con recorte circular y texto como fallback si no hay icono o falla la descarga.
- [x] Validar el conjunto mediante [la ejecución 288](https://github.com/MrLion303/negativelauncher/actions/runs/38084022314): compilación para Windows x64, Linux x64/ARM64, macOS Intel/Apple Silicon y pruebas compartidas en Linux x64 y Linux ARM64 durante esta fase.
- [ ] Comparar visualmente estos ajustes en ejecución en equipos reales; CI confirma compilación, no fidelidad píxel por píxel.


### Robustez de iconos y verificación final — 10 de octubre de 2026

- [x] La carga de iconos circulares usa una caché independiente por ID de archivo, descargas temporales únicas y fallback al nombre de la instancia si hay errores de red, caché o decodificación.
- [x] Se envolvió el proceso de carga para que un fallo de la carpeta de caché o de la imagen no interrumpa la navegación.
- [x] Validación final de esta tanda: [ejecución 289](https://github.com/MrLion303/negativelauncher/actions/runs/38084172521) terminó correctamente en Linux x64 y Linux ARM64 durante esta fase, con las pruebas compartidas de Windows, Linux y macOS en verde.
- [ ] Sigue pendiente la prueba visual e interactiva en equipos reales; el CI no verifica el comportamiento del portapapeles ni la carga de iconos durante una sesión real.

### Empaquetado y comprobaciones del artefacto — 10 de octubre de 2026

- [x] El paquete Linux incluye `iniciar-negative-launcher.sh`, que resuelve su propia carpeta, comprueba el ejecutable y reenvía argumentos sin depender del directorio actual.
- [x] El paquete Linux incluye una guía de inicio en español y un instalador opcional que crea un acceso real en el menú de aplicaciones del usuario.
- [x] GitHub Actions comprueba la sintaxis de ambos scripts, prueba el lanzamiento desde una ruta con espacios, la conservación de argumentos y la creación del acceso de escritorio y verifica que el archivo comprimido contenga el lanzador y el ejecutable.
- [x] La creación del bundle macOS comprueba la validez sintáctica de `Info.plist`, la existencia y permisos del ejecutable y la presencia de los elementos esenciales dentro del ZIP.
- [ ] Estas comprobaciones detectan paquetes incompletos o mal formados, pero no sustituyen la apertura de la aplicación en escritorios Linux reales ni la firma/notarización de macOS.
- [x] Se añadió una prueba de arranque gráfico de Linux con Xvfb: el workflow comprueba que la aplicación se mantenga abierta y captura los mensajes de error si termina antes de tiempo.
- [ ] La prueba de arranque headless no sustituye la validación interactiva en un escritorio real ni el inicio de sesión y lanzamiento de Minecraft.

### Tanda adicional — migración de almacenamiento multiplataforma (2026-10-10)

- [x] Corregida la detección de cambios de volumen: en Linux/macOS, `Path.GetPathRoot` puede devolver `/` para ubicaciones montadas en sistemas de archivos distintos. Si el movimiento directo falla en un sistema no Windows, la migración ahora intenta copiar y después retirar el origen.
- [x] Si la copia falla, se intenta limpiar el destino parcial y se conserva la excepción original; el origen no se elimina antes de terminar la copia.
- [x] Añadidas pruebas compartidas para migrar metadatos de instancias, recursos compartidos de Minecraft y caché a una ruta con espacios.
- [x] Añadidas pruebas que confirman que un destino ocupado provoca el rechazo y conserva los datos; si el movimiento de instancias funciona pero el de Minecraft falla, el servicio revierte el primer movimiento y mantiene activa la raíz original.
- [x] Actualizado el nombre de versión enviado al proceso de Minecraft a 0.1.1 y sustituido un mensaje de error específico de Windows por uno multiplataforma.
- [x] Las pruebas compartidas de migración se ejecutan correctamente en Windows, Linux y macOS en la ejecución 347.

### Prueba de arranque gráfico — defecto encontrado y corregido (2026-10-10)

- [x] La prueba Linux con Xvfb encontró un cierre real durante `InitializeComponent`: `GalleryFilter_Changed` recibía `SelectionChanged` antes de que Avalonia terminara de crear todos los controles.
- [x] El manejador ahora comprueba que los selectores y el panel de imágenes estén inicializados antes de leer su estado.
- [x] La ejecución 307 superó la prueba de arranque gráfico en Linux x64 y las pruebas compartidas en Windows, Linux y macOS. La validación de empaquetado Linux detectó un falso fallo por `grep -q` cerrando la tubería de `tar`; se corrigió para validar contra un listado guardado en archivo.
- [x] La ejecución 347 confirmó el empaquetado final Linux x64/ARM64, Windows x64, macOS Intel y Apple Silicon tras los cambios del enlace de actualizaciones y los iconos nativos.

- [x] La comprobación de actualizaciones ya selecciona artefactos compatibles con el sistema y arquitectura actuales; Linux/macOS dejan de recibir por error el ejecutable de Windows cuando el release contiene únicamente `Negative.Client.exe`. Si no existe un artefacto compatible, el aviso abre la página general del release.
- [x] El enlace de actualización utiliza el servicio nativo de apertura de URI de Avalonia y valida que la dirección sea HTTP/HTTPS, en lugar de depender del comportamiento de `Process.Start` con `UseShellExecute` en cada sistema.


### Tanda adicional — recuperación segura de archivos entre volúmenes y paridad del launcher (10 de octubre de 2026)

- [x] La presencia enriquecida de Discord se ha enlazado al prototipo Avalonia con el mismo servicio e identificador de la versión Windows; las llamadas están protegidas para que la ausencia de Discord no interrumpa el launcher.
- [x] La ventana de acceso bloquea el redimensionado desde el constructor; después de iniciar sesión, el doble clic de la barra superior alterna el tamaño normal/maximizado.
- [x] Avalonia recupera el ID de la última instancia jugada, lo guarda al iniciar Minecraft y limpia ese estado cuando se elimina la instalación correspondiente, siguiendo el comportamiento de la referencia WPF.
- [x] La validación de extracción ZIP cubre separadores de rutas Windows y Unix, y la comparación de subrutas respeta la sensibilidad a mayúsculas del sistema de archivos.
- [x] La migración de archivos compartidos de Minecraft utiliza un movimiento con recuperación: si el rename entre volúmenes falla, copia a un temporal del destino, renombra el temporal y elimina el origen solo después de completar la copia.
- [x] Se añaden pruebas de movimiento correcto y de destino ocupado, incluida la conservación de ambos archivos si no se puede completar el movimiento.
- [x] La ejecución 347 confirmó compilación y pruebas de esta tanda en Windows, Linux y macOS; la ejecución 113 confirmó además la compilación WPF de referencia.
- [ ] Siguen pendientes las pruebas reales de autenticación Microsoft y lanzamiento de Minecraft en hardware Linux; macOS queda aplazado.


- [x] El menú rápido y el panel de cuentas usan la lista de cuentas de la capa de servicio, por lo que también pueden seleccionar o eliminar el perfil sin conexión activo; el límite de tres se calcula por cuentas Microsoft premium.
- [x] Java personalizado se valida y recibe permisos de ejecución en Linux/macOS tanto al preparar la versión como justo antes del lanzamiento; hay una prueba de permisos POSIX en la suite compartida.


- [x] Las rutas de capturas seleccionadas y el archivador usan la semántica de comparación de rutas de la plataforma; en sistemas Unix, dos nombres que solo difieren en mayúsculas no se fusionan por accidente.


- [x] El archivador de capturas admite volúmenes distintos: si el rename de la carpeta falla por E/S, copia los archivos, guarda los metadatos y elimina el origen solo después de completar el archivo.
- [x] La nueva copia de carpetas valida rutas de destino, conserva archivos anidados y limpia las copias parciales si falla; se añadieron pruebas sin depender de un disco adicional.


- [x] La validación de perfiles sin conexión se centraliza en el servicio y se reutiliza en el acceso, Ajustes y la eliminación de skin; acepta únicamente nombres ASCII de Minecraft de 3 a 16 caracteres, y la prueba confirma que un nombre inválido no borra la skin existente ni modifica el perfil guardado.


- [x] El instalador de modpacks usa la comparación de rutas de la plataforma para su inventario de archivos administrados y valida las rutas del ZIP con la misma regla de subrutas; los tests distinguen nombres con distinta capitalización en Windows y Unix.


- [x] La preparación normal de Minecraft y Minecraft Vanilla ahora comparte el controlador de pausa/reanudación/detención, con una barra global persistente sobre las páginas del launcher.
- [x] La verificación de integridad usa el mismo bucle por fases cancelables, de modo que pausar no deja su preparación del runtime en segundo plano.
- [x] La ejecución 347 pasó la matriz automatizada completa, incluyendo los controladores de pausa y detención.
- [ ] Pendiente: realizar el ciclo completo de autenticación/inicio real de Minecraft en Linux con un Client ID registrado y autorizado.


- [x] La compilación Windows incluye el mismo helper de reglas de rutas que utiliza la versión Avalonia; el servicio compartido de instalación de modpacks no deja referencias sin resolver al compilar la referencia WPF.


- [x] Se reforzaron las pruebas del controlador de operaciones: la pausa establecida antes de iniciar la primera fase se conserva, al reanudar el token nuevo queda activo, y detener desde pausado libera la espera.


- [x] La prueba manual de Java aplica la misma normalización de permisos de ejecución en Unix que usa la preparación/lanzamiento; evita dar un falso error por falta del permiso de ejecución.


- [x] La prueba de pausa anterior libera explícitamente la fase cancelada antes de reanudarla, de forma idéntica al ciclo `RunPausableRuntimePhaseAsync` de la interfaz.


### Comparación de rutas según el volumen real

- [x] La comparación de rutas detecta la sensibilidad a mayúsculas de la carpeta existente más cercana, en lugar de asumir un único comportamiento por sistema operativo; el resultado se almacena en caché por ubicación.
- [x] Las migraciones de Minecraft y almacenamiento compartido, el inventario del instalador de modpacks y los nombres de configuración preservados usan la semántica del volumen donde viven.
- [x] Las pruebas crean variantes de un archivo y verifican el resultado real del sistema de archivos; cubren APFS sensible y no sensible sin necesitar un volumen adicional.
- [x] Confirmado en la ejecución 347 para las pruebas compartidas y los cinco paquetes multiplataforma.


- [x] La ejecución 347 confirmó el icono XDG del paquete Linux y el ICNS nativo de ambos bundles macOS.


- [x] La ejecución 347 compiló los cambios de globos interactivos del tema de aniversario.
- [ ] Falta verificar visualmente en un escritorio real que los globos respondan al clic y no bloqueen los controles del launcher.


### Calendario estacional compartido

- [x] WPF y Avalonia consumen el mismo calendario estacional sin dependencias visuales, y usan una sola paleta para las fechas automáticas y las vistas previas.
- [x] Se añadieron pruebas para Navidad, Año Nuevo, Halloween, San Valentín, el 8 de marzo, el 27 de marzo, un día normal y el offset UTC-6 de Monterrey.
- [x] Confirmado en las ejecuciones 347 (WPF y los cinco paquetes/pruebas compartidas) y 113 (compilación WPF de referencia).


- [x] La página Minecraft Vanilla recupera el fondo `minecraft_vanilla.png` de la referencia Windows en una capa independiente; al salir se limpia el recurso sin interferir con los fondos de Inicio e instalaciones.
- [x] La ejecución 347 compiló la carga del fondo y su ciclo de limpieza.
- [ ] Falta revisar visualmente la página Vanilla en un escritorio real.


### Autenticación Microsoft fuera de Windows

- [x] Windows conserva el proveedor OAuth predeterminado de CmlLib; Linux/macOS usan MSAL y el mismo gestor de cuentas local.
- [x] En Linux/macOS, el Client ID se carga desde los metadatos del build y no se guarda en preferencias ni se pide al jugador.
- [x] GitHub Actions puede integrar el Client ID del publicador desde `NEGATIVE_LAUNCHER_MSAL_CLIENT_ID`; la interfaz mantiene el botón Microsoft y el acceso sin conexión.
- [ ] Pendiente: registrar la aplicación, autorizar/allowlist su Client ID para Xbox/Minecraft, configurar la variable de Actions y probar el login Microsoft real y Minecraft en Linux.


### Configuración de la autenticación MSAL

- [x] El inicio no muestra un campo para Application (client) ID; si el paquete carece de configuración, el botón indica que Microsoft no está incluido en esta compilación.
- [x] El smoke test de UI comprueba el estado de esa compilación sin Client ID y que no se instruya al jugador a introducirlo.
- [ ] El login real sigue pendiente del registro y autorización de la aplicación, de una variable de Actions válida y de una prueba interactiva con Minecraft.


### Validación automatizada histórica (ejecución 347)

- [x] Ejecución 347: [workflow multiplataforma](https://github.com/MrLion303/negativelauncher/actions/runs/38093138145) — 9/9 trabajos correctos sobre el commit `79b05f7933a85ef255d66f17c99e48749ddaa9ea`.
- [x] Ejecución 113: [compilación de referencia Windows](https://github.com/MrLion303/negativelauncher/actions/runs/38093138165) — compilación WPF correcta sobre el mismo commit.
- [ ] Prueba final manual de esta fase: configurar una aplicación MSAL autorizada, iniciar sesión con Microsoft, instalar/verificar Java y lanzar Minecraft en un escritorio Linux. macOS se probará en una fase posterior.


### Superposición de contadores y avisos

- [x] Los contadores globales y el aviso de actualización quedan fijados al área principal, por fuera del ScrollViewer de las páginas, igual que en la referencia WPF; el contenido de cada página sigue desplazándose.
- [ ] Confirmar en una sesión de escritorio que el orden visual y las posiciones permanecen correctas al recorrer páginas largas y cambiar tamaño de ventana.


- [x] Se fijó la versión exacta de DiscordRichPresence a 1.2.1.24, que es la versión resuelta por NuGet en CI, para eliminar el aviso NU1603 de las compilaciones.


- [x] Se corrigió una prueba de ruta de skin que asumía insensibilidad a mayúsculas en todos los sistemas; ahora verifica la semántica detectada del volumen y cubre los dos comportamientos.
- [x] El resolvedor MSAL conserva la prioridad de una variable de entorno válida, pero cae de nuevo a la preferencia guardada cuando la variable existe y está mal formada.
- [x] Confirmado en Linux x64 y Linux ARM64 en [la ejecución 38316229989](https://github.com/MrLion303/negativelauncher/actions/runs/38316229989).


- [x] Añadida una guía de registro y autorización del Client ID MSAL con enlaces oficiales de CmlLib, Microsoft y Minecraft.
- [x] Los paneles de acceso y Ajustes → Cuentas incluyen un enlace directo a la guía; el error al abrir el navegador se comunica en el panel activo.
- [ ] Sigue pendiente comprobar en Linux real el retorno del navegador, el inicio de sesión Microsoft y el lanzamiento de Minecraft con un Client ID autorizado.


### Paridad de la galería de capturas

- [x] La galería multiplataforma combina capturas de las carpetas activas de cada instalación con las capturas archivadas tras eliminar una instalación, igual que WPF.
- [x] El recorrido portable filtra PNG/JPG/JPEG/BMP, recorre subcarpetas, omite entradas inaccesibles y no sigue directorios o archivos marcados como reparse point.
- [x] Se añadió una prueba compartida que comprueba una captura activa, una archivada y el descarte de un archivo de texto, sin necesidad de abrir la interfaz gráfica.
- [x] Confirmado con la matriz CI Linux x64 y Linux ARM64 de [la ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).


- [x] La eliminación de una instalación limpia también las capturas que estaban archivadas para ella, igual que Windows.
- [x] El archivador valida que la carpeta a borrar sea estrictamente un hijo de la raíz configurada y que la ruta apunte al subdirectorio `screenshots`; metadatos falsificados fuera de la raíz se ignoran.
- [x] Se añadieron pruebas para el borrado normal de archivos archivados y para rechazar una ruta de metadatos que apunta fuera del archivo.
- [x] Confirmadas las nuevas pruebas y la compilación en Linux x64 y Linux ARM64 en [la ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).


- [x] El lector de archivos archivados valida que cada metadato esté bajo la raíz y que su carpeta de capturas sea exactamente `<archivo>/screenshots`; los registros falsificados o externos se descartan.
- [x] El escáner también rechaza una carpeta raíz de capturas marcada como enlace simbólico, evitando recorrer árboles externos.
- [x] CI confirma compilación y pruebas compartidas de lectura segura de metadatos, galería y limpieza en ambas arquitecturas: [ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).


- [x] La eliminación de una instalación retira también su caché de iconos y fondos, igual que la referencia Windows; si un archivo temporal está bloqueado, la limpieza de caché no revierte el borrado de la instalación.


- [x] El panel de cuentas muestra usuario, UUID y estado de la cuenta seleccionada como en Windows; la selección se restaura a la cuenta activa al refrescar la lista.
- [x] Reautenticar queda deshabilitado para el perfil local sin conexión, y los estados de botón respetan la selección actual en lugar de reactivar acciones que no corresponden al perfil elegido.
- [x] La recompilación de la interfaz y las pruebas automatizadas pasan en Linux x64 y Linux ARM64: [ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).
- [ ] Sigue pendiente recorrer selección, reautenticación y cierre de sesión con una cuenta Microsoft real.


### Cabezas de cuenta en la lista de Microsoft

- [x] La lista de cuentas puede mostrar la cara y la capa exterior de la skin oficial usando un servicio portable y un conversor de recorte de Avalonia, sin dependencias de imagen WPF.
- [x] El servicio cachea por UUID, valida el PNG, limita su tamaño y solo acepta el host oficial `textures.minecraft.net`; las cargas se cancelan al refrescar la lista y no bloquean el acceso.
- [x] Pruebas sin red cubren URL oficial (conversión a HTTPS), host arbitrario y perfiles malformados.
- [x] XAML y pruebas validados en Linux x64 y Linux ARM64 en [la ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).


- [x] El cliente HTTP de las skins no sigue redirecciones; solo descarga desde el host oficial aprobado. Se añadieron pruebas para puertos inesperados, credenciales incrustadas y dominios similares que no son el host oficial.
- [x] La lista de cuentas ofrece altura suficiente para mostrar las tres cuentas con sus avatares.


- [x] El botón de cuenta actual y el desplegable rápido de cambio de cuenta usan los mismos avatares pixelados que Ajustes.
- [x] La carga de avatares del menú rápido tiene su propio token de cancelación para no interrumpir la carga del panel de Ajustes.


- [x] Los textos de carga y estado vacío de la galería ya describen tanto capturas de instalaciones activas como capturas archivadas.


- [x] Corregido el namespace de `CornerRadius` del avatar dinámico del menú rápido, detectado por la compilación de publicación antes de sacar paquetes.
- [x] Recompilación de UI y publicación de ambos destinos confirmadas en [CI, ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).


### Integridad de permisos al migrar almacenamiento

- [x] La copia de seguridad entre volúmenes conserva las marcas de tiempo de los archivos y, en Linux/macOS, los permisos Unix de archivos y carpetas.
- [x] Se añadió una prueba de regresión para asegurar que los bits de ejecución de un runtime Java sobreviven a una migración por copia.
- [x] Pruebas y empaquetado en ambas arquitecturas confirmados en [la ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183).

## Tanda de endurecimiento de Java y actualizaciones (12 de octubre de 2026)

- [x] La comprobación manual de Java ahora tiene un límite de 15 segundos; si el ejecutable no responde, el launcher intenta detener el proceso y muestra un error en lugar de esperar indefinidamente.
- [x] La búsqueda de Java en `PATH` se centralizó en un helper compartido que selecciona `java.exe` en Windows y `java` en sistemas Unix, admite entradas entre comillas e ignora directorios vacíos o inexistentes.
- [x] El botón de cerrar Minecraft solicita un cierre normal con el mecanismo del sistema: ventana principal en Windows y señal `SIGTERM` en Linux/macOS, antes de ofrecer el cierre forzado.
- [x] El selector rápido de cuentas se cierra al hacer clic fuera o al perder el foco, igual que en la versión Windows.
- [x] La configuración del perfil sin conexión muestra una vista previa PNG de la skin y la opción de quitarla queda pendiente hasta guardar, evitando borrar el archivo antes de confirmar el cambio.
- [x] Al reabrir Configuración se vuelve a cargar el perfil sin conexión guardado y se descartan cambios de skin no confirmados, evitando aplicar accidentalmente una eliminación pendiente.
- [x] Los ajustes de RAM se limitan según la memoria disponible del equipo y la ruta de Java personalizada queda desactivada cuando está activo el Java automático, siguiendo el comportamiento de Windows.
- [x] Se añadió una prueba Unix que inicia un proceso temporal y comprueba que termina tras recibir la solicitud de cierre normal.
- [x] La matriz de CI ejecuta ahora las pruebas compartidas en runners Linux x64 y Linux ARM64, además de publicar ambos paquetes.
- [x] Se añadieron pruebas de la resolución de Java por plataforma y de rutas `PATH` con espacios.
- [x] Confirmada en [la ejecución 38190098948](https://github.com/MrLion303/negativelauncher/actions/runs/38190098948), commit `6a3a16bc859501956fdc70524d459f67576b57cb`: pruebas compartidas, arranque gráfico y paquetes extraídos de Linux x64 y Linux ARM64 terminaron correctamente.

## Tanda de preparación para pruebas externas (11 de octubre de 2026)

- Se añadió un registro local de diagnóstico para excepciones de interfaz, inicio de sesión, mantenimiento, galería, preparación y lanzamiento. Está disponible desde Ajustes → Diagnóstico; no se envía automáticamente.
- La prueba gráfica Linux ahora exige una marca de inicialización completada, no solo que el proceso continúe vivo. La tarea conserva los registros del proceso y del propio launcher como artefactos descargables si la validación falla.
- La validación del loader ocurre antes de crear carpetas o descargar recursos. El runtime incluye preparación para Vanilla, Forge, NeoForge, Fabric y Quilt; CI prueba la normalización de nombres y compila los cinco RID, mientras el primer lanzamiento de cada loader/modpack real sigue pendiente de pruebas manuales.
- La preparación Vanilla comprueba Java una sola vez y completa el progreso sin repetir la misma operación. Los contadores globales siguen avanzando localmente cada segundo y consultan GitHub cada 30 segundos.
- La validación de sintaxis de CI revisa los workflows de compilación multiplataforma y publicación.

Esta tanda mejora la capacidad de probar y diagnosticar el port, pero no sustituye el inicio de sesión Microsoft real ni la prueba de juego en hardware Linux/macOS.


## Ciclo de vida concurrente de operaciones (12 de octubre de 2026)

- Se serializaron `Stop()` y `Dispose()` con el mismo bloqueo de ciclo de vida para evitar cancelar o liberar un origen mientras otra llamada lo usa.
- El token de cancelación se captura al construir el controlador y permanece consultable después de disponerlo; `WaitWhilePausedAsync()` usa ese token estable.
- `BeginPhase()` rechaza nuevas fases después de `Dispose()`; `Pause()`, `Resume()`, `Stop()` y `EndPhase()` posteriores son operaciones seguras sin efecto.
- Las pruebas de regresión cubren token posterior a la liberación, espera pausada iniciada después de liberar, rechazo de fases nuevas y 100 llamadas concurrentes a `Stop()` y `Dispose()`.
- [x] La compilación y pruebas del núcleo en Linux x64/ARM64 pasaron en [CI, ejecución 38358009101](https://github.com/MrLion303/negativelauncher/actions/runs/38358009101); la inspección visual y el lanzamiento real siguen pendientes en equipos Linux.

## Tanda de paridad de interfaz y recorrido automatizado (12 de octubre de 2026)

- [x] El workflow conserva la validación estática de manejadores, controles esenciales, dimensiones y base visual de la ventana contra la referencia WPF.
- [x] En Xvfb, el launcher completa la inicialización de datos en Linux x64 y Linux ARM64 y emite una marca explícita solo cuando supera el recorrido de interfaz.
- [x] El recorrido comprueba la compuerta de acceso y el perfil local sin conexión cuando aplica, las pantallas principales, la página Vanilla de desarrollador y la apertura/cierre de Configuración con restauración del contenido a su contenedor.
- [x] Se abre el diálogo real «Instalar modpack» y se cancela; el flujo de prueba no descarga manifiestos ni modifica el catálogo.
- [x] Se revisa la regla de cierre del selector rápido de cuentas al pulsar fuera, preservando el propio botón para alternar el menú.
- [x] Los ejecutables extraídos de los paquetes TAR.GZ de Linux x64 y Linux ARM64 repiten el arranque gráfico y el recorrido antes de publicarse como artefactos.
- [x] Todo lo anterior pasó en [la ejecución 38221613183](https://github.com/MrLion303/negativelauncher/actions/runs/38221613183), commit `61d0d7a9ef0f911a9f921b3c387f8b99b0f90144`.
- [ ] Sigue pendiente una comprobación interactiva en escritorios Linux reales, la comparación visual píxel por píxel y la validación del selector de cuenta con una cuenta real.
- [ ] Sigue pendiente el ciclo de extremo a extremo de Client ID Microsoft autorizado → retorno del navegador → descarga/preparación de Java y loaders → arranque de Minecraft y verificación dentro del juego.


## Tanda de recorrido adicional: cuentas y configuración OAuth (12 de octubre de 2026)

- [x] El smoke test activa el modo desarrollador de forma aislada y comprueba que el selector rápido de cuentas aparece en Vanilla, abre su menú real y verifica la acción para añadir una cuenta; no inicia un flujo OAuth ni requiere credenciales.
- [x] Al abrir Ajustes en Linux, el recorrido verifica que el panel de Client ID público de Microsoft esté disponible y que el contenido se restaure al contenedor original al cerrar la ventana.
- [ ] Sigue pendiente la prueba con una cuenta Microsoft real y un Client ID autorizado, incluida la apertura del navegador, el retorno a localhost y la selección/reautenticación de cuenta.
- [ ] Sigue pendiente la comparación visual píxel por píxel en escritorios físicos Linux x64 y ARM64; Xvfb comprueba el recorrido funcional de la UI, no la fidelidad visual de cada píxel.


## Contrato visual estático reforzado (12 de octubre de 2026)

- [x] La validación previa a la compilación comprueba frente a WPF los tokens de fondo principal, barra superior, barra lateral, borde exterior, acento celeste, altura de barra superior y ancho de navegación lateral.
- [x] La comprobación se suma al contrato existente de tamaño mínimo, dimensiones, título, tipografía y ventana sin bordes; se ejecuta antes de publicar ambos RID.
- [ ] Esta prueba detecta desvíos de estructura y paleta, pero no certifica equivalencia píxel por píxel. Aún se necesita una comparación de capturas en un escritorio Linux real con las mismas dimensiones, fuentes y recursos gráficos.


## Tanda de estabilidad de la consola de Minecraft (12 de octubre de 2026)

- [x] La consola agrupa las líneas recibidas de stdout y stderr en lotes de actualización de interfaz, en lugar de programar una actualización gráfica por cada línea.
- [x] La cola de registros pendientes queda limitada a 5.000 líneas para evitar un crecimiento indefinido de memoria si Minecraft produce registros más rápido de lo que la interfaz puede representarlos.
- [x] Los primeros mensajes no se descartan si llegan antes de que la ventana de consola esté visible; el vaciado se reintenta al abrirla.
- [x] Los dos recorridos de lanzamiento (Vanilla de desarrollador e instancia normal) utilizan el mismo drenaje de salida con manejo de excepciones, sin alterar los argumentos ni la preparación del proceso.
- [ ] El comportamiento de la consola debe observarse también durante una sesión de juego larga en un escritorio Linux real, con consola visible y oculta.


## Contrato de equivalencia de controles WPF/Avalonia (12 de octubre de 2026)

- [x] Se declara una tabla explícita de 26 controles y áreas funcionales del launcher original con sus equivalentes en Avalonia: navegación principal, lista de instancias, instalación de modpacks, galería, filtros, visor, selector de cuentas, progreso, controles de operación, botón de juego y estado.
- [x] La validación de CI comprueba que el control original existe en el XAML WPF de referencia y que el equivalente declarado existe en la interfaz Avalonia antes de publicar Linux x64 y ARM64.
- [ ] La equivalencia nominal no sustituye la validación de comportamiento por interacción ni la comparación visual en escritorio físico; esas pruebas continúan pendientes.


## Contrato automatizado de estabilidad de consola

- [x] CI comprueba que la consola mantiene la cola concurrente, el vaciado por lotes, el límite de memoria y el control de programación de vaciado.
- [x] CI comprueba que los dos puntos de lanzamiento llaman al drenaje compartido y que éste consume tanto stdout como stderr.
- [ ] Estas comprobaciones estáticas no sustituyen una sesión real prolongada de Minecraft ni la observación de los registros en pantalla.


## Tanda adicional de paridad de controles (12 de octubre de 2026)

- [x] La comprobación de equivalencias se amplió de 26 a 60 entradas incluyendo logo y fallback, fondos de inicio, galería y visor, cuenta rápida, aviso Microsoft, aviso de actualización, título principal, opciones de versión y controles de inicio de sesión Microsoft/offline.
- [x] Los nombres originales deben existir en la referencia WPF y los nombres de destino deben existir en Avalonia antes de compilar y publicar.
- [ ] Esto comprueba existencia y mapeo de controles; no demuestra por sí solo igualdad visual de píxeles ni equivalencia de cada acción.


## Tanda de interacción real de navegación (12 de octubre de 2026)

- [x] La prueba de escritorio virtual acciona los botones Inicio, Instancias y Galería en lugar de limitarse a cambiar de página mediante una llamada interna.
- [x] La prueba espera la visibilidad de cada destino y registra la comprobación antes de continuar con el recorrido.
- [ ] La interacción automatizada con Xvfb no sustituye la comprobación de escalado, ratón y renderizado en una sesión de escritorio real.


## Tanda de límites de memoria y paleta visual (12 de octubre de 2026)

- [x] La consola trunca líneas individuales superiores a 16.384 caracteres antes de almacenarlas, además de limitar la cantidad de líneas pendientes y el texto visible.
- [x] CI verifica que el límite por línea y su marca de truncado no desaparezcan accidentalmente.
- [x] El contrato visual de CI amplía la protección de paleta a ocho tokens adicionales compartidos: superficie de navegación, separador, texto de versión, texto de instancia seleccionada, acento de advertencia, botones celestes, progreso y texto de cancelación.
- [ ] Las comprobaciones de tokens y estructura no equivalen a una comparación de capturas píxel por píxel.


## Tanda de prueba del botón real de Configuración (actualizada el 3 de diciembre de 2026)

- [x] El smoke test abre Configuración pulsando el botón de navegación real, en lugar de invocar directamente el método interno.
- [x] Ajustes se muestra como una página dentro de `MainWindow`; no se crea una ventana adicional.
- [x] La prueba verifica que `SettingsPage.GetVisualRoot()` sea la ventana principal, para evitar que vuelva a separarse en otra ventana.
- [ ] La revisión manual pendiente es comparar la composición, el desplazamiento y el escalado de Ajustes en macOS y Linux reales.


## Tanda de instalación desde el botón real (12 de octubre de 2026)

- [x] La prueba de interfaz abre el diálogo de instalación pulsando el botón + real de la navegación lateral.
- [x] El diálogo se cancela sin iniciar descargas ni modificar el catálogo, y la prueba espera a que se cierre.
- [ ] La instalación efectiva de un modpack aún requiere un catálogo válido y una prueba de descarga e instalación completa.


## Comparación de propiedades visuales concretas (12 de octubre de 2026)

- [x] CI compara valores exactos de 43 propiedades en ocho controles emparejados: panel central, título, texto de instancia, panel Vanilla, logo y tres botones de galería.
- [x] Se comparan tamaños, márgenes, padding, colores, bordes, tipografía y textos cuando el atributo tiene la misma representación en WPF y Avalonia.
- [ ] Los estilos que dependen del tema del sistema, fuentes instaladas y renderizado final aún requieren comparación de capturas en escritorio real.


## Corrección del visor de capturas y paridad ampliada (12 de octubre de 2026)

- [x] El visor de Avalonia recupera la estructura de Windows: flechas laterales, título y botón de eliminación/cierre en la cabecera, imagen centrada y metadatos debajo.
- [x] Se igualaron el tamaño tipográfico del título (14) y el color del texto de metadatos (#AAB4BE) con la referencia WPF.
- [x] La comprobación visual ahora compara 86 propiedades concretas en 17 controles emparejados, incluidos cuenta rápida, estado de juego, opciones de instancia, filtros y visor.
- [ ] La paridad final de composición aún debe verificarse con capturas comparables de ambos sistemas operativos.


### Corrección de compatibilidad del visor

- [x] Se reemplazaron las propiedades de extremos de trazo específicas de WPF por `StrokeLineCap="Round"`, compatible con los controles de formas de Avalonia.
- [x] La compilación y el recorrido gráfico pasan en x64 y ARM64 en [la ejecución 38316229989](https://github.com/MrLion303/negativelauncher/actions/runs/38316229989).


## Ajustes adicionales de paridad de navegación, progreso y login (12 de octubre de 2026)

- [x] Se corrigieron los destinos de equivalencia para que el botón + de WPF se relacione con `ModpacksNav`, el contador de galería con `GalleryCountText` y el progreso visible con `GameProgress`/`GameStatus`, no con contenedores auxiliares ocultos.
- [x] Se alinearon las alturas de los botones Microsoft (46), Entrar (44) y Volver (38), así como fondo y margen del estado de login.
- [x] El contrato visual compara ahora 105 propiedades en 22 controles equivalentes.
- [ ] Los efectos de los estilos de controles que dependen del tema del sistema todavía requieren revisión en escritorio real.


## Corrección funcional del panel de progreso (12 de octubre de 2026)

- [x] El mensaje y la barra de progreso globales dejan de estar dentro de un StackPanel permanentemente oculto.
- [x] `BeginRuntimeOperation`, `HideRuntimeOperationControls` y `EndRuntimeOperation` muestran y ocultan explícitamente el panel de progreso durante el ciclo de operación.
- [x] El smoke test comprueba que al comenzar una operación se muestran mensaje, progreso y acciones, y se oculta Jugar; al terminar, la interfaz vuelve al estado normal.
- [x] CI compara 120 propiedades visuales concretas en 28 controles emparejados.


## Validación de valores del panel de progreso (12 de octubre de 2026)

- [x] El smoke test verifica que el panel, la pista y la barra son visibles durante una operación simulada, que la barra acepta un valor de progreso y que la interfaz se restablece al terminar.
- [x] El contrato visual compara también la propiedad de relleno equivalente entre WPF (`Background`) y Avalonia (`Foreground`) para la barra de progreso.
- [x] Se amplió la comparación a 122 propiedades en 28 controles.


## Espaciado de inicio de sesión (12 de octubre de 2026)

- [x] Eliminado el espaciado global adicional en los contenedores principales de la pantalla de acceso.
- [x] Igualados los márgenes del logo y el eslogan con la referencia WPF.
- [ ] Pendiente de comparación por captura en escritorio Linux real con idénticas dimensiones y escala.


## Controles flotantes de cuenta y advertencia (12 de octubre de 2026)

- [x] CI compara la posición, el margen, el padding, el color y el cursor de la advertencia de cuenta entre WPF y Avalonia.
- [x] CI compara el ancho y la alineación del contenedor del selector rápido de cuentas.
- [ ] El comportamiento final con escalado de pantalla y fuentes del escritorio sigue pendiente de revisión manual.


## Transiciones del formulario de acceso en el smoke test (12 de octubre de 2026)

- [x] Antes del acceso sin conexión, se comprueba que las opciones de cuenta estén visibles y el formulario de usuario esté cerrado.
- [x] Después de elegir el modo sin conexión, se comprueba que se muestre el formulario de nombre de usuario y se oculten las opciones anteriores.
- [ ] El inicio de sesión Microsoft real sigue dependiendo de un Client ID autorizado y de una cuenta de prueba.


## Retorno a las opciones de cuenta (12 de octubre de 2026)

- [x] El smoke test comprueba el botón Volver: se restaura el panel de opciones y se oculta el formulario sin conexión.
- [x] La prueba vuelve a abrir el formulario antes de completar el acceso, verificando que la navegación entre ambos estados es reversible.
- [ ] La autenticación Microsoft sigue pendiente de una prueba con credenciales y Client ID autorizados.


## Recorrido de controles críticos de Configuración (12 de octubre de 2026)

- [x] CI comprueba que desactivar Java automático habilita la ruta personalizada y que activarlo la deshabilita.
- [x] CI comprueba que activar/desactivar argumentos JVM personalizados habilita o bloquea el campo correspondiente.
- [x] CI modifica el control de RAM y verifica que la etiqueta muestre el valor seleccionado.
- [x] La prueba restaura los valores originales de Java, argumentos y RAM antes de cerrar Configuración.
- [x] Las pruebas del núcleo, compilación, arranque gráfico y recorrido de la aplicación empaquetada pasaron en Linux x64 y ARM64 en [la ejecución 38315645391](https://github.com/MrLion303/negativelauncher/actions/runs/38315645391).
- [ ] Esta cobertura automatizada no sustituye la revisión de la interacción y el escalado visual en escritorios Linux reales.


## Normalización de rutas de Java personalizado (12 de octubre de 2026)

- [x] Las rutas personalizadas se normalizan a rutas absolutas antes de preparar el runtime o crear el proceso de Minecraft.
- [x] Las rutas vacías e inexistentes se rechazan antes de intentar lanzar el juego.
- [x] Se añadieron pruebas de regresión para ruta relativa válida, ruta inexistente y valor vacío.
- [x] Pruebas del núcleo, compilación, arranque gráfico, paquete extraído y publicación de Linux x64 y ARM64 pasaron en [CI, ejecución 38315949610](https://github.com/MrLion303/negativelauncher/actions/runs/38315949610).
- [ ] La validación final del runtime sigue necesitando un lanzamiento real de Minecraft con Java en un escritorio Linux.


## Resultado real del diálogo de instalación en CI (12 de octubre de 2026)

- [x] La prueba conserva el `TaskCompletionSource` asociado a la ejecución real de `ShowDialog<string?>`.
- [x] Tras cerrar el diálogo, el smoke test espera el resultado real de la tarea y exige que sea `null`; ya no devuelve `null` desde un helper que lo simulaba.
- [x] Las excepciones del diálogo se propagan también a la tarea de prueba, evitando que una excepción quede oculta por el manejador `async void`.
- [ ] La descarga e instalación de un modpack real sigue pendiente de un catálogo válido y una prueba completa en un entorno autorizado.


## Tanda de validación OAuth y ciclo de vida de operaciones (12 de octubre de 2026)

- [x] La prueba gráfica de Linux comprueba que la compilación sin Client ID informa que Microsoft no está incluido y no pide al jugador que lo configure.
- [x] El smoke test de acceso continúa después de restaurar el estado de la pantalla y completa el flujo sin conexión.
- [x] El smoke test de acceso continúa después de restaurar el estado de la pantalla y completa el flujo sin conexión.
- [x] El controlador de operaciones inicializa el token de cancelación en el constructor y serializa las operaciones de ciclo de vida; se añadieron pruebas de regresión para la cancelación y disposición.
- [x] Las pruebas compartidas del núcleo, el arranque gráfico, el paquete extraído y la publicación pasaron en Linux x64 y Linux ARM64 en [CI, ejecución 38321221843](https://github.com/MrLion303/negativelauncher/actions/runs/38321221843).
- [x] La referencia Windows x64 compiló correctamente en [ejecución 38321221912](https://github.com/MrLion303/negativelauncher/actions/runs/38321221912).
- [ ] La autenticación real sigue pendiente de registrar y autorizar el Client ID para Xbox/Minecraft, configurar la variable del publicador y probar una cuenta Microsoft.
- [ ] Sigue pendiente la verificación visual píxel por píxel en escritorios físicos y el lanzamiento real de Minecraft dentro del juego.


## Equivalencia de fondos personalizados de instancia y controles de interfaz (12 de octubre de 2026)

- [x] Se documenta la correspondencia del fondo personalizado WPF `InstanceBackgroundImage` / `InstanceBackgroundOverlay` con `HomeBackgroundImage` / `HomeBackgroundOverlay` en Avalonia.
- [x] El workflow comprueba el contrato de descarga/caché del fondo por ID, la protección frente a selecciones obsoletas, el overlay oscuro y la ocultación/restauración del panel central.
- [x] El mapa estático de paridad añade equivalencias para el nombre de versión del launcher y el texto del botón de eliminación de capturas.
- [x] Las comprobaciones de eventos, equivalencias y contrato del fondo, las pruebas compartidas, la compilación, el arranque gráfico y la prueba de los paquetes extraídos pasaron en Linux x64 y ARM64 en [CI, ejecución 38321476957](https://github.com/MrLion303/negativelauncher/actions/runs/38321476957).
- [ ] Sigue pendiente la inspección visual manual de fondos personalizados, escalado, tipografía y alineación en escritorios Linux reales.


## Recorrido adicional de galería, contador y temas en Linux (13 de octubre de 2026)

- [x] Tras recargar las instalaciones, CI comprueba que el contador de Inicio y el estado vacío correspondan a la lista cargada.
- [x] La galería verifica que el contador de capturas, los filtros aplicados y el mensaje de estado vacío reflejen los datos cargados.
- [x] El recorrido gráfico cambia por las seis vistas previas de tema festivo, comprueba sus acentos y efectos, verifica que solo el aniversario habilite el área interactiva de globos y regresa a la vista automática.
- [x] El smoke test desactiva y reactiva los temas festivos, comprueba que la apariencia base se restaure y repone las preferencias temporales.
- [x] CI pausa, reanuda y detiene una operación desde los controles visibles, y comprueba el estado de botones y mensajes durante cada transición.
- [x] La galería usa dos capturas PNG temporales para probar el escaneo anidado, filtros, orden cronológico, visor y navegación. Cancelar la confirmación de borrado conserva archivos y selección; confirmar borra solo los fixtures y actualiza contador, estado vacío y mensaje.
- [x] El diálogo de modpacks rechaza códigos vacíos/cortos y normaliza mayúsculas sin consultar el catálogo; el cierre cancelado no inicia descargas.
- [x] El botón de borrado individual del visor usa la confirmación real y, al aceptar, elimina solo la captura temporal, cierra el visor y refresca contador/estado vacío; validado en la misma [ejecución CI 38359771980](https://github.com/MrLion303/negativelauncher/actions/runs/38359771980).
- [x] La consola recibe stdout y stderr de un proceso Linux local, permite limpiar la vista y se cierra al terminar ese proceso.
- [ ] La inspección visual final de escalado, tipografía, animaciones y respuesta del puntero sigue pendiente en escritorios Linux físicos.
- [x] El smoke espera el ciclo del dispatcher antes de validar la conversión a mayúsculas del campo de modpack. La matriz completa, construida y ejecutada sobre Ubuntu 22.04 x64/ARM64 (incluidos arranque gráfico, borrado de fixtures y paquetes extraídos) y lógica compartida Windows/Linux, pasó en [CI, ejecución 38359771980](https://github.com/MrLion303/negativelauncher/actions/runs/38359771980).

## Inicio efectivo de Minecraft Vanilla desde el runtime Linux (13 de octubre de 2026)

Este resultado actualiza las notas anteriores que pedían demostrar cualquier lanzamiento de Minecraft en Linux. La cobertura demostrada aquí es **Vanilla 1.20.1, Linux x64, perfil sin conexión bajo Xvfb**; no equivale a validar autenticación, un mundo, modpacks o la apariencia en un escritorio físico.

- [x] CI ejecuta el flujo compartido real: descarga/preparación de Minecraft mediante `MinecraftRuntimeService.PrepareAsync`, selección de Java 17 instalado en el runner e inicio por `LaunchOfflineAsync`.
- [x] El log del cliente contiene `Setting user: NegativeLauncherRuntimeSmoke`; el proceso permanece abierto durante 20 segundos tras inicializar el perfil y después se termina y se limpia la instancia temporal.
- [x] CI completo en [ejecución 38360959766](https://github.com/MrLion303/negativelauncher/actions/runs/38360959766): los seis jobs pasaron; incluye smoke del cliente en Linux x64, publicación y arranque/paquete en Linux x64 y ARM64, pruebas compartidas Linux x64/ARM64/Windows x64 y validación del workflow.
- [ ] Sigue pendiente abrir y probar el launcher y Minecraft en un escritorio Linux físico, comprobar controles/escalado y entrar a una sesión de juego.
- [ ] La autenticación Microsoft real requiere un Client ID autorizado y una cuenta de prueba; esta validación usó deliberadamente un perfil offline.
- [ ] Sigue pendiente instalar y lanzar un modpack real con el catálogo autorizado.
- [ ] No se ha comprobado todavía el runtime de Minecraft en ARM64; la prueba de cliente de esta tanda se limita a x64.

## Persistencia y carga gráfica del runtime Minecraft en Linux (13 de octubre de 2026)

- [x] El smoke de Linux x64 recarga la instancia desde almacenamiento tras `PrepareAsync`, verifica el estado instalado y `LaunchVersionName`, e inicia Minecraft usando la instancia recargada.
- [x] El log real confirma `Setting user: NegativeLauncherRuntimeSmoke` y `Backend library: LWJGL version 3.3.1 build 7`; el cliente permanece activo 20 segundos más y `latest.log` se conserva como diagnóstico.
- [x] La matriz completa en [CI, ejecución 38361956649](https://github.com/MrLion303/negativelauncher/actions/runs/38361956649) pasó en los seis jobs: smoke Minecraft x64, publicación/arranque/paquete x64 y ARM64, pruebas compartidas Linux x64/ARM64/Windows x64 y sintaxis del workflow.

## Instalación de modpack fixture y arranque Forge en Linux (13 de octubre de 2026)

- [x] El smoke prepara un ZIP de prueba en la caché y llama al `ModpackInstallerService` real; comprueba que el archivo administrado queda instalado en la instancia antes de iniciar el runtime.
- [x] `MinecraftRuntimeService.PrepareAsync` instala Vanilla 1.20.1 y Forge 47.4.0 con Java 17; después recarga el estado persistido y lanza ambos clientes bajo Xvfb.
- [x] Los logs de Forge confirman `ModLauncher` con `1.20.1-forge-47.4.0`, `Setting user: NegativeLauncherForgeSmoke`, LWJGL 3.3.1 y `MinecraftForge v47.4.0 Initialized`; el juego se mantiene vivo 20 segundos.
- [x] Los seis jobs, la instalación fixture, los arranques Vanilla/Forge y el logger resumido del smoke pasaron en [CI, ejecución 38363272484](https://github.com/MrLion303/negativelauncher/actions/runs/38363272484).
- [ ] Esta prueba usa un ZIP fixture en caché; todavía hace falta una descarga completa de un modpack real del catálogo autorizado y su verificación dentro de una sesión de juego.
- [ ] Sigue pendiente la validación interactiva en escritorio Linux físico, OAuth Microsoft con Client ID autorizado y runtime Minecraft en Linux ARM64.

## Verificación Linux y estado actual de OAuth (13 de octubre de 2026)

- [x] La [ejecución 38479401748](https://github.com/MrLion303/negativelauncher/actions/runs/38479401748) pasó sus 9 trabajos en el código `6928d75e6f095f26ee3ab932b5778751ef8a5532`: lógica compartida, runtime y paquete Linux x64/ARM64, macOS, Windows y sintaxis de workflows.
- [x] El smoke del runtime instaló y arrancó sin conexión Vanilla, Forge 47.4.0, NeoForge 1.20.2, Fabric y Quilt en Linux x64 y ARM64.
- [x] CI generó y probó el paquete universal `NegativeLauncher-Linux`; puede descargarse desde la pestaña Artifacts de la ejecución.
- [x] La comprobación de la compilación informó `NEGATIVE_LAUNCHER_MSAL_CLIENT_ID_CONFIGURED=false` en Linux x64 y ARM64. El launcher no solicita el identificador al jugador; el acceso Microsoft queda deshabilitado en esos paquetes y el acceso sin conexión permanece disponible.
- [ ] El registro y la autorización/allowlist de la aplicación Microsoft siguen pendientes. Después hay que configurar la variable del publicador, generar otro paquete y probar el inicio de sesión real con una cuenta Microsoft.
- [ ] Sigue pendiente validar visualmente la interfaz y el juego en escritorios Linux físicos.

