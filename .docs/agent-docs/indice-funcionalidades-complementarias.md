# Índice de funcionalidades complementarias por complejidad

Este índice ordena las 32 propuestas de Enki desde las más sencillas hasta las más complejas de implementar. Resume el [análisis original](analysis/funcionalidades-complementarias/00-indice.md) e incorpora el contraste con el código de la rama `beta-v2.0`, commit `022dbbc`, revisado el 1 de diciembre de 2026.

Las cuatro propuestas de nivel 1 (`FC-01` a `FC-04`) están implementadas con el alcance de su ficha; el detalle está en [funcionalidades complementarias de nivel 1](../project-info/funcionalidades-complementarias-nivel-1.md). También está implementado `FC-12`; su alcance y decisiones se describen en [planificador de capacidad del día](../project-info/planificador-capacidad-dia.md). Del resto, ninguna está completa. Hay partes funcionales de salud del vault (`FC-07`) y anotaciones en PDF (`FC-24`), además de componentes reutilizables para otras propuestas.

## Criterio de orden y lectura

- Primero se ordena por nivel de dificultad y, dentro de cada nivel, se conserva el orden por tiempo estimado del análisis original. Los empates no establecen una prioridad de producto.
- Los tiempos son estimaciones originales para una persona que conoce el código, con pruebas, traducciones y documentación. No son una nueva estimación del trabajo restante ni compromisos de entrega.
- **Pendiente:** falta la funcionalidad propuesta, aunque pueda aprovechar infraestructura general del proyecto.
- **Base existente:** hay componentes directamente relacionados, pero falta desarrollar el comportamiento nuevo de la ficha.
- **Parcial:** ya existe una parte del comportamiento propuesto, pero no su alcance completo.
- **Implementada:** el alcance de la ficha está en el código, con pruebas, traducciones y documentación.
- El orden expresa complejidad, no un calendario de ejecución aprobado. Las dependencias se indican al final.

## Nivel 1 · Muy baja · De 2 a 5 días

Fichas completas: [funcionalidades de dificultad baja](analysis/funcionalidades-complementarias/02-dificultad-baja.md).

| Orden | ID | Funcionalidad | Estimación original | Estado y trabajo pendiente |
| --- | --- | --- | --- | --- |
| 1 | `FC-01` | Elementos fijados | 2 a 3 días | Implementada. Notas, tableros, sesiones y vistas guardadas en el Dashboard, el panel de Notas, la paleta y `Ctrl+P`. |
| 2 | `FC-02` | Un día como hoy y nota al azar | 2 a 3 días | Implementada. Bloque «Redescubrir» con semilla diaria, filtros y comando de nota al azar. |
| 3 | `FC-04` | Snippets y expansor de texto | 3 a 4 días | Implementada. Snippets en `.enki/snippets/`, expansión con espacio o tabulador, menú `/` y ajustes. |
| 4 | `FC-03` | Captura con fechas en lenguaje natural | 3 a 5 días | Implementada en la captura rápida (español e inglés). Falta llevar el intérprete al calendario y al asistente. |

## Nivel 2 · Baja · De 5 a 9 días

Fichas completas: [funcionalidades de dificultad baja](analysis/funcionalidades-complementarias/02-dificultad-baja.md).

| Orden | ID | Funcionalidad | Estimación original | Estado y trabajo pendiente |
| --- | --- | --- | --- | --- |
| 5 | `FC-05` | Triaje de la bandeja de entrada | 5 a 7 días | Base existente: `Inbox/` y operaciones sobre notas. Falta el recorrido con atajos, contador y deshacer por acción. |
| 6 | `FC-06` | Revisión diaria y semanal guiada | 5 a 7 días | Base existente: resumen del asistente con `get_briefing`. Faltan pasos configurables y creación de una nota de revisión. |
| 7 | `FC-08` | Búsquedas guardadas globales | 5 a 7 días | Base existente: consultas guardadas de notas. Falta incluir tarjetas, tareas y recordatorios, accesos y recuentos en vivo. |
| 8 | `FC-09` | Tarjetas kanban recurrentes | 5 a 7 días | Base existente: recurrencia en Polar y recordatorios. Falta incorporarla a tarjetas locales y crear su siguiente ocurrencia con subtareas reiniciadas. |
| 9 | `FC-07` | Salud del vault | 6 a 8 días | Parcial: filtro de notas huérfanas en el grafo y avisos de enlaces rotos. Faltan informe conjunto, otras detecciones y arreglos por lotes confirmados. |
| 10 | `FC-10` | Lectura en voz alta | 6 a 8 días | Pendiente. Añadir voz local por plataforma, controles de reproducción y resaltado donde el backend lo permita. |
| 11 | `FC-11` | Modo presentación | 6 a 9 días | Base existente: modo zen y exportación. Faltan partición en diapositivas, ventana de presentación y notas del orador. |
| 12 | `FC-12` | Planificador de capacidad del día | 6 a 9 días | Implementada. Balance en día y semana, avisos visuales configurables y propuesta local con vista previa, selección y duración por defecto configurable. |

## Nivel 3 · Media · De 2 a 3 semanas

Fichas completas: [funcionalidades de dificultad media](analysis/funcionalidades-complementarias/03-dificultad-media.md).

| Orden | ID | Funcionalidad | Estimación original | Estado y trabajo pendiente |
| --- | --- | --- | --- | --- |
| 13 | `FC-16` | Notas de reunión desde el calendario | 2 semanas | Base existente: calendario externo y plantillas. Faltan creación desde el evento, vínculo persistente y extracción de acuerdos como tareas. |
| 14 | `FC-13` | Panel de tareas del vault | 2 a 3 semanas | Base existente: casillas Markdown editables. Faltan índice global de tareas, fechas, prioridad, panel y capa de calendario. |
| 15 | `FC-14` | Temporizador de enfoque y registro de tiempo | 2 a 3 semanas | Pendiente. Añadir temporizador vinculado a entidades y registro de tiempo real, con estadísticas y calendario. |
| 16 | `FC-15` | Personas y relaciones | 2 a 3 semanas | Base existente: propiedades, plantillas y backlinks. Faltan fichas de persona, menciones `@`, cumpleaños y seguimiento de contactos. |
| 17 | `FC-19` | Biblioteca de lectura y resaltados | 2 a 3 semanas | Base existente: clip web, propiedades y resaltado Markdown. Faltan biblioteca, estados de lectura y citas enlazadas a la fuente. |
| 18 | `FC-17` | Línea de tiempo de tarjetas | 3 semanas | Base existente: fechas, duración y dependencias de tarjetas. Falta la vista temporal con barras, flechas y reprogramación por arrastre. |
| 19 | `FC-18` | Flujo de micro-notas o canal personal | 3 semanas | Base existente: notas diarias e identificadores de bloque. Faltan flujo tipo chat, hilos, fijados y promoción a otras entidades. |
| 20 | `FC-20` | Repaso espaciado | 3 semanas | Pendiente. Añadir parser de tarjetas de memoria, planificación, progreso y sesión de repaso. |

## Nivel 4 · Alta · De 4 a 6 semanas

Fichas completas: [funcionalidades de dificultad alta](analysis/funcionalidades-complementarias/04-dificultad-alta.md).

| Orden | ID | Funcionalidad | Estimación original | Estado y trabajo pendiente |
| --- | --- | --- | --- | --- |
| 21 | `FC-23` | Consultas incrustadas en notas | 4 semanas | Base existente: motor de consultas de notas. Faltan bloques `enki-query`, renderizado y actualización de resultados. |
| 22 | `FC-21` | Proyectos y objetivos | 4 a 5 semanas | Base existente: sesiones, etiquetas y enlaces. Falta agrupar entidades de todos los módulos bajo una meta y calcular su progreso. |
| 23 | `FC-25` | OCR local | 4 a 5 semanas | Base existente: extracción de texto de PDF e índice semántico. Faltan motor OCR local, cola de procesamiento e índice de texto reconocido. |
| 24 | `FC-28` | Publicación estática de sesiones | 4 a 5 semanas | Base existente: exportación HTML de notas individuales. Falta generar un sitio con selección explícita, índice, enlaces internos y búsqueda. |
| 25 | `FC-29` | Citas y referencias bibliográficas | 4 a 5 semanas | Pendiente. Añadir importación BibTeX o CSL JSON, citas, estilos y bibliografía en notas y exportaciones. |
| 26 | `FC-24` | Anotaciones en PDF | 4 a 6 semanas | Parcial: comentarios en Markdown sobre el adjunto con número de página actual. Faltan selección y resaltado de texto, coordenadas y enlaces que naveguen a una página. |
| 27 | `FC-27` | Automatizaciones locales | 4 a 6 semanas | Base existente: eventos de servicios y acciones comprobadas. Faltan reglas configurables, disparadores, registro de ejecuciones y límite contra bucles. |
| 28 | `FC-30` | Extensión de navegador | 4 a 6 semanas | Base existente: captura `--capture` y clip web. Faltan extensión, puente autenticado y selección de destino desde el navegador. |
| 29 | `FC-22` | Vistas de base de datos sobre notas | 5 a 6 semanas | Base existente: propiedades editables y consultas. Faltan esquemas tipados y vistas de tabla, tablero y galería sobre las notas. |
| 30 | `FC-26` | Notas de voz y transcripción local | 5 a 6 semanas | Base existente: adjuntar y reproducir audio. Faltan grabadora y transcripción local. La fase de grabar y adjuntar se estima por separado en 1 semana. |

## Nivel 5 · Muy alta · 8 semanas o más

Fichas completas: [funcionalidades de dificultad muy alta](analysis/funcionalidades-complementarias/05-dificultad-muy-alta.md).

| Orden | ID | Funcionalidad | Estimación original | Estado y trabajo pendiente |
| --- | --- | --- | --- | --- |
| 31 | `FC-31` | Lienzo de notas | 8 a 10 semanas | Base existente: grafo y exportación visual. Falta un lienzo editable con nodos, conexiones manuales, deshacer y formato `.canvas`. |
| 32 | `FC-32` | Sincronización propia cifrada de extremo a extremo | 12 a 16 semanas | Base existente: cifrado de sesiones, detección de cambios e historial. Falta sincronización de archivos del vault, gestión de dispositivos, claves y conflictos. La sincronización de Polar no cubre esta propuesta. |

## Dependencias que condicionan la implementación

- `FC-16` aparece antes por su estimación individual, pero extraer los acuerdos de una reunión como tareas requiere `FC-13`.
- `FC-23` necesita `FC-22` o `FC-13`, según los resultados que muestre. No debe interpretarse su posición como independencia del motor de datos.
- `FC-22` se apoya en `FC-08`, según su ficha.
- `FC-24` necesita `FC-25` para trabajar con PDF escaneados; los PDF con texto no requieren OCR.
- La fase de grabación de `FC-26` puede entregarse antes que la transcripción; el orden de la tabla corresponde al alcance completo.
- El análisis recomienda validar la demanda de `FC-29`, `FC-30`, `FC-31` y `FC-32` antes de comprometer su desarrollo.

Para un orden orientado a dependencias y valor, consultar las [olas de desarrollo del análisis](analysis/funcionalidades-complementarias/06-relaciones-y-orden-de-desarrollo.md). Su propuesta inicial es `FC-03`, `FC-05`, `FC-01`, `FC-09`, `FC-13` y `FC-06`.

## Referencias del contraste con el código

Las rutas siguientes permiten comprobar las bases existentes y las implementaciones parciales. La revisión fue estática: se leyeron código y tests, sin ejecutar la aplicación ni las suites.

| Aspecto | Referencias |
| --- | --- |
| Captura a nota o tarjeta | [QuickCaptureService.cs](../../enki/src/enki/services/QuickCaptureService.cs), [QuickCapture.cs](../../enki/src/enki/models/QuickCapture.cs) |
| Nivel 1 implementado | [PinnedItemsService.cs](../../enki/src/enki/services/PinnedItemsService.cs), [NoteRediscovery.cs](../../enki/src/enki/services/NoteRediscovery.cs), [NaturalLanguageCaptureParser.cs](../../enki/src/enki/services/NaturalLanguageCaptureParser.cs), [SnippetService.cs](../../enki/src/enki/services/SnippetService.cs) |
| Variables de plantillas | [NoteTemplateRenderer.cs](../../enki/src/enki/services/NoteTemplateRenderer.cs) |
| Resumen diario y semanal | [AiVaultToolbox.Briefing.cs](../../enki/src/enki/services/ai/vault/AiVaultToolbox.Briefing.cs) |
| Notas huérfanas y enlaces | [SessionsViewModel.GraphDiscovery.cs](../../enki/src/enki/viewmodels/sessions/SessionsViewModel.GraphDiscovery.cs), [EditorBacklinksService.cs](../../enki/src/enki/services/editor/EditorBacklinksService.cs) |
| Consultas guardadas de notas | [NoteQuery.cs](../../enki/src/enki/models/NoteQuery.cs), [NoteQueryService.cs](../../enki/src/enki/services/NoteQueryService.cs), [NotesViewModelQueryTests.cs](../../enki/tests/enki.Tests/ViewModels/NotesViewModelQueryTests.cs) |
| Tarjetas locales y calendario | [KanbanCard.cs](../../enki/src/enki/models/KanbanCard.cs), [CalendarViewModel.cs](../../enki/src/enki/viewmodels/calendar/CalendarViewModel.cs) |
| Anotaciones sobre adjuntos | [EditorViewModel.Attachments.cs](../../enki/src/enki/viewmodels/editor/EditorViewModel.Attachments.cs), [EditorAttachmentsTests.cs](../../enki/tests/enki.Tests/ViewModels/EditorAttachmentsTests.cs) |
| Lectura de archivos y límites del audio | [AiFileReader.cs](../../enki/src/enki/services/ai/AiFileReader.cs) |
| Exportación HTML individual | [NoteExportService.cs](../../enki/src/enki/services/NoteExportService.cs) |

Al actualizar este índice, revisar primero el código y después la ficha correspondiente. Conservar los identificadores `FC-xx` aunque cambie el orden o se divida una funcionalidad en fases.
