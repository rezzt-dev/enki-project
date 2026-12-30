# FUNCIONALIDADES DE DIFICULTAD BAJA (NIVELES 1 Y 2)

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> doce funcionalidades que se apoyan casi por completo en piezas ya existentes. escala y supuestos en [`01-criterios-y-estado-actual.md`](01-criterios-y-estado-actual.md). resumen en [`00-indice.md`](00-indice.md).

---

## NIVEL 1: MUY BAJA (2 A 5 DIAS)

### FC-01. ELEMENTOS FIJADOS

- **referencia:** favoritos de notion, atajos de evernote, marcadores de obsidian.
- **que es:** fijar notas, tableros kanban, sesiones y busquedas guardadas en una lista de accesos al principio del arbol de notas y como bloque del dashboard.
- **relacion con enki:** la barra lateral ya admite hasta tres accesos fijados a secciones (`SidebarSectionCatalog`); esto lleva la misma idea al contenido. el quick switcher puede priorizar lo fijado.
- **base reutilizable:** `VaultSettings` (por vault), `DashboardLayoutEngine`, `QuickSwitcherViewModel`, `NoteTreeItemViewModel`.
- **trabajo nuevo:** lista de referencias por ruta o identificador en `VaultSettings` (nunca una copia), icono de chincheta en el menu contextual, bloque de dashboard y limpieza de referencias cuando la nota se mueve o desaparece.
- **riesgos:** rutas rotas tras renombrar o cambios externos en el vault; tratarlas como referencias debiles y avisar una vez.
- **dificultad / tiempo / valor:** nivel 1 · 2 a 3 dias · valor medio.
- **dependencias:** ninguna. mejora con `FC-08`.

### FC-02. UN DIA COMO HOY Y NOTA AL AZAR

- **referencia:** «on this day» de day one, nota aleatoria de obsidian, reaparicion de readwise.
- **que es:** bloque de dashboard y comando que muestran las notas creadas o editadas en la misma fecha de años anteriores, y abren una nota al azar con filtros (sesion, etiqueta, edad de la nota).
- **relacion con enki:** devuelve valor al contenido antiguo sin tocarlo y complementa las notas diarias, que ya guardan una nota por fecha.
- **base reutilizable:** `VaultNoteCache`, `DailyNoteService`, `DashboardSectionViewModel`, `CommandPaletteViewModel`.
- **trabajo nuevo:** selector con semilla diaria (para que el bloque no cambie en cada repintado), exclusion de sesiones bloqueadas, ajuste para activarlo.
- **riesgos:** las fechas de creacion del sistema de archivos no son fiables tras sincronizar; preferir el nombre de la nota diaria o una propiedad `created`.
- **dificultad / tiempo / valor:** nivel 1 · 2 a 3 dias · valor medio.
- **dependencias:** ninguna.

### FC-03. CAPTURA CON FECHAS EN LENGUAJE NATURAL

- **referencia:** todoist, things, fantastical.
- **que es:** al escribir en la captura rapida «llamar al dentista mañana 10h !alta #salud», enki interpreta fecha, hora, prioridad y etiqueta y crea la tarjeta o el recordatorio ya completo, con vista previa de lo entendido antes de guardar.
- **relacion con enki:** `QuickCaptureService` hoy solo crea una nota en `Inbox/` o una tarjeta; esto añade el recordatorio como destino y convierte la captura en el punto de entrada de todos los modulos. el mismo parser sirve al formulario rapido del calendario y a las herramientas del asistente.
- **base reutilizable:** `QuickCaptureViewModel`, `KanbanPriority`, `NoteTagHelper`, `ReminderService`, `CalendarQuickCreateViewModel`.
- **trabajo nuevo:** parser determinista y local de fechas relativas y absolutas por idioma, vista previa editable, pruebas tabulares por idioma. empezar por español e ingles y ampliar.
- **riesgos:** ambiguedad de formatos entre idiomas (por ejemplo, `en-us` frente a `en-gb`); por eso la vista previa es obligatoria y no se crea nada sin confirmar. no usar ia para esto.
- **dificultad / tiempo / valor:** nivel 1 · 3 a 5 dias · valor alto.
- **dependencias:** ninguna. es la base de `FC-18`.

### FC-04. SNIPPETS Y EXPANSOR DE TEXTO

- **referencia:** textexpander, templater de obsidian.
- **que es:** abreviaturas definidas por el usuario (`;firma`, `;reu`) que se expanden al teclearlas en el editor, con variables de fecha, titulo y posicion del cursor.
- **relacion con enki:** comparte el motor de variables de las plantillas y la lista de comandos `/`; no introduce un lenguaje nuevo.
- **base reutilizable:** `NoteTemplateRenderer`, `SlashCommandsViewModel`, `EditorPreferences`.
- **trabajo nuevo:** almacen en `<vault>/.enki/snippets/` como markdown (portable con el vault), disparador tras espacio o tabulador, pantalla en `ajustes > editor`, exclusion dentro de bloques de codigo y propiedades.
- **riesgos:** falsos disparos; mitigacion: delimitador obligatorio (`;`) y desactivacion en codigo.
- **dificultad / tiempo / valor:** nivel 1 · 3 a 4 dias · valor medio.
- **dependencias:** ninguna.

---

## NIVEL 2: BAJA (5 A 9 DIAS)

### FC-05. TRIAJE DE LA BANDEJA DE ENTRADA

- **referencia:** bandeja de gtd, things, «mas tarde» de slack.
- **que es:** modo que muestra una a una las notas de `Inbox/` y permite, con una tecla cada una: mover a una sesion o carpeta, convertir en tarjeta, programar un recordatorio, etiquetar, enlazar o archivar.
- **relacion con enki:** cierra el ciclo de la captura rapida: hoy el dato entra en `Inbox/` pero no existe un flujo para vaciarla. todas las acciones operan sobre las entidades reales.
- **base reutilizable:** `QuickCaptureService`, `VaultService.Transfer`, `KanbanService`, `ReminderService`, `TagManagerService`, `ToastService` (deshacer).
- **trabajo nuevo:** vista de una sola nota con atajos, contador «quedan n», deshacer por accion, comando en la paleta y bloque de dashboard «bandeja: n pendientes».
- **riesgos:** mover notas con enlaces entrantes; verificar que el vault actualiza los wikilinks al mover y cubrirlo con pruebas.
- **dificultad / tiempo / valor:** nivel 2 · 5 a 7 dias · valor alto.
- **dependencias:** ninguna. mejora con `FC-03` y `FC-08`.

### FC-06. REVISION DIARIA Y SEMANAL GUIADA

- **referencia:** ritual de planificacion de sunsama, revision semanal de gtd, reflect.
- **que es:** asistente paso a paso (vencido, bandeja, notas de la semana, habitos, proximos siete dias) que termina creando una nota de revision con el resumen.
- **relacion con enki:** reune datos de todos los modulos sin copiarlos. el calculo del resumen ya existe en la herramienta `get_briefing` del asistente y en las estadisticas.
- **base reutilizable:** `StatisticsAggregationService`, `CalendarAggregationService`, `HabitService`, `DailyNoteService`, `NoteTemplateService`.
- **trabajo nuevo:** extraer el calculo del resumen a un servicio sin ia, pasos configurables, plantilla de la nota de revision y recordatorio recurrente opcional.
- **riesgos:** el tono; sin puntuaciones ni mensajes de culpa (filosofia del proyecto).
- **dificultad / tiempo / valor:** nivel 2 · 5 a 7 dias · valor alto.
- **dependencias:** ninguna. mejora con `FC-05` y `FC-13`.

### FC-07. SALUD DEL VAULT

- **referencia:** plugins de obsidian (huerfanas, linter), limpieza de almacenamiento de evernote.
- **que es:** informe local de enlaces rotos, notas huerfanas, titulos duplicados, notas vacias, adjuntos sin uso y ficheros muy grandes, con accion de arreglo por lotes y confirmacion.
- **relacion con enki:** usa el analisis de enlaces del grafo y la deteccion de enlaces rotos del editor; los adjuntos sin uso complementan la seccion de archivos.
- **base reutilizable:** `SessionGraphAnalysisService`, `WikiLinkParser`, `VaultNoteCache`, `NoteAttachmentService`, papelera comun.
- **trabajo nuevo:** `VaultHealthService`, pantalla en `ajustes > mantenimiento`, acciones por lote con papelera e historial y exportacion del informe a una nota.
- **riesgos:** falsos positivos en adjuntos que se usan desde fuera del vault; nunca borrar sin confirmacion; las sesiones protegidas bloqueadas se omiten avisando.
- **dificultad / tiempo / valor:** nivel 2 · 6 a 8 dias · valor alto.
- **dependencias:** ninguna.

### FC-08. BUSQUEDAS GUARDADAS GLOBALES

- **referencia:** busquedas guardadas de evernote, carpetas inteligentes de apple notes.
- **que es:** guardar cualquier busqueda global (notas, tarjetas, tareas y recordatorios) con sus filtros y fijarla en la barra lateral o el dashboard, con recuento en vivo.
- **relacion con enki:** hoy las vistas guardadas solo existen para notas (`NoteQuery`); esto las generaliza a la busqueda global que ya existe.
- **base reutilizable:** `NoteQuery`, `NoteQueryService`, `GlobalSearchViewModel`, `.enki/settings.json`.
- **trabajo nuevo:** modelo `SavedSearch` que envuelve criterios por tipo de entidad, recuento perezoso e integracion con `FC-01`.
- **riesgos:** coste de recalcular recuentos en vaults grandes; calcular solo al mostrar.
- **dificultad / tiempo / valor:** nivel 2 · 5 a 7 dias · valor medio.
- **dependencias:** ninguna. base de `FC-22`.

### FC-09. TARJETAS KANBAN RECURRENTES

- **referencia:** todoist, things, trello con automatizacion.
- **que es:** tarjeta que reaparece sola (diaria, semanal, mensual, anual) al completarla, con la siguiente fecha calculada y las subtareas reiniciadas.
- **relacion con enki:** polar y los recordatorios ya tienen `PolarRecurrence` y el calendario sabe expandir ocurrencias; las tarjetas locales son la excepcion. unifica el comportamiento.
- **base reutilizable:** `PolarRecurrence`, `PolarRecurrenceFormatter`, `PolarTaskService.CalculateNextDueDate`, `CalendarAggregationService`, `KanbanCardEditorViewModel`.
- **trabajo nuevo:** campo `Recurrence` en `KanbanCard` con valor por defecto (migracion del json), regla «al completar, crear la siguiente», selector de recurrencia ya existente, estadisticas sin doble conteo.
- **riesgos:** compatibilidad hacia atras del json de tableros; reutilizar el patron de copia de seguridad previo a migraciones que ya usa `KanbanService`.
- **dificultad / tiempo / valor:** nivel 2 · 5 a 7 dias · valor alto.
- **dependencias:** ninguna. mejora con `FC-27`.

### FC-10. LECTURA EN VOZ ALTA

- **referencia:** modos de lectura de aplicaciones como speechify, voces del sistema; peticion habitual de accesibilidad.
- **que es:** leer la nota abierta o la seleccion con la voz del sistema, con pausa, velocidad y resaltado de la frase actual.
- **relacion con enki:** refuerza la accesibilidad ya trabajada y la biblioteca de lectura (`FC-19`).
- **base reutilizable:** `EditorStatsService` (estructura del texto), `CliProcessRunner` (procesos externos).
- **trabajo nuevo:** abstraccion `SpeechService` con un backend por plataforma (windows: voces del sistema; macos: `say`; linux: `spd-say` o `espeak-ng`), limpieza del markdown a texto hablable y avisos accionables si falta un backend.
- **riesgos:** en linux depende de paquetes del sistema; el resaltado de frase solo donde el backend informe del progreso; todo local, sin red.
- **dificultad / tiempo / valor:** nivel 2 · 6 a 8 dias · valor medio (alto para accesibilidad).
- **dependencias:** ninguna.

### FC-11. MODO PRESENTACION

- **referencia:** diapositivas de obsidian, presentacion de evernote, marp.
- **que es:** convertir una nota en un pase de diapositivas a pantalla completa, dividiendo por `---` o por encabezados, con notas del orador y cronometro opcional.
- **relacion con enki:** reutiliza el renderizado de nota (`NoteDocumentComposer`) y el modo zen; la exportacion a pdf puede generar una pagina por diapositiva.
- **base reutilizable:** `NoteDocumentComposer`, `NoteExportService`, modo zen del editor.
- **trabajo nuevo:** ventana de presentacion, reglas de particion, atajos, cronometro y salida a pdf por diapositivas.
- **riesgos:** fidelidad a gran tamaño de formulas, diagramas e imagenes; comportamiento con varios monitores.
- **dificultad / tiempo / valor:** nivel 2 · 6 a 9 dias · valor medio.
- **dependencias:** ninguna.

### FC-12. PLANIFICADOR DE CAPACIDAD DEL DIA

- **referencia:** sunsama, motion, akiflow (bloques de tiempo).
- **que es:** sobre el calendario, mostrar la carga del dia frente al horario laboral, avisar de sobrecarga y proponer un plan (orden por prioridad, vencimiento y duracion) que el usuario acepta o ajusta.
- **relacion con enki:** el calendario ya tiene el panel «sin programadas» con arrastre a la rejilla y horario laboral configurable; falta el balance de capacidad y la propuesta de plan. no duplica ese panel, lo amplia.
- **base reutilizable:** `CalendarUnscheduledItemViewModel`, `CalendarTimedItemLayout`, `CalendarViewModel.MoveItem`, `KanbanCard.DurationMinutes`, horario laboral de `ajustes > calendario`.
- **trabajo nuevo:** calculo de capacidad por dia, indicador en cabecera de dia y semana, accion «proponer plan» sin ia con vista previa, duracion por defecto configurable.
- **riesgos:** mover tareas de polar activa la sincronizacion (marcas `Dirty`); probarlo con la cola sin conexion.
- **dificultad / tiempo / valor:** nivel 2 · 6 a 9 dias · valor alto.
- **dependencias:** ninguna. mejora con `FC-14` (duraciones reales) y `FC-13`.

siguiente lectura: [`03-dificultad-media.md`](03-dificultad-media.md).
