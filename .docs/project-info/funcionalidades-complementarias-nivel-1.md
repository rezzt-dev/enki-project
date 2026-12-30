# FUNCIONALIDADES COMPLEMENTARIAS DE NIVEL 1

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


Implementación de las cuatro propuestas de nivel 1 del [índice de funcionalidades complementarias](../agent-docs/indice-funcionalidades-complementarias.md): `FC-01`, `FC-02`, `FC-03` y `FC-04`. Todas siguen el patrón del proyecto: referencias a las entidades reales, sin almacenes paralelos, composición manual en `MainWindowViewModel` y escrituras en el vault por los caminos ya comprobados.

## FC-01 · ELEMENTOS FIJADOS

- **Qué fija:** notas, tableros Kanban, sesiones y vistas guardadas de Notas. Máximo `PinnedItemsService.MaximumItems` (30).
- **Dónde se fija:** menú contextual de las tarjetas de nota (vista completa) y de las notas del árbol (vista simplificada), botón de chincheta junto al selector de sesión, botón «fijar» del panel de vistas guardadas, menú de cada tablero en su selector y paleta de comandos («fijar la nota actual»).
- **Dónde se ve:** bloque «Fijados» del Dashboard, lista «Fijados» al principio del panel de carpetas de Notas (solo si hay alguno), comandos «abrir fijado: …» en la paleta y chincheta en el selector rápido (`Ctrl+P`), que además ordena primero las notas fijadas.
- **Persistencia:** `VaultSettings.PinnedItems` en `<vault>/.enki/settings.json`. Cada `PinnedItem` guarda el tipo y una referencia: ruta relativa al vault con `/` para las notas, identificador para tableros y sesiones, nombre para las vistas guardadas.
- **Renombrar y mover:** `VaultService.NoteRelocated` (renombrar o mover una nota) y `VaultService.FolderChanged` (renombrar o mover una carpeta) actualizan las referencias.
- **Referencias débiles:** si el destino desaparece fuera de Enki, el elemento se queda atenuado como «no disponible» y se avisa una sola vez (`PinnedItem.MissingNotified`). Si vuelve con la siguiente sincronización, la marca se limpia. Una nota de una sesión bloqueada se muestra con candado y abre la sesión en Notas.
- **Código:** `services/PinnedItemsService.cs`, `viewmodels/common/PinnedListViewModel.cs`, `viewmodels/notes/NotesViewModel.Pinned.cs`, `viewmodels/shell/MainWindowViewModel.Pinned.cs`, `views/notes/PinnedPanelView.axaml`.

## FC-02 · UN DÍA COMO HOY Y NOTA AL AZAR

- **Bloque «Redescubrir» del Dashboard:** «un día como hoy» lista hasta cuatro notas creadas o editadas en este mismo día y mes de años anteriores; «nota al azar» propone una nota que no cambia en todo el día (semilla diaria) hasta pulsar «otra».
- **Fecha de una nota:** por este orden, el nombre de la nota diaria (también con la plantilla del vault), una propiedad `created`, `creado`, `date` o `fecha` y, como fecha de edición, la última modificación. La fecha de creación del sistema de archivos no se usa porque no es fiable tras sincronizar. El 29 de febrero aparece el 28 en los años no bisiestos.
- **Filtros:** popover de la cabecera del bloque con ámbito (vault o vault y sesiones desbloqueadas), etiqueta y antigüedad mínima. Se guardan en `VaultSettings.RediscoverIncludeSessions`, `RediscoverTag` y `RediscoverMinAgeDays`. Las sesiones bloqueadas nunca se leen.
- **Activación:** el bloque se oculta o se muestra desde `ajustes > dashboard`, como el resto; oculto, no se lee ninguna nota.
- **Paleta de comandos:** «abrir una nota al azar» elige cada vez una distinta con los mismos filtros.
- **Código:** `services/NoteRediscovery.cs` (lógica pura) y `viewmodels/dashboard/DashboardViewModel.Rediscover.cs`. Las notas se leen en el mismo recorrido de fondo que el resumen del vault.

## FC-03 · CAPTURA CON FECHAS EN LENGUAJE NATURAL

- **Intérprete:** `NaturalLanguageCaptureParser`, local, determinista y sin IA. Entiende español e inglés a la vez en la primera línea de la captura.
- **Fechas:** `hoy`, `mañana`, `pasado mañana`, días de la semana, `la semana que viene`, `fin de semana`, `en 3 días`, `dentro de dos semanas`, `15 de marzo`, `march 15`, `2026-12-24` y fechas numéricas `15/03`, que se leen como día/mes salvo con una cultura que escriba mes/día (en-US). Los nombres de mes solo cuentan junto a un número de día, porque «may» o «march» son palabras corrientes en inglés.
- **Horas:** `10h`, `17h30`, `10:30`, `a las 10`, `a las 7 de la tarde`, `at 5pm`, `mediodía`. Una hora sin fecha es hoy si aún no ha pasado y mañana si ya pasó.
- **Prioridad y etiquetas:** `!alta`, `!media`, `!baja`, `!high`, `!medium`, `!low`, `!1`, `!2`, `!3` y `#etiqueta`.
- **Vista previa obligatoria:** en la mini-ventana global y en el popup de la bandeja se ve el título que se guardará y un chip por cada elemento entendido. Pulsar un chip lo ignora y su texto vuelve al título. Se gobierna desde `ajustes > general > captura rápida`: un interruptor general (`AppSettings.QuickCaptureNaturalLanguageEnabled`) y uno por tipo (`QuickCaptureParseDates`, `QuickCaptureParsePriority`, `QuickCaptureParseTags`), por instalación y con efecto inmediato. Un tipo apagado se queda como texto del título; con todo apagado no hay vista previa y se guarda lo escrito. Sin fechas desaparece el destino «recordatorio» (la preferencia guardada no se pierde).
- **Destinos:** la tarjeta Kanban recibe vencimiento, prioridad y etiquetas; la nota de `Inbox/` recibe `tags`, `due` y `priority` en el frontmatter; el nuevo destino «recordatorio» exige una fecha (sin hora, a las 09:00) y avisa de que no guarda etiquetas ni prioridad.
- **Línea de comandos:** `enki --capture` no interpreta nada, porque no hay vista previa. Si el último destino elegido era un recordatorio, la idea va a `Inbox/`.
- **Código:** `services/NaturalLanguageCaptureParser.cs`, `services/QuickCaptureService.cs`, `viewmodels/shell/QuickCaptureViewModel.cs`, `views/shell/QuickCapturePreviewView.axaml`.

## FC-04 · SNIPPETS Y EXPANSOR DE TEXTO

- **Almacén:** un archivo Markdown por snippet en `<vault>/.enki/snippets/`. El nombre del archivo es la abreviatura: `firma.md` se escribe `;firma`. Viajan con el vault y se pueden editar con cualquier editor.
- **Expansión:** escribir `;nombre` y pulsar espacio (que se conserva) o tabulador (que se consume). La abreviatura tiene que ir al principio de línea o tras un espacio o un signo de apertura, así que `url;firma` no se expande. Es un único paso de deshacer.
- **Exclusiones:** frontmatter, bloques de código cercados y código en línea.
- **Variables:** las de las plantillas (`NoteTemplateRenderer`): `{{date}}`, `{{time}}`, `{{datetime}}`, `{{weekday}}`, `{{title}}` con el título de la nota abierta y `{{cursor}}` para colocar el cursor.
- **Menú `/`:** al filtrar, los snippets que coinciden aparecen detrás de los comandos.
- **Ajustes:** tarjeta «snippets» en `ajustes > notas y editor` con el interruptor `expandir al escribir` (`AppSettings.EditorSnippetsEnabled`), la lista, un formulario para crear, editar, renombrar y borrar, y el acceso a la carpeta.
- **Código:** `services/SnippetService.cs` (almacén y `SnippetExpander`), `viewmodels/editor/EditorViewModel.Snippets.cs`, `views/editor/EditorView.Editing.cs` y `viewmodels/settings/SettingsViewModel.Snippets.cs`.

## DASHBOARD

`DashboardLayoutEngine.DefaultSectionOrder` es ahora la única lista de secciones; la usan el Dashboard, `ajustes > dashboard` y los perfiles de personalización. «Fijados» y «Redescubrir» son secciones compactas sin hueco propio en las plantillas: con una plantilla, las compactas sobrantes comparten filas de hasta tres bajo ella. Una sola sobrante sigue ocupando toda la fila, como hasta ahora «Hábitos».

## PRUEBAS

- `NaturalLanguageCaptureParserTests`, `QuickCaptureDetailsTests` y `QuickCapturePreviewTests`.
- `PinnedItemsServiceTests` y `PinnedItemsViewModelTests`.
- `NoteRediscoveryTests` y casos de «Redescubrir» en `DashboardViewModelTests`.
- `SnippetServiceTests` y `EditorSnippetsTests`.
- Casos de filas compartidas en `DashboardLayoutEngineTests`.

## LIMITACIONES CONOCIDAS

- El intérprete de fechas solo cubre español e inglés; el resto de idiomas de la interfaz pueden escribir en cualquiera de los dos.
- El formulario rápido del calendario y las herramientas del asistente todavía no usan el intérprete.
- Los cambios de ruta hechos fuera de Enki no se siguen: el fijado queda como no disponible hasta que el archivo vuelve o se quita.
