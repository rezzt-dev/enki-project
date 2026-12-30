# RELACIONES ENTRE FUNCIONALIDADES Y ORDEN DE DESARROLLO

## ESPAÑOL DE ESPAÑA: USO OBLIGATORIO DE Ñ

- todo texto en castellano debe usar español de españa (`es-ES`) y su ortografia, tambien en titulos y cuerpos de commits, changelogs, pull requests, merges y documentacion
- escribir siempre `ñ` en las palabras que la llevan y `Ñ` cuando corresponda la mayuscula; nunca sustituirlas por `n` o `N`
- la `ñ` es una letra distinta de la `n`; las instrucciones «sin acentos» o «sin tildes» solo afectan a las tildes de las vocales y nunca permiten eliminar la eñe
- ejemplos correctos: `añadir`, `diseño`, `año`, `tamaño`, `contraseña`, `español`, `españa` y `AÑADIDO`; sus formas con `n` son incorrectas cuando se refieren a esas palabras españolas
- conservar literalmente rutas, urls, nombres de archivo, identificadores tecnicos y texto de otros idiomas; esta regla no autoriza renombrarlos ni aplicar sustituciones indiscriminadas
- antes de entregar o publicar texto en castellano, revisar que ninguna palabra haya perdido su `ñ` o `Ñ`; esta regla prevalece sobre cualquier normalizacion a ascii o instruccion generica de eliminar acentos


> como se apoyan entre si las 32 propuestas, que modulos existentes tocan y en que orden convendria abordarlas. resumen en [`00-indice.md`](00-indice.md). todas las cifras de tiempo son orientativas (ver [`01-criterios-y-estado-actual.md`](01-criterios-y-estado-actual.md), seccion 2).

---

## 1. MATRIZ DE MODULOS TOCADOS

`x` indica que la funcion lee o escribe sobre la entidad real de ese modulo. ninguna crea un segundo almacen de esas entidades.

| id | funcionalidad | notas | kanban | polar | calendario | recordatorios | habitos y estadisticas | sesiones y grafo | archivos | asistente |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `FC-01` | elementos fijados | x | x |  |  |  |  | x |  |  |
| `FC-02` | un dia como hoy y nota al azar | x |  |  |  |  |  |  |  |  |
| `FC-03` | captura con fechas naturales | x | x |  | x | x |  |  |  |  |
| `FC-04` | snippets | x |  |  |  |  |  |  |  |  |
| `FC-05` | triaje de la bandeja | x | x |  |  | x |  | x |  |  |
| `FC-06` | revision guiada | x | x | x | x | x | x |  |  |  |
| `FC-07` | salud del vault | x |  |  |  |  |  | x | x |  |
| `FC-08` | busquedas guardadas globales | x | x | x |  | x |  |  |  |  |
| `FC-09` | tarjetas recurrentes |  | x |  | x |  | x |  |  |  |
| `FC-10` | lectura en voz alta | x |  |  |  |  |  |  |  |  |
| `FC-11` | modo presentacion | x |  |  |  |  |  |  |  |  |
| `FC-12` | planificador de capacidad |  | x | x | x |  |  |  |  |  |
| `FC-13` | panel de tareas del vault | x | x |  | x |  |  |  |  |  |
| `FC-14` | temporizador y registro de tiempo |  | x | x | x |  | x |  |  |  |
| `FC-15` | personas y relaciones | x |  |  | x | x |  |  |  |  |
| `FC-16` | notas de reunion | x | x |  | x | x |  |  |  |  |
| `FC-17` | linea de tiempo de tarjetas |  | x |  |  |  |  |  |  |  |
| `FC-18` | flujo de micro-notas | x | x |  |  | x |  |  |  |  |
| `FC-19` | biblioteca de lectura | x |  |  |  |  |  |  |  |  |
| `FC-20` | repaso espaciado | x |  |  | x |  | x |  |  |  |
| `FC-21` | proyectos y objetivos | x | x | x | x | x | x | x |  |  |
| `FC-22` | vistas de base de datos | x |  |  |  |  |  | x |  |  |
| `FC-23` | consultas incrustadas | x | x |  |  |  |  |  |  |  |
| `FC-24` | anotaciones en pdf | x |  |  |  |  |  |  | x |  |
| `FC-25` | ocr local | x |  |  |  |  |  |  | x | x |
| `FC-26` | notas de voz y transcripcion | x |  |  |  |  |  |  | x | x |
| `FC-27` | automatizaciones | x | x | x |  | x |  |  |  | x |
| `FC-28` | publicacion estatica | x |  |  |  |  |  | x |  |  |
| `FC-29` | citas y bibliografia | x |  |  |  |  |  |  | x |  |
| `FC-30` | extension de navegador | x | x |  |  |  |  |  |  |  |
| `FC-31` | lienzo de notas | x | x |  |  |  |  | x | x |  |
| `FC-32` | sincronizacion cifrada | x |  |  |  |  |  | x | x |  |

lectura rapida: las que tocan mas modulos (`FC-06`, `FC-21`, `FC-27`) son las que mas **conectan** el producto, y tambien las que mas pruebas de integracion piden. las de un solo modulo (`FC-02`, `FC-04`, `FC-10`, `FC-11`, `FC-17`, `FC-19`) son faciles de aislar y de entregar por separado.

## 2. DEPENDENCIAS

- **dependencias duras** (sin la primera no tiene sentido la segunda): `FC-23` necesita `FC-22` o `FC-13` (de ahi saldran sus resultados), y la extraccion de acciones de `FC-16` necesita `FC-13`.
- **dependencias blandas** (la segunda mejora mucho si existe la primera): el resto de flechas del grafo y las que cada ficha cita como «mejora con». el grafo recoge las principales, no todas.

```mermaid
flowchart LR
  FC03["FC-03 captura natural"] --> FC18["FC-18 flujo de micro-notas"]
  FC05["FC-05 triaje"] --> FC06["FC-06 revision guiada"]
  FC08["FC-08 busquedas guardadas"] --> FC01["FC-01 fijados"]
  FC08 --> FC22["FC-22 base de datos"]
  FC13["FC-13 tareas del vault"] ==> FC16["FC-16 notas de reunion"]
  FC13 ==> FC23["FC-23 consultas incrustadas"]
  FC22 ==> FC23
  FC13 --> FC21["FC-21 proyectos"]
  FC14["FC-14 temporizador"] --> FC12["FC-12 planificador"]
  FC14 --> FC21
  FC22 --> FC21
  FC22 --> FC15["FC-15 personas"]
  FC15 --> FC16
  FC09["FC-09 recurrentes"] --> FC27["FC-27 automatizaciones"]
  FC19["FC-19 biblioteca de lectura"] --> FC20["FC-20 repaso espaciado"]
  FC19 --> FC29["FC-29 citas"]
  FC25["FC-25 ocr"] --> FC24["FC-24 anotaciones pdf"]
  FC24 --> FC29
  FC26["FC-26 voz"] --> FC18
  FC26 --> FC16
```

las flechas gruesas (`==>`) son dependencias duras.

## 3. OLAS DE DESARROLLO RECOMENDADAS

la agrupacion sigue una idea simple: primero cerrar el ciclo de captura y orden, despues tareas y tiempo, despues conocimiento, y dejar para el final lo que exige binarios nativos o subsistemas enteros.

| ola | tema | funcionalidades | tiempo orientativo |
| --- | --- | --- | --- |
| a | captura y orden | `FC-03`, `FC-05`, `FC-01`, `FC-08`, `FC-02` | 3,5 a 5 semanas |
| b | tareas y tiempo | `FC-09`, `FC-13`, `FC-14`, `FC-12`, `FC-06` | 7 a 11 semanas |
| c | conocimiento | `FC-07`, `FC-04`, `FC-18`, `FC-19`, `FC-20`, `FC-22`, `FC-23` | 19 a 21 semanas |
| d | personas y proyectos | `FC-15`, `FC-16`, `FC-21`, `FC-17` | 11 a 13 semanas |
| e | medios y lectura | `FC-10`, `FC-11`, `FC-24`, `FC-25`, `FC-26` | 15 a 20 semanas |
| f | alcance y plataforma | `FC-27`, `FC-28`, `FC-29`, `FC-30` | 16 a 22 semanas |
| g | apuestas grandes | `FC-31`, `FC-32` | 20 a 26 semanas |

suma total: de **92 a 118 semanas** de una persona (mas de un año y medio de trabajo continuado). el catalogo no pretende abordarse entero; es un mapa para elegir.

### 3.1. ARRANQUE RECOMENDADO (6 A 9 SEMANAS)

`FC-03`, `FC-05`, `FC-01`, `FC-09`, `FC-13` y `FC-06`. criterio: valor alto o medio-alto, riesgo bajo y poca dependencia de terceros. juntas cubren el ciclo completo **capturar, ordenar, planificar y revisar** con lo que enki ya guarda:

1. `FC-03` convierte la captura rapida en el punto de entrada de tarjetas, recordatorios y notas.
2. `FC-05` y `FC-01` permiten vaciar la bandeja y tener a mano lo importante.
3. `FC-09` y `FC-13` reunen las tareas que hoy estan repartidas entre tableros, polar y notas.
4. `FC-06` cierra el ciclo con una revision periodica.

### 3.2. MEJOR RELACION VALOR / ESFUERZO

valor alto con dificultad baja (niveles 1 y 2): `FC-03`, `FC-05`, `FC-06`, `FC-07`, `FC-09`, `FC-12`.

### 3.3. A VALIDAR ANTES DE EMPEZAR

`FC-29` (nicho), `FC-31` (muy caro para su valor), `FC-32` (riesgo y contradice «sin servicio propio») y `FC-30` (mantenimiento externo al repositorio). conviene preguntar a varias personas que usen enki a diario antes de comprometer tiempo.

## 4. RIESGOS TRANSVERSALES

| tema | funcionalidades | accion recomendada |
| --- | --- | --- |
| datos personales de terceros | `FC-15` | excluir del paquete de diagnostico y de las herramientas del asistente salvo permiso; avisarlo en la guia |
| binarios nativos y empaquetado | `FC-10`, `FC-25`, `FC-26` | revisar `empaquetado-y-distribucion.md` y `politica-de-firma-y-ci-multiplataforma.md` antes de decidir; hacerlos opcionales y descargables |
| superficie de seguridad | `FC-27`, `FC-28`, `FC-30` | sin scripts ni shell, publicacion siempre explicita, canal local autenticado; pasar revision de seguridad |
| escrituras sobre notas del usuario | `FC-13`, `FC-18`, `FC-22`, `FC-19` | siempre por `VaultService.WriteContentChecked`, con pruebas de cambio externo concurrente |
| rendimiento en vaults grandes | `FC-07`, `FC-13`, `FC-22`, `FC-23` | indices incrementales sobre `VaultNoteCache` y tope de resultados |
| sesiones protegidas | todas las que leen notas | omitir las sesiones bloqueadas y no indexarlas en claro |
| accesibilidad | `FC-17`, `FC-31` | controles propios con teclado y nombres accesibles desde el primer dia |

## 5. SIGUIENTES PASOS

1. validar la lista con 3 a 5 personas que usen enki a diario (que echan en falta y que no usarian nunca).
2. elegir una ola y escribir una guia por funcion en `.docs/project-info/` con el formato de las existentes, antes de programar.
3. revisar `license.md`, el empaquetado y los datos guardados cuando una funcion añada dependencias, permisos o almacenamiento nuevos (ver `agents.md`).
4. este analisis no se refleja en `changelog.md`: no cambia codigo ni comportamiento.
