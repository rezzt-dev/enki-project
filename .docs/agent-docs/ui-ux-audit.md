# Auditoría de interfaz y experiencia de uso

Cuaderno de seguimiento del pulido visual y de interacción de Enki. Lo que falta, lo que está en duda y lo que ya se ha resuelto vive aquí; cualquier agente o persona que continúe el trabajo debe leerlo antes de tocar vistas y actualizarlo en el mismo turno en que cambie el código.

## Resumen

**Última revisión:** 25 de noviembre de 2026.

**Estado general.** La aplicación tiene un sistema de diseño maduro y aplicado con disciplina (tokens de color, esquinas rectas, botones `pill`/`ghost`/`icon-btn`, popovers compartidos, movimiento centralizado). No hay colores fijos en las vistas ni radios fuera de las excepciones documentadas, y todos los botones de solo icono tienen nombre accesible o ayuda contextual. Los problemas encontrados son de **aplicación inconsistente** del sistema, no de ausencia de sistema: contraste insuficiente de los metadatos, cabeceras de página que no se adaptan al ancho, terminología mezclada en castellano y una barra lateral que no cabía a la altura mínima de la ventana.

**Alcance cubierto en esta revisión:** las 15 secciones principales (Panel de inicio, Notas, Archivos, Habilidades, Sesiones, Kanban, Calendario, Hábitos, Estadísticas, Recordatorios, Notificaciones, Etiquetas, Papelera, Asistente y Ajustes › General), la barra lateral y la pantalla de arranque, en tema oscuro y claro a 1320 × 820 y en oscuro al mínimo declarado de 980 × 620, más el texto en castellano de España (`Strings.es-ES.resx`) completo.

**Fuera de alcance todavía (ver «Pendiente»):** editor de notas con contenido, popovers y diálogos modales de cada sección, subsecciones de Ajustes distintas de General, captura rápida, configuración inicial (idioma y almacén), vista de árbol de Archivos y Habilidades, vista simplificada de Notas, estados de error y carga provocados, y los idiomas distintos de es-ES.

**Referencias consultadas:** `.docs/manager.md`, `agents.md`, `claude.md`, `.docs/agent-docs/tema-diseno-estilo-enki.md`, `.docs/project-info/sistema-diseno-web.md`, `styles/Colors.axaml`, `styles/Styles.axaml`. La carpeta `.docs/agent-skills/` que menciona el encargo no existe en esta copia; el equivalente es `.docs/skills/`, con guías genéricas (`csharp-developer`, `dotnet-core-expert`) que no aportan convenciones de interfaz propias de Enki, así que las decisiones se han tomado contra el sistema de diseño del proyecto.

### Método y verificación visual

`enki/tests/enki.UITests/UiAuditCaptureTests.cs` es un arnés de capturas: monta la ventana real (`MainWindow`) con un almacén y unos ajustes temporales, en castellano, con Habilidades y Asistente activados, recorre todas las secciones y guarda una captura de cada una. Solo actúa si se definen las dos variables; sin ellas la prueba termina sin hacer nada y no altera la suite:

```bash
cd enki
ENKI_UI_AUDIT=/ruta/capturas ENKI_GRAPH_PREVIEW=/ruta/preview \
  dotnet test tests/enki.UITests/enki.UITests.csproj --filter "FullyQualifiedName~UiAuditCaptureTests"
```

Genera `<tema>-<ancho>x<alto>-<sección>.png` para `dark`/`light` a 1320 × 820 y `dark` a 980 × 620, además de `00-startup` (primer fotograma de la pantalla de arranque), `calendar-week`, `kanban-list` y `editor` (nota de ejemplo abierta). Para cambiar de vista usa los mismos comandos que la interfaz (`SetViewCommand`, `NavigateCommand`): asignar la propiedad directamente omite la reconstrucción y produce capturas engañosas. Las capturas no se versionan. El asistente lee el estado real de la CLI de Claude del equipo (solo lectura), por lo que su pie puede mostrar la cuenta local: no compartir esas capturas fuera del equipo.

Las franjas de color en los bordes de algunos dígitos de las capturas son antialiasing subpíxel del render de Skia, no colores de la interfaz.

### Inventario de pantallas y componentes

Estado: **pulido** (revisado y corregido en esta revisión o en la anterior), **revisado** (capturado y sin defectos relevantes, con pendientes menores), **pendiente** (no capturado o con defectos abiertos), **en duda** (requiere decisión).

| Pantalla o componente | Estado | Fecha | Observaciones |
| --- | --- | --- | --- |
| Barra lateral (navegación principal) | Pulido | 25-11-2026 | Desplazamiento propio y entrada activa siempre visible; el grupo inferior y Ajustes quedan fijos. |
| Pantalla de arranque | Revisado | 25-11-2026 | Marca, rótulo y barra de progreso correctos en ambos temas. |
| Inicio (antes Dashboard) | Pulido | 25-11-2026 | Nombre traducido, microetiqueta de grupo y acción bajo la explicación. |
| Notas › navegador | Pulido | 25-11-2026 | Cabecera en dos filas, búsqueda siempre visible, filtros avanzados homogéneos, extracto limpio. |
| Notas › editor y pestañas | Revisado | 25-11-2026 | Nota con negrita, tareas, cita, código y tabla en ambos temas. Paneles de propiedades y adjuntos sin capturar. |
| Notas › vista simplificada | Pendiente | — | No capturada. |
| Archivos › explorador | Pulido | 25-11-2026 | Misma cabecera en dos filas que Notas; contador sin caja. |
| Archivos › árbol y previsualización | Pendiente | — | No capturados. |
| Habilidades › explorador | Pulido | 25-11-2026 | Cabecera en dos filas; una sola búsqueda; botón primario con el mismo tratamiento tipográfico. |
| Habilidades › árbol, detalle y editor | Pendiente | — | No capturados; estado vacío solapado a 620 px. |
| Sesiones | Revisado | 25-11-2026 | Contador sin caja. Recuento «0 notas» de la sesión predeterminada por verificar. |
| Kanban › tablero | Pulido | 25-11-2026 | Contador junto al título de la columna. Pendiente la posición de «Añadir tarjeta». |
| Kanban › lista | Revisado | 25-11-2026 | Cabeceras ordenables con aspecto de botón deshabilitado (pendiente). |
| Kanban › formularios y popovers | Pendiente | — | No capturados. |
| Calendario › mes | Pulido | 25-11-2026 | Cabecera a todo el ancho, barra bajo la explicación con el periodo visible, cabeceras plegables legibles. Pendiente la retícula a 980 × 620. |
| Calendario › semana | Revisado | 25-11-2026 | Cabeceras de día en mayúsculas como las del mes; abre en las 00:00 (pendiente). |
| Calendario › día, agenda y popovers | Pendiente | — | No capturados. |
| Hábitos (vacío) | Pulido | 25-11-2026 | Estado vacío claro; acción principal bajo la explicación. |
| Hábitos (con datos) | Pendiente | — | No capturado. |
| Estadísticas | Pulido | 25-11-2026 | Selector de periodo bajo la explicación; texto de media corregido. |
| Recordatorios | Revisado | 25-11-2026 | «Marcar todo como visto», acorde con lo que hace la acción. |
| Notificaciones | Revisado | 25-11-2026 | Estado vacío claro. |
| Etiquetas | Pulido | 25-11-2026 | Cabecera alineada con el resto de secciones; columnas en mayúsculas; búsqueda con icono. |
| Papelera (vacía) | Pulido | 25-11-2026 | Tratamiento de «vosotros» corregido en el subtítulo. |
| Papelera (con elementos) | Pendiente | — | No capturada con contenido. |
| Asistente › sección completa | Revisado | 25-11-2026 | Revisado a fondo el 17-11-2026; terminología del almacén unificada. |
| Ajustes › General | Revisado | 25-11-2026 | Icono de Kanban corregido en la navegación de Ajustes. |
| Ajustes › resto de subsecciones | Pendiente | — | Solo IA revisada (17-11-2026). |
| Captura rápida, configuración inicial | Pendiente | — | No capturadas. |
| Diálogos modales y popovers compartidos | Pendiente | — | Solo los del asistente revisados (17-11-2026). |
| Botones secundarios (`ghost`) | Pulido | 17-11-2026 | Revisión transversal anterior. |
| Texto en castellano (`es-ES`) | Pulido | 25-11-2026 | Terminología, tratamiento y puntuación unificados (ver T3). |
| Otros idiomas | Pendiente | — | No revisados. |

### Tareas transversales

**T1 · Contraste de los metadatos (hecho).** `TextBlock.faint`, `card-caption` y `trash-card-meta` pintaban fechas, contadores, rutas y ayudas con `TextMutedColor` (`#474747` en oscuro y `#B8B8B8` en claro): unos 2:1 sobre los fondos predeterminados, por debajo incluso del 3:1 de texto grande. La referencia web define ese gris para placeholders y estados deshabilitados, no para información. Se crea `TextFaintBrush` en `Colors.axaml`, derivado de `TextSecondaryColor` al 72 % (mismo mecanismo que la rampa `Ink`): ≈6:1 en oscuro y ≈4,3–4,5:1 en claro, siempre por debajo del secundario. `TextMuted` sigue reservado a lo inactivo (placeholder, días fuera de mes, tareas completadas, iconos decorativos de estados vacíos). No se añade ninguna variable al formato CSS de temas (sigue con 19) y los temas personalizados heredan la corrección a partir de su propio texto secundario.

**T2 · Cabeceras de página adaptables (hecho en todas las secciones).** Desde la decisión 3 del usuario, todas las acciones de cabecera van bajo la explicación (ver «Hecho»). Patrón común: microetiqueta, titular y explicación; una fila de acciones en `WrapPanel` (con `ItemSpacing`/`LineSpacing` de 10) que pasa a otra línea si no cabe, con el conmutador de vista a la derecha; una fila de ámbito + búsqueda elástica (columna `3*` con máximo de 480 y relleno a la derecha) + contador. Controles de 36 de alto. El contador usa el nuevo estilo `TextBlock.result-count` (texto de metadatos, sin caja) en vez de una tarjeta con borde que se leía como un botón deshabilitado.

**T3 · Terminología y tratamiento en castellano (hecho en es-ES).** «Vault», «bóveda» y «almacén» designaban lo mismo; «skill» y «habilidad», también. Se unifica en **almacén** y **habilidad** (122 cadenas), conservando rutas literales (`~/.agents/skills`, `SKILL.md`) y el «almacén seguro del sistema» de credenciales (donde convive con el almacén de notas se dice «almacén de notas»). Se elimina el «vosotros» en favor del tuteo del resto de la interfaz (6 cadenas), «Insights» pasa a «Análisis», «Nota nueva» a «Nueva nota», y los puntos suspensivos ASCII a «…».

**T4 · Barra lateral a altura mínima (hecho).** La lista de secciones ocupaba una fila `Auto`; a 620 px de alto empujaba fuera de la ventana el grupo inferior, incluido Ajustes. Ahora es una fila elástica con `ScrollViewer` propio y la entrada activa se desplaza a la vista al navegar.

**T5 · Microetiquetas sobre texto en minúsculas (hecho).** El estilo `eyebrow` (espaciado 4) solo funciona en mayúsculas; aplicado a «Todas las notas» producía «T o d a s  l a s  n o t a s». Se añade el conversor a mayúsculas en las 18 microetiquetas que recibían texto mixto.

**T6 · Escala tipográfica (pendiente, alta).** Hay 27 tamaños distintos en las vistas (de 7 a 34). Los de 7–8 corresponden casi todos a la miniatura del Panel de inicio en Ajustes, que es intencionada, pero conviven 9; 9,5; 10; 10,5; 11; 11,5; 12; 12,5; 13; 13,5; 14 y 14,5 para funciones equivalentes. Propuesta: fijar una escala de 9,5 (microetiqueta) · 10,5 (metadato) · 11,5 (etiqueta de control) · 12,5 (texto de fila) · 13,5 (cuerpo) · 16 · 22 · 34 como estilos con nombre y migrar vista por vista con capturas antes y después. No se ha abordado por su riesgo de regresión en 49 vistas.

## Pendiente

Prioridad orientativa entre corchetes.

### Transversal

- [Alta] T6, escala tipográfica (ver arriba).
- [Alta] Revisar con el arnés los popovers y diálogos de cada sección (crear tarjeta, evento, recordatorio, hábito, carpeta, renombrar, confirmaciones destructivas) y comprobar que todas las confirmaciones destructivas usan el mismo patrón (`modal-cancel` + acción de peligro), con foco inicial y Escape.
- [Media] El foco de teclado de las cabeceras plegables del calendario (`calendar-section-toggle`) solo se distingue por pasar del texto secundario al principal; añadir una señal adicional (subrayado o contorno) para que no dependa solo del tono.
- [Media] La lista de secciones de la barra lateral muestra el indicador fino del `ScrollViewer` siempre que no cabe; valorar si conviene compactar el espaciado de `nav-item` (4) para que 11 secciones quepan a 820 px.
- [Media] Revisar los demás idiomas (es-419, en-US, en-GB, de-DE, fr-FR) con los mismos criterios de T3; es-419 conserva «vault»/«skill».

### Por pantalla

- [Media] Habilidades: a 620 px de alto, el estado vacío centrado se superpone a la etiqueta de carpeta «TODAS» del panel.
- [Media] Calendario › mes: en celdas estrechas el chip del evento muestra «Es…» porque la hora ocupa casi todo el ancho; ocultar la hora o pasarla a segunda línea por debajo de cierto ancho.
- [Media] Calendario a 980 × 620: con la cabecera a todo el ancho, la retícula del mes queda baja (celdas de unos 46 px) y los chips de evento se recortan. Valorar plegar el panel lateral automáticamente por debajo de cierto ancho o alto.
- [Baja] Retirar de los siete recursos las claves de microetiqueta que han quedado sin uso (`Notes_Eyebrow`, `Files_Eyebrow`, `Sessions_Eyebrow`, `Calendar_PageEyebrow`, `Habits_Eyebrow`, `Reminders_Eyebrow`, `Statistics_Eyebrow`, `Notifications_Eyebrow`, `Skills_Eyebrow`, `Trash_Eyebrow`, `Settings_Nav_Eyebrow`, `Dashboard_Eyebrow`, `Kanban_TaskMgmt_Eyebrow`).
- [Media] Kanban: «Añadir tarjeta» está anclado al pie de la columna, lejos de las tarjetas cuando hay pocas.
- [Media] Kanban › lista: las cabeceras ordenables (Título, Columna, Prioridad, Fecha) se dibujan como cajas con borde y texto tenue que parecen botones deshabilitados, y sus bordes no se alinean con las columnas de la tabla.
- [Media] Calendario › semana y día: la retícula abre en las 00:00; convendría desplazarla a la hora actual o al inicio de la jornada.
- [Baja] Editor: el nombre de la nota aparece dos veces seguidas (titular de la cabecera y `# Bienvenida` en la primera línea del documento). Es fiel al Markdown, pero valorar atenuar o integrar el titular cuando coincide con el primer encabezado.
- [Media] Sesiones: la sesión «Predeterminada» indica «0 notas» mientras el grafo muestra «4 notas · 1 enlace»; comprobar si la diferencia (notas sin sesión) se explica en la interfaz.
- [Baja] Hábitos: la cabecera dice «Nuevo hábito» y el estado vacío «Crear hábito»; unificar el verbo.
- [Baja] Calendario: el día actual es un círculo en la retícula del mes y un cuadrado en el minicalendario.
- [Baja] Kanban a 980 px: la barra de desplazamiento de la primera columna roza el borde de las tarjetas.
- [Alta] Pantallas no capturadas todavía (ver inventario): editor con nota abierta y sus paneles (propiedades, adjuntos, esquema, enlaces), vista simplificada de Notas, vistas de árbol, previsualización de archivos, Kanban en lista, calendario en semana/día/agenda, Hábitos y Papelera con datos, subsecciones de Ajustes, captura rápida y configuración inicial. Requieren ampliar `UiAuditCaptureTests` con datos y navegación a esos estados.
- [Media] Verificación manual en escritorio real: lector de pantalla (Orca/Narrador) sobre las cabeceras nuevas y ventanas nativas del sistema. Las capturas Skia no las validan.

## En duda

Sin decisiones abiertas. Las cinco planteadas el 25 de noviembre de 2026 las resolvió el usuario y están aplicadas (ver «Hecho»).

## Hecho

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
