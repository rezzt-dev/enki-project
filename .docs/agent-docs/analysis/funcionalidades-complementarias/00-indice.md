# INDICE: FUNCIONALIDADES COMPLEMENTARIAS PARA ENKI

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> analisis de 32 funcionalidades principales que complementarian a enki: unas existen en notion, obsidian, evernote o slack (vistas desde el uso individual) y otras no las cubre bien ninguna de ellas pero se piden con frecuencia. cada una **se relaciona con lo que enki ya guarda** y se ordena por dificultad y tiempo de desarrollo. ninguna esta aprobada ni planificada: es un catalogo para decidir.

---

## 1. COMO LEER ESTE ANALISIS

| documento | contenido |
| --- | --- |
| [`00-indice.md`](00-indice.md) | este fichero: las 32 funcionalidades en dos lineas cada una, ordenadas por dificultad y tiempo |
| [`01-criterios-y-estado-actual.md`](01-criterios-y-estado-actual.md) | metodo, limites, lo que enki ya tiene, huecos frente a otras herramientas y escala de dificultad |
| [`02-dificultad-baja.md`](02-dificultad-baja.md) | fichas de los niveles 1 y 2 (`FC-01` a `FC-12`) |
| [`03-dificultad-media.md`](03-dificultad-media.md) | fichas del nivel 3 (`FC-13` a `FC-20`) |
| [`04-dificultad-alta.md`](04-dificultad-alta.md) | fichas del nivel 4 (`FC-21` a `FC-30`) |
| [`05-dificultad-muy-alta.md`](05-dificultad-muy-alta.md) | fichas del nivel 5 (`FC-31` y `FC-32`) |
| [`06-relaciones-y-orden-de-desarrollo.md`](06-relaciones-y-orden-de-desarrollo.md) | matriz de modulos tocados, dependencias, olas recomendadas y riesgos transversales |

cada ficha incluye referencia, que es, relacion con enki, base reutilizable en el codigo, trabajo nuevo, riesgos, dificultad, tiempo, valor y dependencias.

## 2. RESUMEN POR NIVEL

| nivel | dificultad | tiempo por funcion | funciones | suma orientativa |
| --- | --- | --- | --- | --- |
| 1 | muy baja | 2 a 5 dias | 4 (`FC-01` a `FC-04`) | 2 a 3 semanas |
| 2 | baja | 5 a 9 dias | 8 (`FC-05` a `FC-12`) | 9 a 12 semanas |
| 3 | media | 2 a 3 semanas | 8 (`FC-13` a `FC-20`) | 19 a 23 semanas |
| 4 | alta | 4 a 6 semanas | 10 (`FC-21` a `FC-30`) | 42 a 54 semanas |
| 5 | muy alta | 8 semanas o mas | 2 (`FC-31` y `FC-32`) | 20 a 26 semanas |

tiempos de una persona que conoce el codigo, con pruebas, traducciones y documentacion incluidas. son estimaciones, no mediciones (ver `01`, secciones 2 y 6). dentro de cada nivel el orden es de menor a mayor tiempo.

## 3. NIVEL 1: MUY BAJA (2 A 5 DIAS)

detalle en [`02-dificultad-baja.md`](02-dificultad-baja.md).

- **`FC-01` · elementos fijados** · 2 a 3 dias · valor medio · [ficha](02-dificultad-baja.md#fc-01-elementos-fijados)
  - fija notas, tableros kanban, sesiones y busquedas en una lista de accesos y en un bloque del dashboard.
  - guarda solo referencias en `VaultSettings` y amplia lo que ya hacen los tres accesos fijados de la barra lateral.
- **`FC-02` · un dia como hoy y nota al azar** · 2 a 3 dias · valor medio · [ficha](02-dificultad-baja.md#fc-02-un-dia-como-hoy-y-nota-al-azar)
  - muestra las notas escritas en la misma fecha de años anteriores y abre una nota antigua al azar con filtros.
  - se apoya en las fechas de `NoteFile` y las notas diarias, sin tocar el contenido.
- **`FC-04` · snippets y expansor de texto** · 3 a 4 dias · valor medio · [ficha](02-dificultad-baja.md#fc-04-snippets-y-expansor-de-texto)
  - expande abreviaturas propias (`;firma`) al escribir, con variables de fecha, titulo y cursor.
  - comparte el motor de variables de las plantillas y la lista de comandos `/` del editor.
- **`FC-03` · captura con fechas en lenguaje natural** · 3 a 5 dias · valor alto · [ficha](02-dificultad-baja.md#fc-03-captura-con-fechas-en-lenguaje-natural)
  - entiende «llamar al dentista mañana 10h !alta #salud» y crea la tarjeta o el recordatorio completo, con vista previa.
  - convierte la captura rapida existente en la entrada comun de notas, tarjetas y recordatorios.

## 4. NIVEL 2: BAJA (5 A 9 DIAS)

detalle en [`02-dificultad-baja.md`](02-dificultad-baja.md).

- **`FC-05` · triaje de la bandeja de entrada** · 5 a 7 dias · valor alto · [ficha](02-dificultad-baja.md#fc-05-triaje-de-la-bandeja-de-entrada)
  - recorre las notas de `Inbox/` una a una para mover, convertir en tarjeta, programar, etiquetar o archivar con un atajo.
  - cierra el ciclo de la captura rapida: hoy las ideas entran en `Inbox/` pero no hay un flujo para vaciarla.
- **`FC-06` · revision diaria y semanal guiada** · 5 a 7 dias · valor alto · [ficha](02-dificultad-baja.md#fc-06-revision-diaria-y-semanal-guiada)
  - asistente paso a paso por lo vencido, la bandeja, las notas de la semana, los habitos y lo proximo, que termina en una nota de revision.
  - junta datos de todos los modulos sin copiarlos y reaprovecha el calculo del resumen del asistente.
- **`FC-08` · busquedas guardadas globales** · 5 a 7 dias · valor medio · [ficha](02-dificultad-baja.md#fc-08-busquedas-guardadas-globales)
  - guarda cualquier busqueda global de notas, tarjetas, tareas y recordatorios y la fija en la barra lateral con su recuento.
  - generaliza las vistas guardadas que hoy solo existen para notas.
- **`FC-09` · tarjetas kanban recurrentes** · 5 a 7 dias · valor alto · [ficha](02-dificultad-baja.md#fc-09-tarjetas-kanban-recurrentes)
  - la tarjeta reaparece sola (diaria, semanal, mensual, anual) al completarla, con subtareas reiniciadas.
  - iguala a las tarjetas con polar y los recordatorios, que ya usan `PolarRecurrence`, y el calendario ya sabe expandirlas.
- **`FC-07` · salud del vault** · 6 a 8 dias · valor alto · [ficha](02-dificultad-baja.md#fc-07-salud-del-vault)
  - informa de enlaces rotos, notas huerfanas, titulos duplicados, notas vacias y adjuntos sin uso, con arreglos por lote confirmados.
  - usa el analisis del grafo y la papelera comun para que nada se pierda sin confirmacion.
- **`FC-10` · lectura en voz alta** · 6 a 8 dias · valor medio · [ficha](02-dificultad-baja.md#fc-10-lectura-en-voz-alta)
  - lee la nota o la seleccion con la voz del sistema, con pausa, velocidad y resaltado de la frase.
  - refuerza la accesibilidad y es totalmente local; depende de las voces de cada sistema operativo.
- **`FC-11` · modo presentacion** · 6 a 9 dias · valor medio · [ficha](02-dificultad-baja.md#fc-11-modo-presentacion)
  - convierte una nota en diapositivas a pantalla completa, partidas por `---` o por encabezados, con notas del orador.
  - reutiliza el renderizado de la exportacion y el modo zen, y puede exportar una pagina por diapositiva.
- **`FC-12` · planificador de capacidad del dia** · 6 a 9 dias · valor alto · [ficha](02-dificultad-baja.md#fc-12-planificador-de-capacidad-del-dia)
  - compara la carga del dia con el horario laboral, avisa de sobrecarga y propone un plan que el usuario ajusta.
  - amplia el panel «sin programadas» y el arrastre del calendario, que ya existen, sin duplicarlos.

## 5. NIVEL 3: MEDIA (2 A 3 SEMANAS)

detalle en [`03-dificultad-media.md`](03-dificultad-media.md).

- **`FC-16` · notas de reunion desde el calendario** · 2 semanas · valor medio · [ficha](03-dificultad-media.md#fc-16-notas-de-reunion-desde-el-calendario)
  - crea desde un evento una nota con agenda y asistentes y convierte los acuerdos en tarjetas o tareas.
  - junta calendario (incluidos los `.ics` externos), plantillas y kanban.
- **`FC-13` · panel de tareas del vault** · 2 a 3 semanas · valor alto · [ficha](03-dificultad-media.md#fc-13-panel-de-tareas-del-vault)
  - reune todas las casillas `- [ ]` de las notas con fecha y prioridad, y permite completarlas escribiendo en la nota.
  - une las tareas sueltas en notas con kanban, polar y calendario sin copiar datos.
- **`FC-14` · temporizador de enfoque y registro de tiempo** · 2 a 3 semanas · valor alto · [ficha](03-dificultad-media.md#fc-14-temporizador-de-enfoque-y-registro-de-tiempo)
  - temporizador que se inicia desde una tarjeta, tarea o nota y registra el tiempo real trabajado.
  - compara tiempo estimado y real en estadisticas y calendario, sin puntos ni rachas.
- **`FC-15` · personas y relaciones** · 2 a 3 semanas · valor medio · [ficha](03-dificultad-media.md#fc-15-personas-y-relaciones)
  - fichas de persona como notas con propiedades, mencion `@nombre`, cumpleaños en el calendario y avisos de contacto pendiente.
  - el historial son los backlinks de la nota: un crm personal sin almacen nuevo.
- **`FC-19` · biblioteca de lectura y resaltados** · 2 a 3 semanas · valor medio · [ficha](03-dificultad-media.md#fc-19-biblioteca-de-lectura-y-resaltados)
  - las paginas guardadas con el clip web pasan a tener estado (por leer, leyendo, leido) y resaltados como citas.
  - el estado va en el frontmatter y los resaltados son citas enlazadas, por lo que todo es buscable.
- **`FC-17` · linea de tiempo de tarjetas** · 3 semanas · valor medio · [ficha](03-dificultad-media.md#fc-17-linea-de-tiempo-de-tarjetas)
  - vista horizontal de tarjetas con inicio, vencimiento y flechas de dependencia, con arrastre para reprogramar.
  - aprovecha los campos de fecha, duracion y «bloquea a» que kanban ya guarda.
- **`FC-18` · flujo de micro-notas (canal personal)** · 3 semanas · valor alto · [ficha](03-dificultad-media.md#fc-18-flujo-de-micro-notas-canal-personal)
  - pantalla tipo chat contigo mismo: lineas con hora, hilos, fijados y promocion a nota, tarjeta o recordatorio.
  - cada entrada vive en la nota diaria con un `^id`, asi que grafo, busqueda y transclusion la ven.
- **`FC-20` · repaso espaciado** · 3 semanas · valor medio · [ficha](03-dificultad-media.md#fc-20-repaso-espaciado)
  - crea tarjetas de memoria desde las notas (`pregunta :: respuesta`) y las repasa con repeticion espaciada.
  - las notas siguen siendo la fuente; el progreso se guarda aparte y los repasos se ven en el calendario.

## 6. NIVEL 4: ALTA (4 A 6 SEMANAS)

detalle en [`04-dificultad-alta.md`](04-dificultad-alta.md).

- **`FC-23` · consultas incrustadas en notas** · 4 semanas · valor medio · [ficha](04-dificultad-alta.md#fc-23-consultas-incrustadas-en-notas)
  - un bloque `enki-query` en una nota muestra en vivo una lista o tabla de notas, tareas o tarjetas.
  - reutiliza el motor de consultas y el render de bloques; el lenguaje se limita a proposito.
- **`FC-21` · proyectos y objetivos** · 4 a 5 semanas · valor alto · [ficha](04-dificultad-alta.md#fc-21-proyectos-y-objetivos)
  - un proyecto agrupa notas, tarjetas, tareas, recordatorios y habitos bajo una meta y muestra su progreso con recuentos.
  - es la capa que une todos los modulos: una nota con propiedades que enlaza las entidades reales.
- **`FC-25` · ocr local** · 4 a 5 semanas · valor medio · [ficha](04-dificultad-alta.md#fc-25-ocr-local)
  - extrae el texto de imagenes y pdf escaneados en el equipo para que sea buscable.
  - se guarda como indice fuera del vault y alimenta la busqueda global y la semantica.
- **`FC-28` · publicacion estatica de sesiones** · 4 a 5 semanas · valor medio · [ficha](04-dificultad-alta.md#fc-28-publicacion-estatica-de-sesiones)
  - exporta una sesion o seleccion de notas a un sitio web estatico con indice, enlaces internos y busqueda.
  - reutiliza el compositor html de la exportacion; sin servidor propio y con publicacion siempre explicita.
- **`FC-29` · citas y referencias bibliograficas** · 4 a 5 semanas · valor bajo (alto para su publico) · [ficha](04-dificultad-alta.md#fc-29-citas-y-referencias-bibliograficas)
  - importa bibtex o csl json, cita con `[@clave]` y genera la bibliografia, tambien en el pdf.
  - cada referencia es una nota enlazable, conectada con la biblioteca de lectura y los pdf anotados.
- **`FC-24` · anotaciones en pdf** · 4 a 6 semanas · valor medio · [ficha](04-dificultad-alta.md#fc-24-anotaciones-en-pdf)
  - resalta y comenta texto en el visor de pdf y vuelca cada resaltado a una nota con enlace a su pagina.
  - las anotaciones viven en markdown, no dentro del pdf, y se pueden buscar y enlazar.
- **`FC-27` · automatizaciones locales** · 4 a 6 semanas · valor medio · [ficha](04-dificultad-alta.md#fc-27-automatizaciones-locales)
  - reglas «cuando ocurra x, haz y» con un catalogo cerrado de disparadores y acciones, sin scripts ni red.
  - usa los eventos y las rutas comprobadas que ya emplean los servicios y el asistente, con registro y limite anti-bucles.
- **`FC-30` · extension de navegador** · 4 a 6 semanas · valor medio · [ficha](04-dificultad-alta.md#fc-30-extension-de-navegador)
  - extension que envia a enki la seleccion o la pagina legible con destino, etiquetas y sesion elegibles.
  - es un cliente nuevo de la tuberia local de `--capture` y del clip web existentes.
- **`FC-22` · vistas de base de datos sobre notas** · 5 a 6 semanas · valor alto · [ficha](04-dificultad-alta.md#fc-22-vistas-de-base-de-datos-sobre-notas)
  - tabla, tablero y galeria sobre las notas de una carpeta o etiqueta, con celdas editables, orden y agrupacion.
  - editar una celda escribe el frontmatter de la propia nota: base de datos sin copiar los datos.
- **`FC-26` · notas de voz y transcripcion local** · 5 a 6 semanas (fase 1: 1 semana) · valor alto · [ficha](04-dificultad-alta.md#fc-26-notas-de-voz-y-transcripcion-local)
  - graba audio, lo guarda como adjunto y lo transcribe en el equipo con un modelo local opcional.
  - hace buscable lo hablado y resuelve que el asistente hoy no pueda leer audio.

## 7. NIVEL 5: MUY ALTA (8 SEMANAS O MAS)

detalle en [`05-dificultad-muy-alta.md`](05-dificultad-muy-alta.md).

- **`FC-31` · lienzo de notas** · 8 a 10 semanas · valor medio · [ficha](05-dificultad-muy-alta.md#fc-31-lienzo-de-notas)
  - espacio infinito con notas, imagenes y tarjetas unidas por flechas, guardado en un formato abierto `.canvas`.
  - cada nodo referencia una entidad real y complementa al grafo con relaciones dibujadas a mano.
- **`FC-32` · sincronizacion propia cifrada de extremo a extremo** · 12 a 16 semanas · valor alto para quien usa varios equipos · [ficha](05-dificultad-muy-alta.md#fc-32-sincronizacion-propia-cifrada-de-extremo-a-extremo)
  - sincroniza el vault entre equipos con cifrado propio, gestion de dispositivos y resolucion de conflictos.
  - hoy se delega en syncthing o dropbox; es el mayor riesgo del catalogo y choca con no tener servicio propio.

## 8. DECISIONES RAPIDAS

- **arranque recomendado (6 a 9 semanas):** `FC-03`, `FC-05`, `FC-01`, `FC-09`, `FC-13`, `FC-06`.
- **valor alto con poco esfuerzo:** `FC-03`, `FC-05`, `FC-06`, `FC-07`, `FC-09`, `FC-12`.
- **diferencian a enki de las demas herramientas:** `FC-07`, `FC-14`, `FC-12`, `FC-06`, `FC-26`.
- **validar antes de empezar:** `FC-29`, `FC-30`, `FC-31`, `FC-32`.

el plan por olas, la matriz de modulos tocados y los riesgos transversales estan en [`06-relaciones-y-orden-de-desarrollo.md`](06-relaciones-y-orden-de-desarrollo.md).
