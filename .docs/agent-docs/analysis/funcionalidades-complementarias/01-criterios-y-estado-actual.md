# CRITERIOS, METODO Y ESTADO ACTUAL

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> documento de apoyo del analisis de funcionalidades complementarias. explica con que criterio se ha elegido cada propuesta, que existe ya en enki para no duplicarlo, que huecos hay frente a notion, obsidian, evernote y slack, y como se mide la dificultad y el tiempo. el listado resumido esta en [`00-indice.md`](00-indice.md).

---

## 1. OBJETO Y ALCANCE

- buscar funcionalidades **principales** nuevas que completen el producto actual, pensadas para **una sola persona** (uso individual), no para equipos.
- cada propuesta debe poder **relacionarse** con lo que enki ya guarda (notas, tarjetas, tareas de polar, recordatorios, habitos, sesiones, archivos). si una idea exige un almacen paralelo de datos que ya existen, se descarta o se rediseña.
- se mezclan dos origenes: capacidades que ya tienen notion, obsidian, evernote o slack (visto como usuario individual) y capacidades que ninguna de ellas resuelve bien pero que los usuarios piden de forma recurrente.
- no se modifica codigo. este analisis solo propone y estima; ninguna propuesta esta aprobada ni planificada.

## 2. METODO Y FUENTES

| fuente | uso | fiabilidad |
| --- | --- | --- |
| codigo de `enki/src/enki/` (servicios, modelos, viewmodels, vistas, `enki.csproj`) | comprobar que una funcion no existe ya y que piezas se pueden reutilizar | alta: se ha leido y buscado en el codigo |
| `readme.md`, `changelog.md` (seccion sin publicar) y `.docs/project-info/` | conocer el estado declarado y las decisiones tomadas | alta, salvo que el codigo diga otra cosa (el codigo manda) |
| `.docs/project-info/propuesta-nuevas-funcionalidades.md` e `inventario-funcionalidades-y-mejora-continua.md` | no repetir propuestas anteriores: casi todas estan ya implementadas | media: ese documento es anterior y parte de su contenido esta superado |
| conocimiento general de notion, obsidian, evernote, slack, todoist, sunsama, anki, zotero y similares | comparar capacidades | media: **no se ha consultado la red ni se han verificado las versiones actuales**; conviene revisar cada comparacion antes de decidir |
| demanda de usuarios | priorizar | baja-media: es una valoracion cualitativa basada en peticiones habituales en foros y comunidades de esas herramientas; **no esta medida** en este analisis |

limites que conviene tener presentes:

- las estimaciones de tiempo son orientativas y se han calculado por analogia con modulos ya construidos (calendario, importacion, exportacion a pdf, asistente), no con una medicion.
- no se ha ejecutado la aplicacion ni sus pruebas para este analisis.
- la presencia o ausencia de una funcion se ha comprobado por busqueda en el codigo fuente; una funcion con otro nombre podria haberse pasado por alto.

## 3. ESTADO ACTUAL: LO QUE YA EXISTE

esta lista evita proponer de nuevo lo que ya esta hecho. fuente: codigo, `readme.md` y `changelog.md`.

| area | capacidades existentes |
| --- | --- |
| notas y editor | markdown con vista en vivo, pestañas, wikilinks, backlinks, esquema, transclusion de nota, seccion o bloque (`![[nota]]`), formulas latex, diagramas mermaid, tablas, avisos, imagenes, plantillas, notas diarias, modo zen, corrector ortografico, historial local de versiones, exportar a pdf, html y png |
| conocimiento | propiedades de frontmatter editables, filtros avanzados con vistas guardadas (solo notas), notas relacionadas, menciones sin enlazar, gestor global de etiquetas, grafo global y grafo 3d de sesiones |
| sesiones | espacios de notas separados, proteccion con contraseña y cifrado del contenido |
| archivos | importar, previsualizar imagenes, svg, pdf, codigo y multimedia (`LibVLCSharp`), arbol y tarjetas, adjuntos con anotacion de texto |
| kanban | varios tableros, columnas, prioridad, fechas, duracion, subtareas, etiquetas, nota vinculada, enlaces web, dependencias «bloquea a», vista lista, archivadas, exportar a png y pdf |
| polar | tareas y listas sincronizadas por supabase con recurrencia, subtareas y tiempo real |
| calendario | mes, semana, dia y agenda con tarjetas, tareas y recordatorios; panel «sin programadas» con arrastre a la rejilla; festivos; suscripciones `.ics` de solo lectura; exportar `.ics` |
| recordatorios | recurrencia, aplazar, aviso previo, no molestar, bandeja de entrada, centro de notificaciones |
| habitos y estadisticas | habitos diarios o por dias, cuadricula de constancia, estadisticas descriptivas sin puntos |
| captura | ventana de captura rapida global, bandeja `Inbox/`, clip web desde url, argumento `--capture` |
| busqueda y navegacion | busqueda global, quick switcher, paleta de comandos, busqueda de texto completo, busqueda semantica local con ollama |
| asistente de ia | chats con herramientas sobre el vault, servidor mcp local, permisos por chat, revision de cambios por lotes, revertir respuestas, evaluacion por proveedor, personalidad, lectura de pdf, word, excel y powerpoint |
| skills | biblioteca de skills y su instalacion en asistentes externos |
| importar y exportar | obsidian, notion, logseq, evernote (`.enex`), google keep, todoist, ticktick, google calendar; paquete de diagnostico; perfil de personalizacion; copia zip del vault |
| plataforma | siete recursos de idioma, accesibilidad, temas propios, atajos remapeables, zoom, dashboard configurable, multi-vault sin reiniciar, empaquetado para windows, linux y macos |

dependencias de terceros relevantes para estimar (`enki.csproj`): avalonia 12, `PDFtoImage` (pdfium), `Magick.NET`, `LibVLCSharp`, `Ical.Net`, `WeCantSpell.Hunspell`, `YamlDotNet`, `Supabase.Realtime`. no hay ahora mismo motor de ocr, de voz, de grabacion de audio ni de sintesis de voz.

## 4. HUECOS FRENTE A NOTION, OBSIDIAN, EVERNOTE Y SLACK

lectura individual: se ignoran las funciones de equipo (permisos, comentarios compartidos, canales entre personas).

| capacidad | referencia | estado en enki | propuesta |
| --- | --- | --- | --- |
| bases de datos con vistas tabla, tablero y galeria | notion, obsidian bases | parcial: propiedades y consultas, sin vistas tipadas | `FC-22`, `FC-23` |
| lienzo infinito de notas | obsidian canvas | no existe | `FC-31` |
| tareas de todas las notas en un panel | obsidian tasks | no existe | `FC-13` |
| repaso espaciado | plugins de obsidian, anki | no existe | `FC-20` |
| publicar notas como sitio web | obsidian publish, notion | no existe | `FC-28` |
| sincronizacion cifrada propia | obsidian sync, evernote | delegada en terceros (guia) | `FC-32` |
| ocr en imagenes y pdf escaneados | evernote | no existe | `FC-25` |
| notas de voz y transcripcion | evernote, obsidian (grabadora), otter | solo se reproduce audio | `FC-26` |
| clipper de navegador | evernote, notion, obsidian | parcial: solo por url pegada | `FC-30` |
| anotar pdf | evernote, plugins de obsidian | no existe | `FC-24` |
| presentacion de una nota | evernote, obsidian | no existe | `FC-11` |
| elementos fijados o favoritos | notion, evernote, obsidian | solo accesos a secciones | `FC-01` |
| busquedas guardadas | evernote | parcial: solo notas | `FC-08` |
| nota aleatoria y «un dia como hoy» | obsidian, day one | no existe | `FC-02` |
| notas de reunion desde eventos | notion calendar, evernote | no existe | `FC-16` |
| automatizaciones | notion, workflow builder de slack, todoist | no existe | `FC-27` |
| mensajes a uno mismo, hilos y guardados | slack | parcial: captura rapida e `Inbox/` | `FC-18`, `FC-05` |
| fechas en lenguaje natural | todoist, things | no existe | `FC-03` |
| expansor de texto | textexpander, templater | parcial: comandos `/` | `FC-04` |
| vista de linea de tiempo | notion, clickup | no existe | `FC-17` |
| proyectos y objetivos | notion, linear | no existe (hay sesiones) | `FC-21` |
| tareas recurrentes en el tablero | todoist, trello (con automatizacion) | solo en polar y recordatorios | `FC-09` |

## 5. FUNCIONES PEDIDAS CON FRECUENCIA QUE NINGUNA CUBRE BIEN

son las que pueden diferenciar a enki. la valoracion de demanda es cualitativa (ver seccion 2).

- **`FC-07` salud del vault:** informe local de enlaces rotos, huerfanas, duplicadas y adjuntos sin uso.
- **`FC-06` revision diaria y semanal guiada:** un ritual que reune lo pendiente de todos los modulos.
- **`FC-05` triaje de la bandeja:** vaciar `Inbox/` con un gesto por nota, sin perder el contexto.
- **`FC-14` temporizador de enfoque con registro de tiempo ligado a tareas y notas.**
- **`FC-12` planificador de capacidad del dia:** ver si lo planificado cabe en el horario laboral.
- **`FC-15` personas y relaciones sin un crm aparte,** con cumpleaños en el calendario.
- **`FC-21` proyectos que unen notas, tarjetas, tareas y habitos** con progreso calculado.
- **`FC-26` transcripcion de voz totalmente local,** coherente con la promesa de privacidad.
- **`FC-10` lectura en voz alta,** util para accesibilidad y para repasar notas largas.

## 6. ESCALA DE DIFICULTAD Y TIEMPO

tiempo = jornadas completas de **una persona que ya conoce el codigo**, incluyendo lo descrito en la seccion 8. una semana son 5 jornadas.

| nivel | dificultad | tiempo | rasgos tipicos |
| --- | --- | --- | --- |
| 1 | muy baja | 2 a 5 dias | un servicio pequeño, sin vista nueva compleja, sin cambios de formato de datos |
| 2 | baja | 5 a 9 dias | un servicio y una vista, reutiliza motores existentes, riesgo acotado |
| 3 | media | 2 a 3 semanas | varios servicios y vistas, un formato de datos nuevo o escritura sobre notas |
| 4 | alta | 4 a 6 semanas | motor propio, dependencia nativa o control grafico nuevo, impacto en empaquetado o seguridad |
| 5 | muy alta | 8 semanas o mas | subsistema completo con riesgo de perdida de datos o de accesibilidad |

el valor para el usuario se anota como `alto`, `medio` o `bajo` y es independiente de la dificultad.

## 7. PRINCIPIOS DE FILTRADO

cada propuesta cumple, o lo declara, los principios del proyecto (`agents.md` y `readme.md`):

1. **local primero:** nada exige cuenta ni red. lo que use red o binarios nativos es opcional y viene desactivado.
2. **unificar sin duplicar:** se lee y escribe sobre `KanbanCard`, `PolarTask`, `NoteFile`, `Reminder` y compañia; no se crean segundos almacenes ni copias.
3. **escrituras seguras:** todo cambio al contenido de una nota pasa por `VaultService.WriteContentChecked`.
4. **sin competicion:** nada de puntos, rachas ni mensajes de culpa; las cifras describen, no obligan.
5. **mvvm y composicion manual:** sin contenedor de di ni capas genericas nuevas (`MainWindowViewModel` cablea los servicios).
6. **sin telemetria ni envio de notas fuera del equipo** salvo accion explicita del usuario.
7. **sesiones protegidas respetadas:** una funcion que lee notas no lee las sesiones bloqueadas ni las indexa en claro.
8. **diseño propio:** `CornerRadius="0"` y estilos existentes (`.docs/project-info/sistema-diseno-web.md`).

## 8. COSTE COMUN INCLUIDO EN CADA ESTIMACION

todas las estimaciones incluyen lo que el proyecto exige a cualquier funcion nueva:

- pruebas xunit de servicio y viewmodel y, si hay vista, pruebas de interfaz, con almacenamiento temporal aislado del vault real.
- textos en los siete recursos de idioma.
- accesibilidad: nombres accesibles, orden de foco y uso con teclado.
- entrada en la paleta de comandos y, si procede, atajo remapeable y ajuste para activarla o desactivarla.
- guia en `.docs/project-info/`, entrada en el manual integrado (`help/manual-es.md` y `help/manual-en.md`) y fragmento de `changelog.md`.
- revision de `ajustes > mantenimiento`, copia del vault, paquete de diagnostico y perfil de personalizacion cuando la funcion guarda datos nuevos.

## 9. FUERA DE ALCANCE (DESCARTADAS A PROPOSITO)

| idea | motivo |
| --- | --- |
| colaboracion en tiempo real, comentarios y permisos | el producto es individual por diseño |
| aplicacion movil propia | polar ya cubre el movil para tareas; seria otro proyecto |
| plugins de terceros | superficie de seguridad muy grande para un uso personal (ya valorado en la propuesta anterior) |
| gamificacion, rachas, puntos | choca con la filosofia del proyecto |
| telemetria o «insights» que salgan del equipo | choca con la privacidad |
| finanzas personales, correo, rss | otro dominio; no se relacionan de forma natural con las entidades actuales |
| grabacion pasiva de actividad en pantalla | invasiva y contraria a la privacidad |

## 10. RELACION CON ANALISIS ANTERIORES

existe un analisis previo (`new-features`, fechado el 2026-11-06, fichas `ALT`, `MED` y `BAJ`) que consta en el historial de git (`HEAD`) pero **no esta ahora en el arbol de trabajo** (`.docs/agent-docs/analysis/` estaba vacia al empezar este analisis; no se ha restaurado nada). cuatro de sus propuestas aun abiertas coinciden con otras de este catalogo; este analisis las amplia con el codigo reutilizable y la estimacion por niveles, no las sustituye:

| ficha anterior | tema | propuesta de este catalogo |
| --- | --- | --- |
| `MED-01` | tiempo real trabajado y temporizador de enfoque | `FC-14` |
| `BAJ-03` | publicar notas como sitio estatico | `FC-28` |
| `BAJ-04` | repaso espaciado para estudio | `FC-20` |
| `ALT-01` | sincronizacion de notas y captura desde el movil | `FC-32` (solo la sincronizacion; el movil queda fuera, ver seccion 9) |

las fichas `MED-02` a `MED-08`, `BAJ-01` y `BAJ-02` ya figuran como hechas en `changelog.md` y no se repiten. las demas (`ALT-02` a `ALT-05`, `BAJ-05` y `BAJ-06`) son mejoras de calidad, idiomas o una exploracion de trabajo en equipo, y quedan fuera de este catalogo de funcionalidades individuales.

siguiente lectura: [`02-dificultad-baja.md`](02-dificultad-baja.md).
