# FUNCIONALIDADES DE DIFICULTAD ALTA (NIVEL 4)

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> diez funcionalidades de entre 4 y 6 semanas. traen un motor propio, una dependencia nativa, un control grafico nuevo o un impacto claro en empaquetado y seguridad. escala y supuestos en [`01-criterios-y-estado-actual.md`](01-criterios-y-estado-actual.md). resumen en [`00-indice.md`](00-indice.md).

---

## NIVEL 4: ALTA (4 A 6 SEMANAS)

### FC-21. PROYECTOS Y OBJETIVOS

- **referencia:** proyectos y objetivos de notion, okr de linear y asana, proyectos de todoist.
- **que es:** un proyecto agrupa notas, tarjetas, tareas, recordatorios y habitos bajo una meta con fecha, y muestra su progreso calculado con recuentos reales.
- **relacion con enki:** es la capa que une todos los modulos. el proyecto es una nota con propiedades que **enlaza** las entidades reales y las reconoce por etiqueta o enlace; las sesiones agrupan notas pero no tareas ni progreso.
- **base reutilizable:** `Session`, `NoteQueryService`, `KanbanCard.LinkedNotePath`, `TagManagerService`, `StatisticsAggregationService`.
- **trabajo nuevo:** tipo de nota `proyecto` (propiedades de estado, objetivo y fecha), regla de pertenencia sin almacen nuevo, pagina de proyecto con bloques de progreso e hitos como tarjetas, bloque de dashboard.
- **riesgos:** definir la pertenencia sin crear un segundo almacen; un porcentaje unico puede engañar si hay tareas sin estimar, asi que se muestran recuentos.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 5 semanas · valor alto.
- **dependencias:** mejora mucho con `FC-14` (tiempo real), `FC-22` (vistas) y `FC-13` (tareas de notas).

### FC-22. VISTAS DE BASE DE DATOS SOBRE NOTAS

- **referencia:** bases de datos de notion, bases de obsidian, airtable.
- **que es:** tabla, tablero y galeria sobre las notas de una carpeta o etiqueta usando sus propiedades de frontmatter, con celdas editables y orden, filtro y agrupacion.
- **relacion con enki:** ya existen propiedades editables y consultas por propiedad (`NoteQueryService`); falta la vista tipada. editar una celda escribe el frontmatter de la propia nota, sin copia.
- **base reutilizable:** `NoteQueryService`, `NotePropertyHelper`, `VaultNoteCache`, `TagFilterViewModel`, `VaultService.WriteContentChecked`.
- **trabajo nuevo:** esquema de propiedades tipadas (texto, numero, fecha, seleccion, casilla, relacion) guardado en `.enki/`, motor de orden y agrupacion, vista de tabla virtualizada, vista de tablero por propiedad y definicion guardada de cada vista.
- **riesgos:** el frontmatter anidado y las listas importadas son hoy de solo lectura; tipos mezclados entre notas; rendimiento y ediciones concurrentes con sincronizadores. es la funcion con mas superficie de este grupo.
- **dificultad / tiempo / valor:** nivel 4 · 5 a 6 semanas · valor alto.
- **dependencias:** `FC-08` como base. habilita `FC-23`, `FC-15` y `FC-21`.

### FC-23. CONSULTAS INCRUSTADAS EN NOTAS

- **referencia:** dataview de obsidian, vistas enlazadas de notion.
- **que es:** un bloque de codigo `enki-query` dentro de una nota muestra en vivo una lista o tabla de notas, tareas o tarjetas que cumplen la consulta.
- **relacion con enki:** reutiliza el motor de consultas y el mecanismo de bloques renderizados que ya usan los diagramas, las formulas y la transclusion.
- **base reutilizable:** `NoteQueryService`, `NoteTransclusionService`, `ContainerPreviewService`, `CodePreviewService`.
- **trabajo nuevo:** gramatica minima y declarativa (no un lenguaje de scripting), render en el editor y en las exportaciones, actualizacion cuando cambia el vault, cache y tope de resultados.
- **riesgos:** la tentacion de convertirlo en un lenguaje; hay que limitarlo desde el diseño. coste de recalcular una consulta por bloque.
- **dificultad / tiempo / valor:** nivel 4 · 4 semanas · valor medio.
- **dependencias:** `FC-22` o `FC-13` segun el tipo de resultado.

### FC-24. ANOTACIONES EN PDF

- **referencia:** zotero, anotaciones de pdf de evernote, plugins de obsidian.
- **que es:** resaltar y comentar texto en el visor de pdf y volcar cada resaltado a una nota con enlace a su pagina.
- **relacion con enki:** el visor de pdf ya pagina y hace zoom. las anotaciones viven en una nota markdown (fuente de verdad), no dentro del pdf, y se enlazan con un `[[documento.pdf#page=12]]`.
- **base reutilizable:** `PdfDocumentViewModel`, `PdfTextExtractor`, `PDFtoImage`, `NoteAttachmentService`, `WikiLinkParser`.
- **trabajo nuevo:** capa de seleccion de texto sobre las paginas, coordenadas de resaltado, sintaxis de enlace a pagina, panel de resaltados.
- **riesgos:** el visor renderiza paginas como imagen, de modo que la seleccion exige mapear coordenadas de pdfium; los pdf escaneados necesitan `FC-25`.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 6 semanas · valor medio.
- **dependencias:** `FC-25` para escaneados. mejora con `FC-20` y `FC-29`.

### FC-25. OCR LOCAL

- **referencia:** busqueda dentro de imagenes y pdf escaneados de evernote y onenote.
- **que es:** extraer texto de imagenes y pdf escaneados en el propio equipo y hacerlo buscable en la busqueda global y en la semantica.
- **relacion con enki:** ya hay extractores de texto de pdf y documentos y un indice semantico; el ocr añade la entrada de imagenes. el texto se guarda como indice de busqueda y **no se escribe en las notas**.
- **base reutilizable:** `PdfTextExtractor`, `Magick.NET` (preproceso de imagen), `NoteSearchService`, `AiSemanticIndexService`, `FilesViewModel`.
- **trabajo nuevo:** integracion con un motor de ocr local por idioma, cola en segundo plano de baja prioridad, indice en el directorio de datos de la aplicacion (fuera del vault) y ajuste para activarlo.
- **riesgos:** distribucion de binarios nativos y datos de idioma en windows, linux y macos; tamaño del paquete; calidad baja con manuscrito; excluir las sesiones protegidas del indice.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 5 semanas · valor medio.
- **dependencias:** ninguna. habilita `FC-24` con escaneados.

### FC-26. NOTAS DE VOZ Y TRANSCRIPCION LOCAL

- **referencia:** notas de audio de evernote, grabadora de obsidian, otter, clips de slack.
- **que es:** grabar audio desde enki, guardarlo como adjunto y transcribirlo en el equipo con un modelo local para insertar el texto en la nota.
- **relacion con enki:** el audio ya es un adjunto reproducible; la transcripcion hace buscable lo hablado y alimenta la captura (`FC-18`) y las reuniones (`FC-16`). hoy el asistente declara que no puede leer audio; esto lo resolveria.
- **base reutilizable:** `MediaRuntimeService`, `NoteAttachmentService`, vista previa multimedia de archivos, `QuickCaptureWindow`.
- **trabajo nuevo:** captura de microfono multiplataforma (no la cubre `LibVLCSharp` de forma simple), grabadora con nivel y pausa, formato abierto, motor de transcripcion local opcional y descargable.
- **riesgos:** permisos de microfono por plataforma, modelos de cientos de megas, uso de cpu. **por fases:** grabar y adjuntar es 1 semana; transcribir es el resto.
- **dificultad / tiempo / valor:** nivel 4 · 5 a 6 semanas (fase 1: 1 semana) · valor alto.
- **dependencias:** ninguna. mejora `FC-16` y `FC-18`.

### FC-27. AUTOMATIZACIONES LOCALES

- **referencia:** automatizaciones de notion, workflow builder de slack, reglas de todoist, quickadd de obsidian.
- **que es:** reglas «cuando ocurra x, haz y», declarativas y locales: «al completar una tarjeta, crear una nota de retrospectiva», «cada lunes, crear la nota semanal».
- **relacion con enki:** los servicios ya emiten eventos (`BoardChanged`, `DataChanged`, `NotificationAdded`) y el asistente ya ejecuta acciones con deshacer. las reglas usan esas mismas rutas comprobadas.
- **base reutilizable:** eventos de `KanbanService`, `PolarTaskService` y `ReminderService`, `AiVaultToolbox.Undo`, `NotificationService`, `SettingsService`.
- **trabajo nuevo:** catalogo **cerrado** de disparadores (tarjeta movida o completada, nota creada con etiqueta, hora programada, recordatorio vencido) y acciones (crear nota desde plantilla, crear tarjeta, etiquetar, notificar), editor de reglas, registro de ejecuciones y limite anti-bucles.
- **riesgos:** bucles y efectos en cadena. sin scripts, sin red y sin comandos de shell; todas las escrituras por rutas comprobadas; reglas desactivadas por defecto.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 6 semanas · valor medio.
- **dependencias:** mejora con `FC-09` y `FC-13`.

### FC-28. PUBLICACION ESTATICA DE SESIONES

- **referencia:** obsidian publish, publicar en la web de notion, quartz.
- **que es:** exportar una sesion o una seleccion de notas a un sitio estatico (html, css e imagenes) con indice, enlaces internos y busqueda, listo para alojarlo donde el usuario quiera.
- **relacion con enki:** reutiliza el compositor html de la exportacion de notas y la resolucion de wikilinks. no requiere servidor ni cuenta propios, en linea con el enfoque local primero.
- **base reutilizable:** `NoteDocumentComposer`, `NoteExportService`, `NoteTransclusionService`, `WikiLinkParser`, `SessionGraphAnalysisService`.
- **trabajo nuevo:** generador de sitio con plantilla monocroma, reescritura de enlaces internos, publicacion selectiva por propiedad (`publicar: true`), indice de busqueda en cliente y salida a una carpeta.
- **riesgos:** fuga accidental de notas privadas. lista explicita, vista previa de los ficheros que saldran, nada publicado por defecto y sesiones protegidas excluidas. fidelidad de formulas y diagramas en html estatico.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 5 semanas · valor medio.
- **dependencias:** ninguna.

### FC-29. CITAS Y REFERENCIAS BIBLIOGRAFICAS

- **referencia:** zotero con plugins de obsidian, pandoc. peticion habitual de estudiantes e investigadores.
- **que es:** importar una biblioteca bibtex o csl json, citar con `[@clave]` y generar la bibliografia en el estilo elegido, tambien en el pdf exportado.
- **relacion con enki:** cada referencia puede ser una nota-fuente enlazable (de la biblioteca de `FC-19` o de un pdf de `FC-24`) y el compositor de pdf ya maqueta bloques propios.
- **base reutilizable:** `NoteDocumentComposer`, `ExternalImportService` (patron de lectores con informe), `NotePropertyHelper`, `WikiLinkParser`.
- **trabajo nuevo:** lector de bibtex y csl json, almacen de referencias como notas con frontmatter, autocompletado, formateador de tres estilos fijos (apa, ieee y vancouver) y bibliografia en la exportacion.
- **riesgos:** un motor csl completo supone una dependencia grande; empezar con estilos fijos. es una funcion de nicho: validar demanda antes.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 5 semanas · valor bajo en general, alto para su publico.
- **dependencias:** ninguna. mejora con `FC-19` y `FC-24`.

### FC-30. EXTENSION DE NAVEGADOR

- **referencia:** web clipper de evernote y de notion.
- **que es:** extension que envia a la instancia abierta de enki la seleccion, la pagina legible o una captura, con destino, etiquetas y sesion elegibles.
- **relacion con enki:** ya existen el clip por url y la tuberia de `--capture` restringida al usuario; la extension es un cliente nuevo de ese canal.
- **base reutilizable:** `CommandLineChannel`, `CommandLineOptions`, `WebClipService`, `HtmlReadability`, `QuickCaptureService`.
- **trabajo nuevo:** protocolo local ampliado y autenticado (mensajeria nativa del navegador, proceso puente y tuberia), extension para chromium y firefox, ventana de destino y publicacion en las tiendas.
- **riesgos:** seguridad del canal (solo el usuario debe poder escribir en su vault; token por instalacion), mantenimiento por navegador y revisiones de las tiendas. viviria fuera del codigo principal.
- **dificultad / tiempo / valor:** nivel 4 · 4 a 6 semanas · valor medio.
- **dependencias:** ninguna.

siguiente lectura: [`05-dificultad-muy-alta.md`](05-dificultad-muy-alta.md).
