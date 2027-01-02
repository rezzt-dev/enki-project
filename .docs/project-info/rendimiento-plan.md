# Plan de rendimiento

Objetivo: que Enki responda al instante, gaste la memoria mínima y aguante vaults de 20 000 notas o más. Las
cifras de partida están en [rendimiento-linea-base.md](rendimiento-linea-base.md).

## Estado

- **Fase actual:** 2, datos que escalan. Implementada y medida; ver «Fase 2: qué se hizo».
- **Siguiente paso:** fase 3, listas virtualizadas.
- Las fases 0, 1 y 2 y la corrección de H20 están integradas en `beta-v3.0`.

## Hallazgos

| Id | Qué ocurre | Resultado |
| --- | --- | --- |
| H1 | Cada autoguardado recarga Notas entera | Confirmado: `Notas.Recargar`, hasta 186 ms en S |
| H2 | Cada autoguardado recorre el vault en el hilo de interfaz | Confirmado: 14,6 s en M, 303 s en L |
| H3 | Abrir una pestaña recorre el vault | Confirmado: 16–19 s en M, 308 s en L; 10 pestañas impiden arrancar M en 120 s |
| H4 | Resolver enlaces es O(enlaces × notas) | Confirmado: 0,06 ms por enlace en S y 4,5 ms en L. Es la mayor parte de H2 y H3 en L |
| H5 | El selector rápido busca en cada pulsación | Confirmado: 4,3 s por tecla en M y 13,8 s en L |
| H6 | Otros buscadores ejecutan la búsqueda en el hilo de interfaz | Confirmado por lectura; la búsqueda cuesta 4 s en M y 11,5 s en L |
| H7 | Un cambio recarga todas las secciones marcadas | Confirmado: Etiquetas, 4,1 s en M y 14,4 s en L tras cada guardado |
| H8 | La caché de notas se degrada al superar su tope | Confirmado, y ya en M: leer en caliente cuesta lo mismo que en frío |
| H9 | Pedir metadatos carga todo el contenido | Confirmado: mismas cifras y 5,8 GB asignados por recorrido en L |
| H10 | Las listas grandes no se virtualizan | Confirmado: Kanban, 31 s en L; carpeta plana, 77 s y 7,4 GB |
| H11 | Las miniaturas no tienen presupuesto | Confirmado por lectura; coste sin medir |
| H12 | `SectionHost` conserva todas las vistas | Confirmado: S pasa de 571 a 840 MB. No crece al repetir ciclos |
| H13 | Vistas monolíticas | Confirmado: construir Notas 573 ms, Ajustes 400 ms, Kanban 224 ms (máximos en S) |
| H14 | Cada pulsación copia el documento | No se nota hasta 128 KB: 27 ms p95 por tecla en S. Sin medir en notas mayores |
| H15 | Importación elemento a elemento | Confirmado en tareas (un guardado completo por tarjeta). En notas, 0,17 ms cada una |
| H16 | Registro de trazas activo en Release | **No confirmado:** quitarlo no cambia el arranque (n=10 por variante). Falta probarlo con terminal |
| H17 | `KanbanService.Save` serializa todo | Confirmado, impacto bajo: 13 ms con 2000 tarjetas. Importa al importar |
| H18 | Índice semántico en `float[]` | Confirmado por lectura; sin medir, requiere un modelo local |
| H19 | `net8.0` sin soporte | Confirmado |

Hallazgos nuevos:

| Id | Qué ocurre |
| --- | --- |
| H20 | Una nota de 2 a 5 MB agota el tiempo de una expresión regular al calcular su extracto, y la excepción impide leer todo el vault. Hay una corrección en curso, ajena a esta fase (`VaultServiceLargeNoteTests`); la línea base es anterior a ella |
| H21 | La precarga recarga secciones que el usuario ya ha abierto: volver a Kanban en S cuesta 1060 ms en vez de 20 |
| H22 | Las secciones precargadas no están listas: falta su primer layout, y Kanban tarda 0,9 s con 54 tarjetas |
| H23 | Tras salir de Sesiones, el hilo que compone la imagen sigue midiendo los trazos del grafo: en L, las dos secciones siguientes tardan unos 8,9 s aunque el hilo de interfaz responda |

Fallos funcionales vistos al medir, sin corregir: en el diseño predeterminado, Ctrl+P no lleva el foco a su cuadro
(`TitleBarView.axaml.cs`, `QuickSwitcherPopup_Opened`); la búsqueda global y la paleta de comandos usan el mismo
código, sin comprobar. Y el nombre de archivo de las tarjetas de Notas se dibuja sobre el extracto.

## Fase 1: qué se hizo

| Id | Cambio |
| --- | --- |
| H1 | Un guardado actualiza solo la tarjeta, la fila y las etiquetas de su nota (`NotesViewModel.Saved.cs`) |
| H2, H3 | Enlaces, relacionadas y menciones en segundo plano, cancelables y solo en la pestaña activa (`EditorViewModel.Links.cs`). Las pestañas restauradas ya no recorren el vault |
| H4 | `NoteLinkIndex` resuelve cada enlace en tiempo constante |
| H5, H6 | Selector rápido, Notas, vista simplificada y Archivos buscan fuera del hilo de interfaz, igual que el selector de enlaces y el aviso de enlaces rotos |
| H7, H21 | Las secciones ocultas se recargan al mostrarse o de una en una en reposo; las etiquetas se cuentan en segundo plano; la precarga salta lo ya abierto |
| H14 | Teclear ya no copia el documento |
| H16 | En Release el detalle de Avalonia solo se registra con `ENKI_TRACE_UI=1`. En una sesión corta eran 372 líneas (44 KB); no se mide efecto en tiempos |

Queda fuera de H3 crear las pestañas restauradas solo al seleccionarlas. Construir cada una cuesta 1 ms (nota
de 4 KB), 3 ms (32 KB) o 16 ms (128 KB), casi todo leer el archivo y montar el documento. Hacerlas perezosas
obliga a tocar el guardado y la detección de conflictos: pendiente de decidir.

Siguen en el hilo de interfaz, para las fases siguientes: renombrar una nota (recorre el vault) y listar una
carpeta sin búsqueda.

### Sin verificar

- **Sin medir:** no hay cifras posteriores a los cambios; no se afirma ninguna mejora de tiempos.
- `SimpleNotesViewUiTests.Search_MatchesNotesAtAnyDepth` falla: comprueba los resultados antes de que
  llegue la búsqueda.
- `NotesViewUiTests`, `NotesTemplatePickerUiTests` y `SimpleNotesViewUiTests` se quedan colgadas: les falta
  llamar a `HeadlessApp.PostToDispatcher()` en su preparación.
- `EditorContentToolsUiTests`, `EditorViewTablesUiTests`, `EditorViewZenModeUiTests` y
  `EnhancedDesignUiTests` ya lo llaman, pero no se han vuelto a ejecutar.
- Siete clases de interfaz no llegaron a ejecutarse.
- La suite unitaria completa no se ha repetido tras los últimos ajustes.

## Fase 2: qué se hizo

| Id | Cambio |
| --- | --- |
| H8, H9 | `VaultNoteCache` separa un catálogo de metadatos, que no se expulsa, de una caché de contenido de 16 MB. Listar no abre los archivos que no han cambiado y recorrer contenido no lo retiene |
| H4 | Índice inverso en `NoteLinkIndex`: renombrar, relacionadas y avisos de borrado leen solo las notas que enlazan |
| H5 | Búsqueda en varios hilos sobre búferes compartidos; el selector rápido publica primero títulos y etiquetas; los buscadores recorren el vault una vez mientras están abiertos (`OpenSearchNotes`) |
| H15 | Importar de otras aplicaciones escribe en segundo plano, con progreso, cancelación, un solo aviso de cambio y un solo guardado por almacén. Las importaciones grandes de archivos y el vaciado de papeleras grandes van en segundo plano |
| H17 | Un solo guardado del tablero al importar. No se agrupan los guardados interactivos: cada acción ya guarda una vez, y retrasarlo ampliaría la ventana de pérdida de datos |

Dos fallos corregidos por el camino: el informe de una importación interrumpida acababa en otra carpeta, y
cifrar en segundo plano mientras se bloqueaba la sesión habría podido usar la clave a medio borrar.

### Diferencia con el encargo

El catálogo no se actualiza por deltas: cada listado compara fecha y tamaño de cada archivo. Así no hay
eventos que perder ni dos caminos que mantener, y el modo por sondeo funciona igual. El coste es recorrer la
carpeta: 85 ms en L.

### Medidas

`scripts/performance-benchmark`, Release, sobre vaults sintéticos en Linux, antes (fase 1) y después. p50 /
p95 en ms.

| Operación | M antes | M después | L antes | L después |
| --- | --- | --- | --- | --- |
| Metadatos del vault, en caliente | 1801 / 1894 | 14 / 16 | 6736 / 6750 | 85 / 100 |
| Recorrer todo el contenido | 1825 / 1840 | 198 / 205 | 6752 / 6753 | 740 / 752 |
| Buscar una palabra frecuente | 1773 / 1794 | 58 / 64 | 6961 / 6996 | 198 / 310 |
| Buscar una palabra rara | 1786 / 1823 | 57 / 74 | 6960 / 6994 | 146 / 168 |
| Selector rápido: abrir | 1792 / 1810 | 13 / 14 | 7460 / 7839 | 66 / 77 |
| Selector rápido: una pulsación | 1831 / 1861 | 25 / 28 | 7272 / 7359 | 29 / 34 |

En L, lo que retiene `VaultService` baja de 68 a 31 MB y una búsqueda asigna unos 60 MB en vez de 4,6 GB.

### Presupuestos

- **Selector rápido, una pulsación ≤ 50 ms en L:** cumple (34 ms).
- **Primeros resultados de texto completo ≤ 150 ms en L:** **no cumple** (p95 de 168 a 310 ms). Unos 85 ms
  son recorrer la carpeta, que la interfaz solo paga en la primera búsqueda de cada apertura. La ventana de
  búsqueda global suma además su espera de 200 ms antes de buscar, que no se ha tocado.

### Sin verificar

- La RAM en reposo de la aplicación completa en L frente a S: solo se ha medido lo que retiene `VaultService`.
- El comportamiento en Windows y macOS.
- La importación, el vaciado de la papelera y el selector en la aplicación con ventana, en los dos diseños.
- El progreso y la cancelación no existen al copiar archivos sueltos ni notas.
- Las pruebas de interfaz de la fase 2 quedaron a medias: pasan 12 clases de 86 y el resto no se ha ejecutado.
- No se han medido el renombrado ni la importación, ni la alternativa de SQLite FTS5.
- `NotesViewModelQueryTests.SavedQuery_FiltersNestedNotesAndSurvivesReopen` falló una vez de forma
  intermitente: sin hilo de interfaz en la prueba, dos recargas pueden publicar a la vez.

## Orden propuesto

1. **Fase 1, liberar la interfaz** (H1, H2, H3, H5, H6, H7), **adelantando H4**. Sacar del hilo de interfaz un cálculo de
   300 s no basta: hay que dejar de hacerlo. `NoteRelationsService` ya usa un índice de notas que sirve para H4.
   H21 entra aquí; H14 y H16 pasan al final porque su efecto medido es nulo.
2. **Fase 2, datos que escalan** (H8, H9, H15, H17, H20): metadatos siempre en memoria y contenido aparte.
3. **Fase 3, listas virtualizadas** (H10, H11), empezando por Kanban y la rejilla de Notas.
4. **Fase 4, vistas baratas** (H12, H13, H22, H23).
5. **Fase 5, arranque y reposo.** 6. **Fase 6, resistencia**, con XL. 7. **Fase 7, .NET 10** (H19).

## Decisiones

| Decisión | Estado |
| --- | --- |
| Confirmar los cambios previos antes de empezar | Aprobada: commits `881167a` y `9a0a2e5` |
| Búsqueda: lectura en flujo o SQLite FTS5 | Lectura en flujo, sin dependencias ni texto derivado en disco |
| Guardar en disco datos derivados de las notas | Pendiente. Se propone no hacerlo hasta ver el arranque tras la fase 2 |
| Corregir el foco de Ctrl+P | Aprobada y corregida. La búsqueda global y la paleta de comandos fallan igual: pendiente |
| Corregir las tarjetas de Notas | Pendiente: cambia algo visible |
| Migrar a .NET 10 | Pendiente. Se propone al final, para no mezclar sus efectos |
| Presupuestos | Se propone no relajar ninguno |
