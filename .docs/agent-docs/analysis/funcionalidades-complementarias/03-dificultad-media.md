# FUNCIONALIDADES DE DIFICULTAD MEDIA (NIVEL 3)

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> ocho funcionalidades de entre 2 y 3 semanas. suelen traer un formato de datos nuevo, escribir sobre notas o una vista propia. escala y supuestos en [`01-criterios-y-estado-actual.md`](01-criterios-y-estado-actual.md). resumen en [`00-indice.md`](00-indice.md).

---

## NIVEL 3: MEDIA (2 A 3 SEMANAS)

### FC-13. PANEL DE TAREAS DEL VAULT

- **referencia:** plugin tasks de obsidian, vistas de tareas de todoist.
- **que es:** lista unica de todas las casillas `- [ ]` de las notas, con fecha y prioridad opcionales, filtros y la posibilidad de marcarlas desde el panel escribiendo de vuelta en la nota.
- **relacion con enki:** hoy las tareas viven en kanban y polar, o dentro de notas sin que nada las reuna. el calendario podria mostrarlas como una cuarta capa sin copiar nada, igual que ya hace con tarjetas, tareas y recordatorios.
- **base reutilizable:** `VaultNoteCache`, `VaultService.WriteContentChecked`, `CalendarAggregationService`, `NotesViewModel.Queries`, `LinkedNotePath` de `KanbanCard`.
- **trabajo nuevo:** parser de lineas de tarea (ignora codigo y bloques citados), sintaxis abierta y documentada para fecha y prioridad, indice incremental, acciones de completar, abrir en la nota y convertir en tarjeta enlazada, capa de calendario.
- **riesgos:** escribir en notas que otro editor o sincronizador puede haber cambiado. la linea se localiza por texto e indice, se vuelve a leer antes de escribir y se aborta si no coincide; nunca se salta `WriteContentChecked`.
- **dificultad / tiempo / valor:** nivel 3 · 2 a 3 semanas · valor alto.
- **dependencias:** ninguna. habilita `FC-16`, `FC-18` y `FC-23`.

### FC-14. TEMPORIZADOR DE ENFOQUE Y REGISTRO DE TIEMPO

- **referencia:** pomodoro (pomofocus), toggl, clockify. notion y obsidian no lo traen de serie.
- **que es:** iniciar un temporizador desde una tarjeta, una tarea o una nota; guarda sesiones de trabajo y las muestra en estadisticas y como bloques en el calendario.
- **relacion con enki:** las tarjetas y los recordatorios ya tienen duracion estimada (`DurationMinutes`); el registro añade el tiempo real y permite comparar estimado y real sin puntuar a nadie.
- **base reutilizable:** `StatisticsAggregationService`, `NotificationService`, `NotificationSoundPlayer`, `KanbanCard.DurationMinutes`, `JsonFileStore`.
- **trabajo nuevo:** `TimeLogService` con persistencia json (mismo patron de `Save()` y evento de cambio), indicador en la barra de titulo, pausas, aviso al terminar, bloque en estadisticas y capa opcional del calendario.
- **riesgos:** recuperar un temporizador activo si la aplicacion se cierra; en la primera version el registro es solo local y no se sincroniza con polar.
- **dificultad / tiempo / valor:** nivel 3 · 2 a 3 semanas · valor alto.
- **dependencias:** ninguna. mejora `FC-12` y `FC-21`.

### FC-15. PERSONAS Y RELACIONES

- **referencia:** crm personal de notion y obsidian, monica.
- **que es:** ficha de persona como nota con propiedades (cumpleaños, ultimo contacto, empresa), mencion con `@nombre`, cumpleaños en el calendario y recordatorio de «hace tiempo que no hablas con…».
- **relacion con enki:** una persona es una nota normal; su historial de interacciones son los backlinks. no hay almacen nuevo, lo que mantiene el principio de unificar sin duplicar.
- **base reutilizable:** `NoteTemplateService`, `NotePropertyHelper`, `EditorBacklinksService`, `CalendarAggregationService`, `ReminderService`, `WikiLinkParser`.
- **trabajo nuevo:** tipo de nota `persona` (propiedad `tipo: persona`), autocompletado con `@`, capa de calendario de cumpleaños anuales, bloque de contactos pendientes e importacion opcional de `.vcf`.
- **riesgos:** son datos personales de terceros. todo queda en local, se excluyen del paquete de diagnostico y de las herramientas del asistente salvo permiso expreso, y la guia debe avisarlo.
- **dificultad / tiempo / valor:** nivel 3 · 2 a 3 semanas · valor medio.
- **dependencias:** ninguna. mejora con `FC-22` y `FC-16`.

### FC-16. NOTAS DE REUNION DESDE EL CALENDARIO

- **referencia:** notion calendar con plantilla de reunion, obsidian agenda, notas de reunion de evernote.
- **que es:** desde un evento del calendario crear una nota de reunion con agenda, asistentes y acuerdos prellenados y convertir las acciones en tarjetas o tareas.
- **relacion con enki:** junta calendario (incluidas suscripciones `.ics` externas), plantillas, tarjetas y personas.
- **base reutilizable:** `ExternalCalendarService`, `NoteTemplateRenderer`, `Reminder.IsImportedCalendarEvent`, `KanbanService`.
- **trabajo nuevo:** variables de plantilla de evento (titulo, hora, descripcion), enlace nota-evento por propiedad y marca visible en el calendario, accion «convertir acciones en tarjetas» sobre las casillas de la nota.
- **riesgos:** los eventos externos son de solo lectura y no se escribe nada en ellos; identificar el evento por su `UID` y no por el titulo.
- **dificultad / tiempo / valor:** nivel 3 · 2 semanas · valor medio.
- **dependencias:** `FC-13` para extraer las acciones. mejora con `FC-15`.

### FC-17. LINEA DE TIEMPO DE TARJETAS

- **referencia:** vista timeline de notion, gantt de clickup y asana.
- **que es:** vista horizontal de tarjetas con inicio y vencimiento, flechas de dependencia (`Blocks`) y arrastre para reprogramar.
- **relacion con enki:** kanban ya guarda `StartDateUtc`, `DueDateUtc`, `DurationMinutes` y `Blocks`, y ofrece tablero, lista y calendario; falta la dimension temporal continua.
- **base reutilizable:** `KanbanDependencies`, `KanbanViewModel.Dependencies`, `ViewExportService` (exportar a png y pdf).
- **trabajo nuevo:** control de lienzo con escala (dia, semana, mes), dibujo virtualizado, arrastre y redimension, ruta critica opcional y exportacion.
- **riesgos:** rendimiento con cientos de tarjetas y control personalizado en avalonia (probar con tableros grandes, accesibilidad por teclado).
- **dificultad / tiempo / valor:** nivel 3 · 3 semanas · valor medio.
- **dependencias:** ninguna.

### FC-18. FLUJO DE MICRO-NOTAS (CANAL PERSONAL)

- **referencia:** «mensajes a ti mismo» y guardados de slack, diarios de logseq, mensajes guardados de telegram.
- **que es:** pantalla tipo chat de una sola persona: escribes lineas con hora, respondes en hilo, fijas, buscas y promueves cualquier entrada a nota, tarjeta o recordatorio.
- **relacion con enki:** cada entrada se guarda en la **nota diaria** como linea con hora y marca de bloque `^id`; no hay almacen paralelo y el grafo, la busqueda y la transclusion ya la ven.
- **base reutilizable:** `DailyNoteService`, `QuickCaptureService`, `NoteTransclusionService` (bloques), `SlashCommandsViewModel`, `VaultService.WriteContentChecked`.
- **trabajo nuevo:** vista de flujo que lee varias notas diarias en orden, compositor con `/recordar`, hilos como bloques anidados, «guardados» por etiqueta y promocion a nota con enlace de vuelta.
- **riesgos:** concurrencia con la nota diaria abierta en el editor; añadir de forma atomica con `WriteContentChecked` y refrescar. rendimiento al leer muchos dias.
- **dificultad / tiempo / valor:** nivel 3 · 3 semanas · valor alto.
- **dependencias:** `FC-03` (fechas naturales) y `FC-13` mejoran el resultado.

### FC-19. BIBLIOTECA DE LECTURA Y RESALTADOS

- **referencia:** raindrop, pocket, clipper de evernote, readwise.
- **que es:** las paginas guardadas con el clip web pasan a tener estado (por leer, leyendo, leido), resaltados guardados como citas y una vista de biblioteca con reaparicion de lo pendiente.
- **relacion con enki:** `WebClipService` ya crea notas limpias; esto añade el flujo posterior. el estado vive en el frontmatter y los resaltados son citas markdown con enlace a la fuente, asi que son buscables y enlazables.
- **base reutilizable:** `WebClipService`, `HtmlReadability`, `NotePropertyHelper`, `NoteQueryService` (vistas guardadas), `EditorStatsService` (tiempo de lectura).
- **trabajo nuevo:** propiedad `lectura`, vista de biblioteca, accion «resaltar seleccion» que crea un bloque cita con `^id`, instantanea html opcional de la pagina original.
- **riesgos:** contenido con derechos de autor; uso personal y local. paginas dinamicas que no se pueden leer limpiamente.
- **dificultad / tiempo / valor:** nivel 3 · 2 a 3 semanas · valor medio.
- **dependencias:** ninguna. mejora con `FC-10` y `FC-20`.

### FC-20. REPASO ESPACIADO

- **referencia:** anki, plugins de repeticion espaciada de obsidian, remnote.
- **que es:** crear tarjetas de memoria desde las notas con una sintaxis simple (`pregunta :: respuesta`), repasarlas con un algoritmo de repeticion espaciada y ver los repasos del dia en el calendario.
- **relacion con enki:** las notas siguen siendo la unica fuente; el progreso se guarda aparte por huella de linea. conecta con los habitos (un repaso diario) y las estadisticas descriptivas, sin puntos.
- **base reutilizable:** `VaultNoteCache`, `NoteTransclusionService` (identificadores de bloque), `HabitService`, `StatisticsAggregationService`, `VaultService.NoteHistory`.
- **trabajo nuevo:** parser de tarjetas (linea y omision de palabra), planificador tipo sm-2, almacen `<vault>/.enki/review.json`, sesion de repaso a pantalla completa y reconciliacion al editar la pregunta.
- **riesgos:** reconocer una tarjeta cuando cambia su texto; usar `^id` opcional y, sin el, una huella tolerante.
- **dificultad / tiempo / valor:** nivel 3 · 3 semanas · valor medio (alto para estudiantes).
- **dependencias:** ninguna. mejora con `FC-19` y `FC-24`.

siguiente lectura: [`04-dificultad-alta.md`](04-dificultad-alta.md).
