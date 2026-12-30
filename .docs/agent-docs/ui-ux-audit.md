# Auditoría de interfaz y experiencia de uso

Cuaderno de seguimiento del pulido visual y de interacción de Enki. Lo que falta, lo que está en duda y lo que ya se ha resuelto vive aquí; cualquier agente o persona que continúe el trabajo debe leerlo antes de tocar vistas y actualizarlo en el mismo turno en que cambie el código.

## Resumen

- **Estado:** pulido salvo lo que figura en «Pendiente».
- **Confianza:** alta en lo capturado (cuatro contextos y las dos formas); media en teclado y foco, cubiertos solo por pruebas automáticas; nula en lector de pantalla y ventanas nativas, sin comprobar.
- **Fecha:** 25 de diciembre de 2026.
- **Alcance:** todas las secciones, sus vistas alternativas, formularios, confirmaciones, estados vacíos y con datos, búsqueda global, paleta y las secciones de Ajustes. Fuera: vista simplificada de Notas, captura rápida, configuración inicial, estados de error provocados e idiomas distintos de es-ES.

**Fuente de verdad.** `CLAUDE.md`/`agents.md`; después `.docs/agent-docs/tema-diseno-estilo-enki.md`, `styles/Colors.axaml`, `styles/Styles.axaml`, `styles/Shape.axaml` y `styles/Typography.axaml`. Si la guía y el código difieren, manda el código y la guía se corrige. Reglas clave:

- Monocromo y esquinas rectas por defecto; radios solo con `{DynamicResource Radius…}`, colores solo con recursos.
- Texto informativo: `TextFaintBrush` como mínimo. `TextMutedBrush` e `Ink40` no se usan para información.
- Una sola `pill-primary` por cabecera: la acción que crea. El resto, `pill`, `ghost` o `icon-btn`.
- Texto visible siempre en los siete `Strings*.resx`; mayúsculas mediante `UpperCaseConverter`.
- Tamaños de texto solo con `FontSize…` (`{StaticResource}` en vistas, `{DynamicResource}` en `Setter`).
- Duraciones de `MotionService`; nunca literales en las vistas.

**Línea base técnica (antes de los cambios del 25-12-2026).** Avalonia 12.1 sobre .NET 8, CommunityToolkit.Mvvm, xUnit y Avalonia Headless con Skia. Compilación: 0 errores y 1 aviso (CA2027 en `MarkdownFormulaCache.cs`). `enki.Tests`: 3520/3527; los 7 fallos son de `PolarBuildConfigurationTests`, que invoca `msbuild` y necesita el SDK 10.0.112 de `global.json`. `enki.UITests`: 547/548; falla `AssistantViewUiTests.Section_EmptyChat_CentersTheComposer_AndDocksItOnceTheChatHasMessages` (desvío de 14,5 frente a ±1).

**Cómo ejecutar.** Con el SDK de `global.json`: `cd enki && dotnet build src/enki`, `dotnet test tests/enki.Tests` y `dotnet test tests/enki.UITests`. `global.json` admite cualquier SDK 10 desde el 10.0.112, pero no el 11: si el IDE dice que no encuentra MSBuild, falta ese SDK (`sudo pacman -S dotnet-sdk-10.0` en Arch; convive con el 11).

### Método y verificación visual

`enki/tests/enki.UITests/UiAuditCaptureTests.cs` es un arnés de capturas: monta la ventana real (`MainWindow`) con un almacén y unos ajustes temporales, en castellano, con Habilidades y Asistente activados, recorre todas las secciones y guarda una captura de cada una. Solo actúa si se definen las dos variables; sin ellas la prueba termina sin hacer nada y no altera la suite:

```bash
cd enki
ENKI_UI_AUDIT=/ruta/capturas ENKI_GRAPH_PREVIEW=/ruta/preview \
  dotnet test tests/enki.UITests/enki.UITests.csproj --filter "FullyQualifiedName~UiAuditCaptureTests"
```

Genera `<tema>-<ancho>x<alto>-<sección>.png` para `dark`/`light` a 1320 × 820 y `dark` a 980 × 620 y 1920 × 1080, además de `00-startup` (primer fotograma de la pantalla de arranque), `calendar-week`, `kanban-list` y `editor` (nota de ejemplo abierta). Para cambiar de vista usa los mismos comandos que la interfaz (`SetViewCommand`, `NavigateCommand`): asignar la propiedad directamente omite la reconstrucción y produce capturas engañosas. `ENKI_UI_AUDIT_PASS=sections` limita la ejecución a las secciones y `ENKI_UI_AUDIT_PASS=states` a los diálogos, los estados con datos, las vistas de árbol, la búsqueda global, la paleta y todas las secciones de Ajustes; sin ella se hacen las dos (56 capturas por contexto). `ENKI_UI_AUDIT_SHAPE=Rounded` captura la forma redondeada. Las capturas no se versionan. El asistente lee el estado real de la CLI de Claude del equipo (solo lectura), por lo que su pie puede mostrar la cuenta local: no compartir esas capturas fuera del equipo.

Las franjas de color en los bordes de algunos dígitos de las capturas son antialiasing subpíxel del render de Skia, no colores de la interfaz.

## Inventario

| Pantalla/componente | Estado | Prioridad | Última revisión |
| --- | --- | --- | --- |
| Tokens de color, tema oscuro | pulido | — | 2026-12-25 |
| Tokens de color, tema claro | pulido | — | 2026-12-25 |
| Campos de texto | pulido | — | 2026-12-25 |
| Botones, chips y casillas | pulido | — | 2026-12-25 |
| Escala tipográfica | pulido | — | 2026-12-25 |
| Barra lateral y selector de almacén | pulido | — | 2026-12-25 |
| Pantalla de arranque | pulido | — | 2026-11-25 |
| Inicio | pulido | — | 2026-12-25 |
| Notas › navegador y confirmación | pulido | — | 2026-12-25 |
| Notas › editor y panel lateral | pulido | — | 2026-12-25 |
| Notas › vista simplificada | pendiente | Media | — |
| Archivos › explorador y árbol | pulido | — | 2026-12-25 |
| Habilidades › explorador y árbol | pulido | — | 2026-12-25 |
| Habilidades › detalle y editor con datos | pendiente | Media | — |
| Sesiones | pulido | — | 2026-12-25 |
| Kanban › tablero, lista, detalle, edición y borrado | pulido | — | 2026-12-25 |
| Calendario › mes, semana, día, agenda y creación rápida | pulido | — | 2026-12-25 |
| Hábitos, vacío y con datos | pulido | — | 2026-12-25 |
| Estadísticas | pulido | — | 2026-12-25 |
| Recordatorios | pulido | — | 2026-12-25 |
| Notificaciones, vacío | pulido | — | 2026-12-25 |
| Etiquetas | pulido | — | 2026-12-25 |
| Papelera, vacía y con elementos | pulido | — | 2026-12-25 |
| Asistente | pulido | — | 2026-12-25 |
| Ajustes, todas las secciones | pulido | — | 2026-12-25 |
| Búsqueda global y paleta | pulido | — | 2026-12-25 |
| Captura rápida y configuración inicial | pendiente | Media | — |
| Textos es-ES | pulido | — | 2026-12-25 |
| Textos de los demás idiomas | pendiente | Media | — |

## Tareas transversales

**T1 · Contraste de los metadatos (hecho).** `TextBlock.faint`, `card-caption` y `trash-card-meta` pintaban fechas, contadores, rutas y ayudas con `TextMutedColor` (`#474747` en oscuro y `#B8B8B8` en claro): unos 2:1 sobre los fondos predeterminados, por debajo incluso del 3:1 de texto grande. La referencia web define ese gris para placeholders y estados deshabilitados, no para información. Se crea `TextFaintBrush` en `Colors.axaml`, derivado de `TextSecondaryColor` (mismo mecanismo que la rampa `Ink`): primero al 72 % (≈6:1 en oscuro y ≈4,3–4,5:1 en claro) y, desde el 25-12-2026, al 75 %, con mínimos de 6,22:1 y 4,82:1, siempre por debajo del secundario. `TextMuted` sigue reservado a lo inactivo (placeholder, días fuera de mes, tareas completadas, iconos decorativos de estados vacíos). No se añade ninguna variable al formato CSS de temas (sigue con 19) y los temas personalizados heredan la corrección a partir de su propio texto secundario.

**T2 · Cabeceras de página adaptables (hecho en todas las secciones).** Las acciones van a la derecha del titular en su misma fila y pasan de línea si no caben; la explicación queda debajo. Este patrón, el de las vistas actuales, sustituye a la decisión 3 del 25-11-2026 (confirmado el 25-12-2026). Lo que sigue describe la primera versión. Patrón común: microetiqueta, titular y explicación; una fila de acciones en `WrapPanel` (con `ItemSpacing`/`LineSpacing` de 10) que pasa a otra línea si no cabe, con el conmutador de vista a la derecha; una fila de ámbito + búsqueda elástica (columna `3*` con máximo de 480 y relleno a la derecha) + contador. Controles de 36 de alto. El contador usa el nuevo estilo `TextBlock.result-count` (texto de metadatos, sin caja) en vez de una tarjeta con borde que se leía como un botón deshabilitado.

**T3 · Terminología y tratamiento en castellano (hecho en es-ES).** «Vault», «bóveda» y «almacén» designaban lo mismo; «skill» y «habilidad», también. Se unifica en **almacén** y **habilidad** (122 cadenas), conservando rutas literales (`~/.agents/skills`, `SKILL.md`) y el «almacén seguro del sistema» de credenciales (donde convive con el almacén de notas se dice «almacén de notas»). Se elimina el «vosotros» en favor del tuteo del resto de la interfaz (6 cadenas), «Insights» pasa a «Análisis», «Nota nueva» a «Nueva nota», y los puntos suspensivos ASCII a «…».

**T4 · Barra lateral a altura mínima (hecho).** La lista de secciones ocupaba una fila `Auto`; a 620 px de alto empujaba fuera de la ventana el grupo inferior, incluido Ajustes. Ahora es una fila elástica con `ScrollViewer` propio y la entrada activa se desplaza a la vista al navegar.

**T5 · Microetiquetas sobre texto en minúsculas (hecho).** El estilo `eyebrow` (espaciado 4) solo funciona en mayúsculas; aplicado a «Todas las notas» producía «T o d a s  l a s  n o t a s». Se añade el conversor a mayúsculas en las 18 microetiquetas que recibían texto mixto.

**T6 · Escala tipográfica (hecho).** De 27 tamaños a ocho, en `styles/Typography.axaml`: 9,5 · 10,5 · 11,5 · 12,5 · 13,5 · 16 · 22 · 34. `TypographyScaleTests` impide volver a escribir tamaños a mano. Excepciones: marca, editores y miniatura del Panel de inicio en Ajustes.

**T7 · Estados de los campos de texto (hecho).** Fluent pintaba el fondo dentro de la plantilla y tapaba el de cada variante. `TextBox` conserva ahora su fondo al pasar el puntero, enfocar o deshabilitar, y el estado se señala con el borde (`Ink20`, `Ink40`, `Ink10`).

**T8 · Confirmaciones destructivas (hecho en las capturadas).** Patrón único: icono de alerta, microetiqueta en rojo, mensaje de 14, `ghost modal-cancel` y `pill-primary-danger` separados 18. Si el contenido va a la Papelera, el mensaje lo dice; «no se puede deshacer» se reserva para lo que de verdad es definitivo.

**T9 · Tablas (hecho en Kanban).** `Border.table-header`, `Button.table-sort` y `Button.table-row`. Etiquetas mantiene su tabla propia.

## Pendiente

- [Alta] Verificación manual en escritorio real: lector de pantalla, recorrido completo con teclado, zoom al 200 % y ventanas nativas (toda la interfaz).
- [Media] Capturar y revisar la vista simplificada de Notas, la captura rápida y la configuración inicial (`views/notes/SimpleNotesView.axaml` y vistas de arranque).
- [Media] Habilidades con datos: detalle y editor (`views/skills/SkillDetailView.axaml`, `views/skills/SkillEditorView.axaml`).
- [Media] Capturar Notificaciones con avisos; solo se ha visto vacía (`views/notifications/NotificationsView.axaml`).
- [Media] Editar tarjeta: en 1 de 8 capturas el selector «Columna» apareció vacío; no se ha podido reproducir a propósito ni se conoce la causa (`views/kanban/KanbanView.axaml`).
- [Media] Revisar es-419, en-US, en-GB, de-DE y fr-FR con los criterios de T3; es-419 conserva «vault» y «skill» (`localization/`).
- [Media] Kanban: «Añadir tarjeta» queda al pie de la columna, lejos de las tarjetas cuando hay pocas (`views/kanban/KanbanView.axaml`).
- [Media] Sesiones: «Predeterminada» indica «0 notas» mientras el grafo muestra 4 sin sesión; explicar la diferencia en la interfaz (`views/sessions/SessionsView.axaml`).
- [Media] Barra lateral: con todas las secciones activas sigue habiendo desplazamiento a 820 px de alto; valorar un espaciado más compacto (`views/shell/ShellView.axaml`).
- [Baja] Recordatorios a 980 px: los tres botones de la cabecera ocupan tres filas (`views/reminders/RemindersView.axaml`).
- [Baja] Calendario › semana a 980 px: el título del evento se queda en «Es…»; el texto completo está en la ayuda (`views/calendar/CalendarView.axaml`).
- [Baja] Calendario › mes a 980 × 620: el chip puede recortarse por abajo (`views/calendar/CalendarView.axaml`).
- [Baja] Calendario: el día actual es un círculo en el mes y un cuadrado en el minicalendario (`views/calendar/CalendarView.axaml`).
- [Baja] Editor: el título se repite cuando coincide con el primer encabezado (`views/editor/EditorView.axaml`).
- [Baja] Editor a 980 px: la barra de formato ocupa varias filas (`views/editor/EditorView.axaml`).
- [Baja] Kanban a 980 px: la barra de desplazamiento de la primera columna roza las tarjetas (`views/kanban/KanbanView.axaml`).
- [Baja] Retirar de los siete recursos las microetiquetas sin uso (`Notes_Eyebrow`, `Files_Eyebrow`, `Sessions_Eyebrow`, `Calendar_PageEyebrow`, `Habits_Eyebrow`, `Reminders_Eyebrow`, `Statistics_Eyebrow`, `Notifications_Eyebrow`, `Skills_Eyebrow`, `Trash_Eyebrow`, `Settings_Nav_Eyebrow`, `Dashboard_Eyebrow`, `Kanban_TaskMgmt_Eyebrow`).

## En duda

Nada por ahora. Las decisiones D1–D5 se resolvieron el 25-12-2026 (ver «Hecho»).

## Hecho

### 25 de diciembre de 2026 · decisiones del usuario

- **D1 · Acciones de cabecera.** Se queda como está el código: a la derecha del titular.
- **D2 · Casillas** · Radio 0 en la forma cuadrada; 5 en la redondeada, sin cambios · `styles/Shape.axaml`, `services/ShapeService.cs`, `ShapeServiceTests`.
- **D3 · Resaltado en claro** · `HighlightTextBrush` separa el texto y los iconos (`#7A5600`, al menos 5,1:1) del fondo amarillo, que no cambia; los temas personalizados siguen usando su `--highlight` en ambos · `styles/Colors.axaml`, `services/ThemeRegistry.cs`, `views/editor/Markdown/MarkdownStyle.cs`, `InputChromeUiTests`.
- **D4 · Textos de ejemplo** · Subida moderada, a petición del usuario: de 2,7:1 a unos 4,5:1 en oscuro y de 2,1:1 a unos 3,3:1 en claro, por debajo de los metadatos. En claro no llega a 4,5:1. Fluent los pintaba al 30 % de la tinta, no con `TextMutedBrush` como decía esta auditoría. Las tareas completadas no cambian · `styles/Colors.axaml`, `views/ai/AssistantComposerView.axaml`.
- **D5 · Escala tipográfica** · T6 aplicada en todas las vistas y estilos. Cambios más visibles: títulos de diálogo de 19 a 22, cifras de Estadísticas de 30 a 34 y de 26 a 22, títulos de Ajustes de 26 a 22 y título de la nota de 24 a 22 · `styles/Typography.axaml`, `views/`, `TypographyScaleTests`; `SimpleNotesViewUiTests` espera los tamaños nuevos.
- **Ajustes derivados** · «Todo el día» pasa a dos líneas en la semana y la ayuda de «Nuevo evento» usa 11,5, porque no cabían · `views/calendar/CalendarView.axaml`.
- **Arnés de capturas** · Las tandas incompletas se debían a lanzar en paralelo las dos pasadas sobre la misma carpeta: chocan en `00-startup`. Cada pasada necesita la suya.

**Verificación.** Con el SDK 10.0.112 y la configuración del repositorio: compilación con 0 errores y 0 avisos; `enki.Tests` 3530/3530 (los 7 fallos anteriores de `PolarBuildConfigurationTests` eran por faltar ese SDK) y `enki.UITests` 560/561, con el mismo fallo previo de `AssistantViewUiTests`, ahora con un desvío de 15,5. Capturas en cuadrado en oscuro a 980, 1320 y 1920 px y en claro a 1320 px, revisadas por mosaicos en las secciones principales. **No verificado:** los avisos de Markdown con el color nuevo solo se han comprobado por contraste calculado; la forma redondeada no se ha vuelto a capturar; sigue pendiente la comprobación manual de «Pendiente». Sin commits.

### 25 de diciembre de 2026

Verificación común, salvo que se indique otra cosa: compilación sin errores ni avisos nuevos, capturas revisadas y suites completas (ver el final del bloque).

- **2026-12-25 · Tokens de color** · `TextFaintBrush` del 72 % al 75 %; `eyebrow` de `Ink40` a `TextFaintBrush`; en claro, `DangerColor` `#F87171` → `#B91C1C` y `SuccessColor` `#4ADE80` → `#166534` · Las microetiquetas daban 3,8:1 en oscuro y 2,8:1 en claro; peligro, 2,3–2,5:1, y éxito, 1,5:1 · Contraste calculado sobre los cuatro fondos: tenue ≥ 6,22 y ≥ 4,82; peligro ≥ 6,23 y ≥ 5,38; éxito ≥ 9,88 y ≥ 5,93 (oscuro y claro) · `styles/Colors.axaml`, `styles/Styles.axaml`.
- **2026-12-25 · Campos de texto** · Fondo propio en todos los estados y bordes `Ink20`/`Ink40`/`Ink10` · Con foco se volvían negro o blanco puro; deshabilitados, una losa gris; sin clase `search`, borde blanco · `InputChromeUiTests` (6 casos) · `styles/Styles.axaml`.
- **2026-12-25 · Barra lateral** · Borde izquierdo de 3 px transparente en reposo, flecha del selector de almacén a la derecha y 12 px reservados a la barra de desplazamiento · El contenido saltaba 3 px al activarse y la barra tapaba las entradas · `InputChromeUiTests.NavItem_DoesNotShiftItsContent_WhenActivated` · `styles/Styles.axaml`, `views/shell/ShellView.axaml`.
- **2026-12-25 · Cabeceras** · Acción de crear como `pill-primary` en Inicio, Notas y Sesiones; Hábitos adopta la cabecera común; estados vacíos con el mismo verbo que la cabecera · No había jerarquía entre crear y el resto · `views/dashboard/DashboardView.axaml`, `views/notes/FullNotesView.axaml`, `views/sessions/SessionsView.axaml`, `views/habits/HabitsView.axaml`, `views/reminders/RemindersView.axaml`.
- **2026-12-25 · Calendario** · Barra en tres grupos con «Crear» rotulado; panel lateral plegado por debajo de 820 px sin guardar la preferencia; Semana y Día abren una hora antes de la actual; capacidad compacta «0/9 h» en Semana y centrada en Día; la hora del chip se oculta por debajo de 130 px; contorno de foco en las cabeceras plegables; ayuda de creación rápida en `TextFaintBrush` y dentro del margen · A 980 px las columnas quedaban en unos 38 px y la retícula abría en las 00:00 · Dos pruebas nuevas en `CalendarViewUiTests`; `CalendarDragUiTests` parte de la retícula arriba, sin cambios en sus aserciones · `views/calendar/`, `viewmodels/calendar/`.
- **2026-12-25 · Kanban** · Lista como tabla con columnas `5*,2*,3*,2.4*,28` y flecha solo en la columna activa; microetiqueta «Tarjeta» en el editor · Las cabeceras parecían botones deshabilitados y no coincidían con las filas; «Editar tarjeta» salía dos veces · `views/kanban/KanbanView.axaml`, `styles/Styles.axaml`, `localization/`.
- **2026-12-25 · Confirmaciones** · Eliminar nota, eliminar tarjeta y borrar recordatorios anuncian la Papelera en los siete idiomas; el diálogo de Etiquetas sigue el patrón común · Decían «no se puede deshacer», y el código los envía a la Papelera · Comportamiento comprobado en `KanbanViewModel.DeleteCard` y `ReminderService.ClearAll`; pruebas de localización correctas · `localization/`, `views/tags/TagManagerView.axaml`.
- **2026-12-25 · Habilidades › árbol** · Un solo estado vacío, texto en su fila y botón con icono · El texto se superponía a «Todas» y había dos estados vacíos apilados · `views/skills/SkillsTreeView.axaml`.
- **2026-12-25 · Ajustes** · Buscador con icono, títulos y botones en mayúsculas homogéneas, 16 px entre descripción e interruptor en 40 filas, tarjetas de plantilla de 182 de alto · Había descripciones cortadas o pegadas al interruptor · `views/settings/SettingsView.axaml`.
- **2026-12-25 · Textos recortados** · Pestañas del panel del editor solo con texto; accesos rápidos con relleno 12; estadísticas con ajuste de línea e iconos a la izquierda; contador del historial del asistente visible · `views/editor/EditorView.axaml`, `views/dashboard/DashboardView.axaml`, `views/statistics/StatisticsView.axaml`, `views/ai/AssistantView.axaml`.
- **2026-12-25 · Buscadores** · Altura 36 e icono en Recordatorios y Notificaciones · Eran distintos del resto · `views/reminders/RemindersView.axaml`, `views/notifications/NotificationsView.axaml`.
- **2026-12-25 · Castellano** · «Vault» → «almacén» en las cadenas de es-ES que quedaban; «Panel» → «Inicio» en atajos, módulos y perfiles · Aplicación de T3 y de la decisión 1 · `localization/Strings.es-ES.resx`.
- **2026-12-25 · Arnés** · Diálogos, estados con datos, vistas de árbol, todas las secciones de Ajustes y ancho de 1920 × 1080 · Faltaba verlos para poder corregirlos · `enki/tests/enki.UITests/UiAuditCaptureTests.cs`.

**Verificación.** Compilación con 0 errores y el mismo aviso previo. `enki.Tests`: 3520/3527, con los 7 fallos de `PolarBuildConfigurationTests` de la línea base. `enki.UITests`: 557/558 (10 pruebas nuevas), con el mismo fallo previo de `AssistantViewUiTests`. 224 capturas en cuadrado (oscuro y claro a 1320 × 820; oscuro a 980 × 620 y 1920 × 1080) y 56 en redondeado; se han inspeccionado por mosaicos las pantallas modificadas, no todas las imágenes una a una. `git diff --check` correcto. **No verificado:** teclado y foco a mano, lector de pantalla, zoom al 200 %, tema claro a 980 y 1920 px, forma redondeada en claro ni un escritorio real. Sin commits.
### 25 de noviembre de 2026 · decisiones del usuario

- **«Dashboard» → «Inicio» (decisión 1).** En es-ES: `Nav_Dashboard`, `Dashboard_Title`, `Settings_Nav_Dashboard`, `Settings_General_Dashboard_Title`, `Settings_General_Startup_Dashboard` y la descripción de la barra de desplazamiento de esa página. Los demás idiomas conservan su término.
- **Microetiqueta como contexto de grupo (decisión 2).** Seis claves nuevas `Nav_Group_*` en los siete recursos de idioma y uso uniforme en las cabeceras: *Espacio de trabajo* (Inicio); *Conocimiento* (Notas, Archivos, Sesiones, Etiquetas); *Organización* (Calendario, Kanban y su gestión de tareas, Recordatorios, Hábitos); *Actividad* (Estadísticas, Notificaciones); *Inteligencia artificial* (Habilidades); *Administración* (Papelera, Ajustes). En alemán y francés se han elegido términos que no coinciden con el inglés (`Verwaltung`, `Gestion`…) para cumplir `GermanAndFrench_DoNotContainUnreviewedEnglishCopies`. Las claves antiguas (`Notes_Eyebrow`, `Trash_Eyebrow`…) quedan sin uso en las vistas; `Kanban_Board_Eyebrow` sigue en el panel de Archivo.
- **Acciones en el mismo sitio (decisión 3).** Todas las secciones colocan sus acciones en una fila bajo la explicación, alineada a la izquierda y con ajuste de línea: Inicio (`Nueva nota`), Hábitos (`Nuevo hábito`), Estadísticas (selector de periodo), Papelera (total y `Vaciar papelera`), Kanban (modo, exportar, `Nueva columna`), la gestión de tareas de Polar (modo, sincronización, `Nueva lista`) y Calendario. En Calendario la cabecera pasa a ocupar todo el ancho y a estar siempre visible (antes vivía solo en la columna lateral y desaparecía al plegarla); la barra de navegación va debajo y, al tener sitio, muestra también el periodo («NOVIEMBRE 2026»), que antes quedaba oculto. Se mantienen como excepción el botón de cierre del panel de Archivo de Kanban (patrón de diálogo) y el botón de fusionar de Etiquetas, que va junto al recuento de seleccionadas en la fila de búsqueda.
- **Aviso de Habilidades reescrito (decisión 4).** `Skills_Page_StaticNotice` en los siete idiomas: las habilidades son instrucciones reutilizables en Markdown que el asistente de Enki puede seguir en un chat y que también se pueden instalar para Claude Code, Codex o Gemini CLI. Se respeta el tratamiento de cada idioma (tú en es-ES, impersonal en es-419, «du» en alemán, «vous» en francés).
- **«Habilidad» (decisión 5).** Se mantiene la unificación ya aplicada.

### 25 de noviembre de 2026

- **Arnés de capturas** `UiAuditCaptureTests` (ver «Método»). Motivo: verificar visualmente cada cambio en ambos temas y en la ventana mínima sin tocar datos reales.
- **Contraste de metadatos (T1).** `TextFaintBrush` en `styles/Colors.axaml`; `faint`, `card-caption` y `trash-card-meta` lo usan en `styles/Styles.axaml`. Motivo: ~2:1 era ilegible para fechas, contadores y rutas.
- **Cabeceras plegables del calendario.** `calendar-section-toggle` pasa de `TextMuted` a `TextSecondary` en reposo (`views/calendar/CalendarView.axaml`). Motivo: son controles interactivos y casi no se veían, sobre todo en tema claro.
- **Barra lateral (T4).** `views/shell/ShellView.axaml` y `ShellView.axaml.cs`: lista desplazable en fila elástica y `BringActiveNavItemIntoView` al cambiar de página. Motivo: a 620 px de alto Ajustes quedaba fuera de la ventana; con 11 secciones a 820 px la entrada activa podía quedar oculta.
- **Cabecera de Notas (T2).** `views/notes/FullNotesView.axaml`: acciones en `WrapPanel`, fila de almacén/búsqueda/contador, filtros avanzados con altura 36, rótulo en mayúsculas y flecha de estado, «Vistas guardadas» como placeholder del selector y «Limpiar filtros» como acción secundaria `ghost` con icono. Motivo: la búsqueda desaparecía bajo el contador a 1320 px en castellano y toda la fila se salía de la ventana a 980 px; los botones de filtros tenían alturas y tipografías distintas.
- **Cabecera de Archivos (T2).** `views/files/FilesBrowserView.axaml`: importar, tipo y orden en la primera fila con el conmutador de vista; almacén, búsqueda y contador en la segunda. Motivo: la búsqueda se reducía a «Bus…».
- **Cabecera de Habilidades (T2).** `views/skills/SkillsBrowserView.axaml`: mismo patrón; el botón «Nueva habilidad» usa icono y etiqueta con el tratamiento de los demás; se retira el botón de lupa que solo ocultaba la búsqueda contigua. Motivo: el contador quedaba cortado por el borde de la ventana y había dos lupas seguidas.
- **Contador de resultados.** Nuevo estilo `TextBlock.result-count` en `Styles.axaml`, usado en Notas, Archivos, Habilidades, Sesiones y Etiquetas. Motivo: la caja con borde de los contadores se leía como un botón deshabilitado y Recordatorios/Notificaciones/Etiquetas ya usaban texto suelto.
- **Etiquetas.** `views/tags/TagManagerView.axaml`: microetiqueta, titular en mayúsculas, búsqueda de 36 con icono y ancho elástico, botón de fusionar con icono y mayúsculas, cabeceras de columna en mayúsculas. Motivo: era la única página que no seguía la cabecera común.
- **Microetiquetas (T5).** Conversor a mayúsculas en 18 microetiquetas de Notas, Habilidades, Calendario, Kanban, Ajustes de tema, gestor de carpetas, adjuntos, historial del asistente y diálogos de Etiquetas.
- **Extracto de las tarjetas de nota.** `VaultService.ExtractTitleAndPreview` quita las marcas de Markdown sin dejar huecos, conserva guiones y guiones bajos dentro de las palabras, muestra el texto de enlaces y wikienlaces (o su alias), omite vallas de código y separadores de tabla y no deja espacio antes de la puntuación. El título se sigue detectando igual. Pruebas nuevas en `VaultServiceTests.ReadNoteMetadata_PreviewIsReadableTextWithoutMarkdownMarks` (6 casos). Motivo: «negrita , cursiva y un Plan de diseño .» y «auto guardado».
- **Castellano (T3).** `localization/Strings.es-ES.resx`: 122 cadenas unificadas en almacén/habilidad, 6 cadenas pasan de «vosotros» a tú, «Insights» → «Análisis», «Nota nueva» → «Nueva nota» (3), «...» → «…» (4), «Por día activo» → «por día activo» (aparece tras «4 ·») y los seis placeholders de búsqueda que no terminaban en «…» lo incorporan, como el resto.
- **Cabecera de columna de Kanban.** `views/kanban/KanbanView.axaml`: título y contador en una rejilla alineada a la izquierda (el título sigue recortándose con elipsis) y el campo de renombrar ocupa todo el ancho. Motivo: el contador flotaba a media cabecera, separado del título por el hueco reservado a las acciones que aparecen al pasar el puntero.
- **Recordatorios.** `Reminders_MarkAllReadButton` pasa de «Marcar todo como leído» a «Marcar todo como visto»: `ReminderService.MarkAllAsRead` marca como vistos los recordatorios que reclaman atención y deja la insignia a cero; los recordatorios no se «leen».
- **Icono de Kanban en Ajustes.** `SettingsViewModel`: `ViewColumnOutline`, el mismo de la barra lateral, en vez del icono del Panel de inicio.

### Verificación de esta revisión

`enki.Tests`: 3196/3196 correctas (3190 previas y 6 nuevas del extracto). `enki.UITests`: 497/497 correctas (494 previas y las 3 del arnés, que sin variables no actúan). Capturas revisadas tras cada bloque en oscuro, claro y 980 × 620. XML de las vistas y del recurso es-ES válido, `git diff --check` correcto y rutas citadas existentes. No se ha preparado el índice ni creado ningún commit.

### Revisiones anteriores

#### Resumen

Última revisión: 17 de noviembre de 2026. Alcance: ajustes de inteligencia artificial (activación, personalidad, proveedor, conexión, conversación, permisos, internet, búsqueda semántica e historial), sus confirmaciones y los controles de la cabecera mostrados por el usuario. Referencias: `tema-diseno-estilo-enki.md`, el sistema de diseño y los estilos Avalonia existentes. `.docs/agent-skills/` no existe en esta copia.

Inventario previo a la implementación:

| Superficie | Estado inicial (inventario previo) | Problema observado en el código |
| --- | --- | --- |
| Ajustes de IA | Pendiente, media | Densidad y jerarquía desiguales; ayudas esenciales con tinta demasiado tenue; acciones compiten con mensajes de estado. |
| Proveedor y conexión | Pendiente, media | Opciones en filas rígidas, órdenes no seleccionables y comprobación de conexión duplicada. |
| Conversación y permisos | Pendiente, media | Selectores compiten con las descripciones en columnas estrechas; falta separación entre opciones. |
| Personalidad | Pendiente, alta | Todo el panel se desplaza, incluidas las acciones; ancho y altura fijos. |
| Ámbito y permisos del chat | Pendiente, media | Detalles truncados y aviso final en una fila sin ancho restringido. |
| Modelo y esfuerzo | Pendiente, alta | Modelo predeterminado truncado; alturas desiguales y esfuerzo sin indicador de desplegable. |
| Evaluación | Pendiente, alta | Contenido sin desplazamiento general ni cabecera con cierre directo; estado vacío poco diferenciado. |
| Consentimiento y borrado de historial | Pendiente, media | Revisar ajuste a ventanas pequeñas y jerarquía de acciones. |
| Exportar, nuevo chat y panel lateral | Pendiente, media | Revisar accesibilidad y alineación con los selectores. Exportar usa el selector nativo de archivos; nuevo chat y panel actúan directamente. |

#### Pendiente

- Verificación manual en un escritorio real del selector de exportación del sistema y del lector de pantalla. Las capturas Skia y las pruebas headless no validan la apariencia de las ventanas nativas del sistema operativo.

#### En duda

Ninguna decisión de producto pendiente. Se conservan paleta, tipografías, geometría rectangular y comportamiento de permisos.

#### Hecho

- 17 de noviembre de 2026: reconocimiento del código, estilos, pruebas y documentación; inventario anterior registrado antes de modificar las vistas.

- 17 de noviembre de 2026: ajustes de IA con títulos que ajustan líneas, ayudas esenciales en tinta secundaria, campos de conversación bajo sus descripciones, opciones de autenticación y buscador que pasan a otra línea y estado de guardado separado de las acciones. Las órdenes de conexión se pueden seleccionar. Se elimina la comprobación duplicada del proveedor; sigue disponible en su tarjeta de conexión.
- 17 de noviembre de 2026: cabecera del chat en dos filas, con título y acciones arriba, selectores debajo y salto de línea según el ancho. Modelo de 208 px, controles de 36 px y flecha en el selector de esfuerzo. Borde de foco y apertura mediante los recursos del tema.
- 17 de noviembre de 2026: personalidad con pie de acciones fijo y cuerpo desplazable; ámbito seleccionado con fondo de tinta y detalles en varias líneas; avisos legibles sin truncar. `PopoverViewport` limita estos tres popups al tamaño de la ventana y restaura sus límites al cerrar.
- 17 de noviembre de 2026: evaluación con cabecera, cierre directo, métricas agrupadas, estado vacío diferenciado y resultados separados; consentimiento y borrado de historial con cuerpo desplazable y acciones que pasan a otra línea. `ModalOverlayHost.ConstrainContent` activa el ajuste a la ventana solo en estos diálogos.
- 17 de noviembre de 2026: primera validación del asistente: 26 pruebas correctas, incluidas dos variantes de tema de los popups, redimensionado vertical, Escape, retorno del foco y restauración de límites. Inspección de capturas Skia de personalidad, ámbito, esfuerzo, evaluación y tarjetas de ajustes; datos y ejecutables de prueba en carpetas temporales.

#### Evidencias y límites

Las pruebas `AssistantViewUiTests` generan capturas con `ENKI_GRAPH_PREVIEW=<carpeta>`: cabecera a 760 × 540, los tres popups en claro y oscuro, tarjetas de ajustes a 960 × 720 y evaluación a 640 × 380. No se guardan capturas ni datos personales en el repositorio. La restauración de dependencias resolvió el fallo inicial de compilación del paquete de diagnóstico, sin cambiar versiones ni referencias.

Validación final: `enki.Tests` ha pasado sus 3190 pruebas. La ejecución específica de `AssistantViewUiTests` con Skia ha pasado sus 26 pruebas tras la última modificación; incluye reducción a 320 × 380 para los límites del popup y evaluación a 640 × 380 con acciones visibles. Se han inspeccionado también las capturas finales del consentimiento y de la evaluación en ventana baja.

La ejecución adicional de **toda** la suite de interfaz con `ENKI_GRAPH_PREVIEW` terminó con 491 pruebas correctas y un fallo en `EditorViewImagesUiTests.PastingABitmapThatYieldsNoBytes_LeavesNeitherAttachmentNorBrokenLink`: esa prueba exige explícitamente el renderizador simulado, que no codifica bytes, mientras Skia sí codifica la imagen. No se ha modificado el editor para adaptar una prueba ajena al modo de capturas. La suite general ejecutada sin esa variable ha pasado sus 492 pruebas (0 fallos, 0 omitidas).

Cierre de la revisión: ajustes, cabecera y popups del alcance implementados y revisados mediante capturas. Comprobaciones obligatorias: 3190/3190 pruebas de lógica y 492/492 de interfaz correctas; 26/26 pruebas del asistente correctas también con Skia. `git diff --check`, XML de las vistas modificadas y existencia de rutas correctos. Lista de cambios revisada; no hay archivos preparados en el índice ni se ha creado ningún commit. Quedan únicamente las verificaciones manuales indicadas en «Pendiente».

#### Revisión transversal de botones secundarios (petición posterior)

17 de noviembre de 2026. Petición adicional: corregir todos los botones que parecen texto subrayado. Hallazgo previo: `Button.ghost` tiene `Padding=0`, carece de contorno y no neutraliza el fondo desactivado de Fluent; este fondo queda pegado a la etiqueta, como se aprecia en «Eliminar resultados locales». Afecta a los usos de la clase compartida en ajustes, diálogos y otras vistas. Objetivo de esta revisión, completado: dar geometría de botón secundario, mantener su jerarquía frente al primario y comprobar reposo, hover, foco y desactivado en ambos temas, con etiquetas directas y contenido compuesto.

Implementado en esta revisión: contorno secundario en `Button.ghost`, relleno interior, altura mínima y refuerzo de foco/hover; estado desactivado con fondo transparente y atenuación de toda la caja. Se conserva el nombre de clase para aplicar la corrección transversal a todas las vistas. Los usos compactos de calendario, Kanban, ajustes y avisos del shell que fijaban margen interior horizontal cero pasan a ocho unidades para que el texto no toque el contorno. Se actualiza `tema-diseno-estilo-enki.md`. Verificación de estilos y asistente completada: 80/80 pruebas correctas con Skia, incluida la matriz de estados en claro y oscuro. Las pruebas de estilo fijan un tema explícito al inicializarse para que su resultado no dependa del orden de otras pruebas. Inspeccionadas las capturas `secondary-buttons-dark.png`, `secondary-buttons-light.png` y la evaluación con sus nuevas acciones secundarias. Las dos suites generales se han comprobado de nuevo.

Alcance comprobado del estilo secundario: 158 botones con la clase exacta `ghost` repartidos en 27 vistas. Las acciones principales conservan su jerarquía. La suite de lógica vuelve a pasar con 3190/3190 pruebas; las pruebas de estilo y asistente pasan con 80/80. `git diff --check` y el análisis XML de las vistas también son correctos. Resultado general confirmado en el cierre de esta revisión.

La suite general de esta revisión detectó dos fallos de clic en `KanbanTagsUiTests`, uno por orientación. Diagnóstico: el botón secundario del filtro común de etiquetas aparece tras calcular cuántos chips quedan ocultos; con la nueva altura general hacía crecer la fila 14 unidades y desplazaba el tablero durante el clic. Se fija el tamaño compacto (altura mínima 22, relleno 8 × 2) en `TagFilterView` para conservar la altura de la fila. La prioridad de las tarjetas conserva su altura compacta de 24 y el desplegable de etiquetas mantiene su tamaño con margen interior horizontal. No se alteran las aserciones existentes de Kanban; la instrumentación temporal se ha retirado. Comprobaciones de regresión completadas tras este ajuste.

Comprobación tras corregir la altura del filtro: 86/86 pruebas específicas correctas con Skia (`ButtonChromeUiTests`, `AssistantViewUiTests` y `KanbanTagsUiTests`). Esto incluye el clic real de despliegue y la expansión dentro de los límites de la tarjeta en ambas orientaciones. La suite general se repite sin el modo de capturas, como exige su prueba del portapapeles.

Cierre de la petición posterior: 3190/3190 pruebas de lógica, 494/494 de interfaz y 86/86 comprobaciones específicas con Skia correctas, sin omisiones. El fallo de clic de Kanban y el aislamiento del tema de las pruebas quedan resueltos. XML y rutas de los archivos modificados revisados, `git diff --check` correcto e índice vacío. No se ha creado ningún commit.

### Resumen de la revisión del 25 de noviembre de 2026

**Estado general.** La aplicación tiene un sistema de diseño maduro y aplicado con disciplina (tokens de color, esquinas rectas, botones `pill`/`ghost`/`icon-btn`, popovers compartidos, movimiento centralizado). No hay colores fijos en las vistas ni radios fuera de las excepciones documentadas, y todos los botones de solo icono tienen nombre accesible o ayuda contextual. Los problemas encontrados son de **aplicación inconsistente** del sistema, no de ausencia de sistema: contraste insuficiente de los metadatos, cabeceras de página que no se adaptan al ancho, terminología mezclada en castellano y una barra lateral que no cabía a la altura mínima de la ventana.

**Alcance cubierto en esta revisión:** las 15 secciones principales (Panel de inicio, Notas, Archivos, Habilidades, Sesiones, Kanban, Calendario, Hábitos, Estadísticas, Recordatorios, Notificaciones, Etiquetas, Papelera, Asistente y Ajustes › General), la barra lateral y la pantalla de arranque, en tema oscuro y claro a 1320 × 820 y en oscuro al mínimo declarado de 980 × 620, más el texto en castellano de España (`Strings.es-ES.resx`) completo.

**Fuera de alcance todavía (ver «Pendiente»):** editor de notas con contenido, popovers y diálogos modales de cada sección, subsecciones de Ajustes distintas de General, captura rápida, configuración inicial (idioma y almacén), vista de árbol de Archivos y Habilidades, vista simplificada de Notas, estados de error y carga provocados, y los idiomas distintos de es-ES.

**Referencias consultadas:** `.docs/manager.md`, `agents.md`, `claude.md`, `.docs/agent-docs/tema-diseno-estilo-enki.md`, `.docs/project-info/sistema-diseno-web.md`, `styles/Colors.axaml`, `styles/Styles.axaml`. La carpeta `.docs/agent-skills/` que menciona el encargo no existe en esta copia; el equivalente es `.docs/skills/`, con guías genéricas (`csharp-developer`, `dotnet-core-expert`) que no aportan convenciones de interfaz propias de Enki, así que las decisiones se han tomado contra el sistema de diseño del proyecto.
