# Inventario y punto de partida de la interfaz mejorada (fase 0)

Levantado el 30-12-2026 sobre `beta-v3.0` (`bcbb593`), antes de cambiar nada de la interfaz. Es la lista contra
la que se comprueba en las fases siguientes que no se pierde ninguna función, y la referencia «antes» de
capturas, medidas y pruebas.

## 1. Resultado de partida

| Comprobación | Resultado |
| --- | --- |
| `dotnet build src/enki` | 0 avisos, 0 errores |
| `dotnet test tests/enki.Tests` | 3555 superadas, 0 fallidas |
| `dotnet test tests/enki.UITests` | 566 superadas, 1 fallida (de 567) |

La que falla es `AssistantViewUiTests.Section_EmptyChat_CentersTheComposer_AndDocksItOnceTheChatHasMessages`
(`AssistantViewUiTests.cs:414`): espera que el cuadro de composición quede centrado con un margen de 1 px y mide
15,5. Falla siempre en esta máquina, también con un perfil aislado, y no la ha introducido esta fase. Queda para
la fase 7a.

## 2. Capturas «antes»

En `capturas/antes/`, en WebP sin pérdida (mismos píxeles que el PNG original, unos 23 MB en total).

| Carpeta | Configuraciones | Imágenes |
| --- | --- | --- |
| `es-ES/` | claro y oscuro, a 980 × 620 y 1320 × 820 | 284 |
| `de-DE/` | claro y oscuro, a 980 × 620 | 142 |
| `fr-FR/` | claro y oscuro, a 980 × 620 | 142 |
| `asistente/` | vistas del asistente con un proveedor simulado, con sus propios tamaños y casi siempre en inglés | 39 |

El nombre de cada fichero es `tema-ancho x alto-pantalla`. Los datos son de prueba y el perfil está aislado.

### Volver a generarlas

Desde `enki/`:

```bash
ENKI_UI_AUDIT=/tmp/enki-capturas/es-ES ENKI_GRAPH_PREVIEW=/tmp/enki-grafo \
  dotnet test tests/enki.UITests/enki.UITests.csproj --filter "FullyQualifiedName~UiAuditCaptureTests"
```

| Variable | Efecto |
| --- | --- |
| `ENKI_UI_AUDIT_LANG=de-DE` | Idioma de la captura (`es-ES` si no está) |
| `ENKI_UI_AUDIT_ONLY=dark-980x620` | Una sola configuración |
| `ENKI_UI_AUDIT_PASS=sections\|states\|frame` | Una sola parte |
| `ENKI_UI_AUDIT_SHAPE=Rounded` | Forma redondeada |

La batería entera en un solo proceso es lenta. Con `ONLY` y un proceso por configuración e idioma (8 en
paralelo, compilando antes y usando `--no-build`) tarda unos 80 segundos.

Las del asistente salen de `AssistantViewUiTests` con `ENKI_GRAPH_PREVIEW=<carpeta>`. Las que esa prueba hace de
Ajustes se han descartado porque salen sin fondo de ventana; la referencia de Ajustes son los ficheros
`settings-*` de las otras carpetas.

### Lo que no está capturado

- Alto contraste y forma redondeada.
- Listas con 500 elementos y textos de 300 caracteres.
- Inicio con los 30 widgets activados.
- Todo lo que depende de Polar: sin servidor configurado, Cuenta Polar muestra «Polar no configurado».
- Diálogos del sistema (abrir y guardar archivos), bandeja del sistema y avisos del escritorio.
- Los diálogos, menús y estados de los apéndices A a C que no tengan fichero propio en `capturas/antes/`. Las
  fases 4 a 7 deben capturar los suyos antes de cambiarlos.

## 3. Medidas

Obtenidas con `UiMetricsTests` (`ENKI_UI_METRICS=<carpeta>` y `ENKI_GRAPH_PREVIEW`).

### Alto fijo sobre el contenido

Píxeles desde el borde superior de la ventana hasta donde empieza la zona de contenido, bajo título, filtros y
buscador. La franja superior ocupa 44. El criterio global pide que el contenido empiece por encima de 144.

| Pantalla | 980 × 620 | 1320 × 820 |
| --- | --- | --- |
| Notas (navegador) | 344 | 306 |
| Sesiones | 220 | 182 |
| Kanban | 238 | 238 |
| Papelera (vacía, ver nota) | 242 | 342 |
| Recordatorios | 376 | 292 |
| Notificaciones | 330 | 292 |
| Calendario | 226 | 180 |
| Archivos | 274 | 236 |
| Habilidades | 366 | 313 |
| Hábitos | 184 | 184 |
| Etiquetas | 234 | 234 |
| Editor (texto de la nota) | 282 | 282 |

Nota sobre Papelera: vacía, lo medido es el borde de su tarjeta centrada en vertical, por eso es mayor en la
ventana grande. No sirve para comparar; la fase 6e debe medirla con elementos.

En Inicio, Estadísticas y Asistente la cabecera se desplaza con el contenido. El título queda entre 94 y 136
(181 en el Asistente). Hoy ninguna pantalla con cabecera fija cumple el criterio.

### Barra lateral

Con todas las secciones visibles, la lista mide 480 px.

| Alto de ventana | Alto disponible | Queda oculto |
| --- | --- | --- |
| 620 | 278 | 202 |
| 720 | 378 | 102 |
| 820 | 478 | 2 |

### Editor

| | 980 × 620 | 1320 × 820 |
| --- | --- | --- |
| Cabecera de la nota | 37 | 37 |
| Barra de formato | 2 filas (68) | 2 filas (68) |
| Barra de formato con el panel del asistente abierto | 5 filas | — |
| Ancho del texto sin panel lateral | 636 (por defecto) | 760 |
| Ancho del texto con panel lateral | 275 (abierto a mano) | 615 (por defecto) |

Con el editor por debajo de 1000 px se ocultan la caja de etiquetas y el rótulo de guardado y el panel lateral
empieza plegado (`EditorView.ApplyResponsiveLayout`). Con el asistente abierto a 980, el título de la nota se
corta a dos letras.

### Rendimiento del editor: benchmark

`dotnet run -c Release --project scripts/editor-benchmark`, .NET 8.0.34, 12 procesadores, 5 repeticiones, pico
de memoria de 227 MiB. Mide el ViewModel y el analizador, no el dibujo. Valores en ms: mediana / máximo.

| Nota | Apertura | Analizador | Sin cambios | Guardado |
| --- | --- | --- | --- | --- |
| 4 KiB (4332 B) | 2,36 / 6,35 | 0,17 / 0,20 | 0,00 / 0,01 | 1,73 / 4,84 |
| 131 KiB (134110 B) | 33,14 / 43,04 | 6,04 / 11,40 | 0,02 / 0,02 | 42,50 / 46,23 |
| 1 MiB (1071541 B) | 344,06 / 397,99 | 43,77 / 55,21 | 0,08 / 0,18 | 214,28 / 220,06 |

### Rendimiento del editor: dibujo

Nota de 128 KiB, ventana sin pantalla con Skia por software. Valores en ms: mediana (percentil 95). El pintado
es de la ventana completa por software, así que solo se compara con la misma prueba en la misma máquina y sin
otra carga.

| Ventana | Disposición al desplazar | Disposición al escribir | Pintado completo |
| --- | --- | --- | --- |
| 980 × 620 | 3 (11-13) | 1 (1,5) | 250-263 (301-311) |
| 1320 × 820 | 4 (19) | 1 (1,5) | 346-351 (364-373) |

## 4. Las ocho hipótesis del §2 de la especificación

| Nº | Hipótesis | Veredicto | Lo que se ve |
| --- | --- | --- | --- |
| 1 | Mayúsculas espaciadas y en negrita en todas partes | Confirmada | Navegación, botones, secciones y títulos |
| 2 | Antetítulo, titular de 34 y explicación en cada sección | Confirmada | Se repite en las cabeceras de sección |
| 3 | Caja dentro de caja | Confirmada | Ajustes, Inicio y la rejilla de tarjetas de Estadísticas |
| 4 | Cabeceras de dos filas de controles | Confirmada | Notas, Archivos y Habilidades se parten en dos filas a 980 |
| 5 | La barra lateral se desplaza a 820 px | Confirmada por poco | Solo 2 px a 820 con todas las secciones; 202 px a 620 |
| 6 | Superficies oscuras de tonos casi iguales | Confirmada | En el tema oscuro predeterminado, contraste de 1,01 a 1,09 frente al fondo (`styles/Colors.axaml`). En el claro, de 1,04 a 1,14 |
| 7 | Barra de formato en varias filas a 980 | Confirmada | 2 filas; 5 con el panel del asistente |
| 8 | Botones de Recordatorios en tres filas a 980 | Confirmada | En `es-ES` y `de-DE`; en `fr-FR`, dos |

En la hipótesis 6 solo se ha calculado el tema predeterminado; los demás temas oscuros se han dado por vistos en
la especificación y no se han medido.

## 5. Otras cosas vistas, anotadas para fases posteriores

No se ha corregido nada.

- Textos cortados a 980 en `es-ES`: subtítulo de Papelera, descripciones de los accesos rápidos de Inicio,
  columna «EN PROGRE…» de Kanban y la ayuda de Sesiones.
- En `de-DE` y `fr-FR` se cortan además títulos y descripciones de los accesos rápidos («Benachrichtig…»), y en
  francés el subtítulo de Papelera.
- 124 textos de `Strings.es-ES.resx` están guardados en mayúsculas («ELIMINAR NOTA»): pasarlos a frase afecta
  también a la predeterminada.
- `MainWindowViewModel.Composition.cs:119` crea `AiChatService` sin carpeta de datos. Cualquier prueba que
  construya `MainWindow` **lee** la configuración real del asistente del usuario (`~/.config/Enki/ai/`). Las
  capturas y medidas de esta fase aíslan el perfil con `IsolatedUserProfile`; otras pruebas de interfaz no.

## 6. Pantallas

### Marco de la ventana

Franja superior (búsqueda global, avisos, recordatorios, captura rápida, panel del asistente y botones de
ventana), barra lateral (248 px, o 76 plegada), selector de almacén, panel del asistente, ventana de captura
rápida, menú de la bandeja (captura rápida, abrir Enki, salir), ventana de error de arranque (construida en
código, `App.BuildStartupErrorWindow`), elección de idioma y creación o apertura del almacén.

### Secciones

La barra lateral ofrece, arriba: Inicio, Calendario, Kanban, Notas, Archivos, Sesiones, Papelera, Hábitos,
Habilidades, Asistente y Etiquetas; abajo: Recordatorios, Notificaciones, Estadísticas (tres como máximo) y
Ajustes. Admite orden, visibilidad, nombres propios (16 caracteres), perfiles de módulos (`NotesOnly`,
`Planner`, `Everything`) y logotipo propio. Los rótulos de grupo `Nav_Group_*` ya existen.

| Pantalla | Modos y vistas |
| --- | --- |
| Inicio | Disposición propia del usuario, ajustada al contenido o con desplazamiento |
| Notas | Navegador completo o simplificado, pestañas, editor, fuente, lectura, zen, nota diaria, constancia, plantillas |
| Archivos | Rejilla o árbol, vista previa (imagen, PDF, código, audio y vídeo) |
| Habilidades | Rejilla o árbol, detalle, editor |
| Etiquetas | Lista con renombrar, fusionar y eliminar |
| Sesiones | Lista y grafo, sesiones protegidas |
| Calendario | Mes, semana, día y agenda; creación rápida; exportación |
| Kanban | Tableros, columnas, listas y tareas de Polar, archivadas |
| Recordatorios, Notificaciones, Hábitos, Estadísticas, Papelera | Una vista cada una |
| Asistente | Sección completa y panel lateral |
| Ajustes | 16 secciones, editor de temas y editor de la rejilla de Inicio |

Las 16 secciones de Ajustes: General, Apariencia, Navegación, Inicio, Notas y editor, Calendario, Kanban,
Notificaciones, Almacén y archivos, Copias de seguridad, Inteligencia artificial, Habilidades de IA, Cuenta
Polar, Atajos de teclado, Actualizaciones y diagnóstico, y Acerca de Enki.

### Widgets de Inicio (30)

Base (10): Accesos rápidos, Hoy, Almacén, Actividad, Sesiones, Tareas del tablero, Notas recientes, Hábitos,
Fijados y Redescubrir.

Opcionales (20, `views/dashboard/DashboardWidgets.axaml`): Creación rápida, Módulos, Esta semana, Próximamente,
Etiquetas, Composición del almacén, Alertas, Tareas de Polar, Notas conectadas, Notas huérfanas, Tableros,
Tareas completadas, Nota diaria, Escritura, Rachas, Semana de hábitos, Búsquedas guardadas, Vistas guardadas,
Notas olvidadas y Borradores.

El catálogo y la colocación están en `services/DashboardLayoutEngine.cs`.

## 7. Funciones que no se ven a simple vista

### Paleta de comandos

Una entrada «Ir a …» por sección visible y, según el contexto: abrir ajustes, recordatorios y notificaciones;
mostrar u ocultar la barra lateral; acercar, alejar y restablecer el zoom; nueva nota; buscar en todo; ir a la
nota; captura rápida; cambiar de almacén; guardar página web; elegir y crear tablero; nota diaria de hoy; nueva
nota desde plantilla; constancia de la nota diaria; importar notas; modo enfoque; guardar ahora; fuente
Markdown; vista de lectura; nuevo chat; abrir o cerrar el panel del asistente; preguntar sobre la nota; resumen
del día y de la semana; sugerir enlaces; exportar la conversación a una nota; nueva columna de Kanban; exportar
calendario, tablero y nota como PNG o PDF; alternar tema claro u oscuro; desactivar el tema personalizado; abrir
la carpeta del almacén; abrir Habilidades de la comunidad y sincronizar Polar.

### Atajos

Los reasignables están en `services/ShortcutCatalog.cs`: navegación (búsqueda, selector rápido, paleta, nota
nueva, captura, cada sección y Ajustes), zoom, pestañas y modo zen, nota diaria anterior y siguiente, guardado,
formato, búsqueda y reemplazo, operaciones de línea, recordatorio nuevo y vaciar la papelera.

Fijos: en Kanban, `N`, `C`, `Supr` y `Esc`; flechas para las páginas del PDF; `Esc` sale del modo zen; las
alternativas de zoom con el teclado numérico y `Ctrl` + rueda. Varias vistas declaran además sus propios
`KeyBinding` (nuevo chat, nueva habilidad y carpeta, cerrar y aplicar en diálogos, vista previa de archivos).

### Arrastre

- Calendario (`CalendarItemDragController`) y Kanban (`KanbanCardDragController`).
- Notas, Archivos y Habilidades: mover entre carpetas; Archivos acepta además ficheros de fuera.
- Ajustes: orden de la barra lateral y de las secciones de Inicio.
- Rejilla de Inicio (`DashboardGridEditor`): mover y redimensionar con el puntero.
- Anchura de los paneles laterales y redimensionado de la ventana.

### Avisos

Avisos dentro de la vista (apéndice C), paneles de notificaciones y recordatorios de la franja superior, aviso
de «recordatorio descartado» con deshacer y avisos del escritorio (`ToastService`, desde
`NotificationCenterViewModel`).

### Selectores del sistema

Importación y exportación de notas, archivos, habilidades, temas, ajustes, personalización, diagnóstico y
calendario; copias de seguridad; carpeta del almacén; imágenes del editor; logotipo e icono de la barra de
tareas; importadores de otras aplicaciones; códigos de recuperación y ruta de la herramienta del asistente.

## Cómo leer los apéndices

Se extraen automáticamente de `views/**/*.axaml`, con los textos de `Strings.es-ES.resx`. No incluyen lo que se
construye desde código (la ventana de error de arranque, la bandeja y los avisos del escritorio, descritos
arriba). Los 16 ficheros con `modal-card` del plan son los del apéndice A.

## Apéndice A. Las tarjetas modales

Cada línea: número de línea de la vista · título · botones.

### `ai/AssistantDialogs.axaml`

- 40 · Evaluación de modelos / Ejecuta dos tareas sintéticas (editar una nota y crear una tarjeta) con el proveedor y modelo seleccionados. Usa un almacén temporal. Puede consumir tokens de tu cuenta. Los resultados se guardan solo en este equipo, sin telemetría. Cerrar cancela la evaluación. Requiere un proveedor preparado con herramientas y un chat sin respuesta en curso. · CloseEvaluationCommand; Evaluar modelo; Borrar resultados locales
- 87 · Eliminar conversación / La conversación se eliminará del historial de Enki. No se puede deshacer. · Cancelar; Eliminar
- 112 · Revertir esta respuesta / Se deshará lo que el asistente cambió en esta respuesta. · Cancelar; Revertir
- 138 · Revisa lo que se va a enviar / Tu mensaje se enviará al proveedor elegido junto con el contenido de estas notas: · Cancelar; Enviar
- 183 · Añadir a la nota abierta / Esta respuesta se añadirá al final de: · Cancelar; Añadir
- 213 · {AgentEditorTitle} / Define qué hace este agente, cómo trabaja y qué devuelve. Se aplica a cada chat que empieces con él. · CancelAgentEditorCommand; #DialogsRoot.((vm:AssistantViewModel)DataContext).ApplyAgentTemplateCommand; #DialogsRoot.((vm:AssistantViewModel)DataContext).PickAgentIconCommand; Eliminar; Cancelar; Guardar; Guardar y empezar chat
- 374 · Eliminar agente / El agente desaparecerá de tu biblioteca. Los chats que ya empezaron con él conservan su especificación. · Cancelar; Eliminar

### `calendar/CalendarView.axaml`

- 1258 · Creación rápida / Nuevo evento · ToggleCalendarCommand; PreviousMonthCommand; NextMonthCommand; SelectCalendarDayCommand; Hoy; Más opciones; Cancelar; Crear
- 1490 · Hoy / {TodayPopoverHeaderLabel} · CloseTodayPopoverCommand; Ver en el calendario; Cerrar
- 1553 · Eliminar elemento / El elemento seleccionado se eliminará de forma permanente. · Cancelar; Eliminar

### `editor/EditorView.axaml`

- 1272 · ELIMINAR NOTA / ¿Eliminar esta nota? Pasará a la Papelera, donde podrás restaurarla. · Cancelar; Eliminar
- 1299 · Comparando con la versión actual / {History.SelectedVersion.CreatedLabel} · Cancelar; Restaurar esta versión; Cancelar; Restaurar
- 1380 · Cambio externo / {ExternalConflictMessage} · ToggleExternalDiffCommand; Cargar la de disco; Conservar la mía; Guardar la mía como copia
- 1449 · Nota borrada fuera de Enki / {ExternalDeletedMessage} · Descartar y cerrar; Guardar como nota nueva
- 1475 · (título calculado) · sin botones propios

### `files/FilesView.axaml`

- 31 · ELIMINAR ARCHIVO / El archivo se moverá a la papelera. Podrás restaurarlo desde la sección Papelera. · Cancelar; Eliminar
- 63 · Eliminar carpeta / La carpeta y todo lo que contiene se moverán a la carpeta .trash del almacén. · Cancelar; Eliminar

### `folders/FolderManagerView.axaml`

- 7 · {Title} / {RelativePath} · CloseCommand; RENOMBRAR; MOVER; COPIAR; ELIMINAR; ABRIR UBICACIÓN; Cancelar; ApplyCommand

### `habits/HabitsView.axaml`

- 146 · Hábito / Nuevo hábito · Cancelar; Guardar
- 217 · Archivar hábito / Esto oculta el hábito de la lista, pero conserva su historial. No se puede deshacer desde aquí. · Cancelar; Archivar

### `kanban/KanbanView.axaml`

- 1713 · {HeadingEyebrow} / {HeadingTitle} · Cancelar; TaskManagement.SaveListEditorCommand
- 1775 · ELIMINAR LISTA / ¿Eliminar esta lista? Se moverá a la papelera junto con sus tareas y subtareas. · Cancelar; Eliminar
- 1804 · {HeadingEyebrow} / {HeadingTitle} · ToggleCalendarCommand; PreviousMonthCommand; NextMonthCommand; DecrementDueHourCommand; IncrementDueHourCommand; DecrementDueMinuteCommand; IncrementDueMinuteCommand; Borrar; Hoy; AddSubtaskCommand; Cancelar; TaskManagement.SaveTaskEditorCommand
- 2021 · ELIMINAR TAREA / ¿Eliminar esta tarea? Se moverá a la papelera junto con sus subtareas. · Cancelar; Eliminar
- 2054 · {ListTitle} / BLOQUEADA · ToggleCompletedCommand; ToggleCommand; TaskManagement.DeleteTaskFromDetailCommand; Editar; Cerrar
- 2185 · {HeadingEyebrow} / {HeadingTitle} · ToggleStartCalendarCommand; PreviousMonthCommand; NextMonthCommand; Borrar; Hoy; ToggleCalendarCommand; PreviousMonthCommand; NextMonthCommand; DecrementDueHourCommand; IncrementDueHourCommand; DecrementDueMinuteCommand; IncrementDueMinuteCommand; DecrementDurationCommand; IncrementDurationCommand
- 2701 · {PriorityLabel} / {DueDateLabel} · Mover a otro tablero; OpenLinkedNoteCommand; OpenCommand; ToggleCommand; Eliminar; Archivar; Desarchivar; Cerrar; Editar
- 2916 · TABLERO LOCAL / Archivadas · CloseArchiveCommand; ClearArchiveSearchCommand; ToggleArchiveSortMenuCommand; Fecha de archivado; FECHA DE VENCIMIENTO; PRIORIDAD; Título; LIMPIAR; LIMPIAR; Cerrar
- 3120 · Archivar completadas / {ArchiveAllMessage} · Cancelar; Archivar
- 3147 · ELIMINAR TARJETA / ¿Eliminar esta tarjeta? Pasará a la Papelera, donde podrás restaurarla. · Cancelar; Eliminar
- 3178 · Tarjeta bloqueada / {PendingBlockedMoveMessage} · Cancelar; Completar igualmente
- 3201 · ELIMINAR COLUMNA / {PendingDeleteColumnMessage} · Cancelar; Eliminar
- 3232 · Nombre del tablero / {BoardError} · Cancelar; Guardar
- 3245 · ¿Eliminar este tablero? Solo se pueden eliminar tableros vacíos. / {BoardName} · Cancelar; Eliminar
- 3259 · Mover a otro tablero / {Name} · Cancelar; Mover a otro tablero
- 3286 · Tienes cambios sin guardar en la tarjeta que estás editando. · Cancelar; Descartar y cambiar; Guardar

### `notes/NotesView.axaml`

- 32 · ELIMINAR NOTA / ¿Eliminar esta nota? Pasará a la Papelera, donde podrás restaurarla. · Cancelar; Eliminar
- 65 · NUEVA NOTA DESDE PLANTILLA / Elige la plantilla de la que partir. Sus variables se resuelven al crear la nota. · DIARIA; #Root.((vm:NotesViewModel)DataContext).EditTemplateCommand; #Root.((vm:NotesViewModel)DataContext).RequestDeleteTemplateCommand; Nueva plantilla; Abrir carpeta; Cancelar; Añadir plantillas de proyecto y lectura
- 171 · ELIMINAR PLANTILLA / ¿Eliminar esta plantilla? Las notas ya creadas a partir de ella no se ven afectadas. · Cancelar; Eliminar

### `notifications/NotificationsView.axaml`

- 134 · {SeverityLabel} / {Title} · Cerrar
- 174 · ¿Borrar todas las notificaciones? / Se eliminarán todas las notificaciones. Esta acción no se puede deshacer. · Cancelar; Borrar todo

### `reminders/RemindersView.axaml`

- 248 · Recordatorio / Nuevo recordatorio · ToggleCalendarCommand; PreviousMonthCommand; NextMonthCommand; Hoy; Cancelar; Crear
- 441 · {StatusLabel} / {NotifyAtLabel} · DeleteFromDetailCommand; ToggleCompletedCommand; Cerrar
- 506 · Borrar todos los recordatorios / ¿Seguro que quieres borrar todos los recordatorios? Pasarán a la Papelera, donde podrás restaurarlos. · Cancelar; Borrar todo

### `sessions/SessionsView.axaml`

- 354 · Grafo global del almacén / Explorar · CloseGraphFilterCommand; IsolateGraphSessionCommand; Restablecer filtros
- 454 · Nueva sesión / Crear una sesión nueva · Cancelar; Crear
- 505 · Color de la sesión / {SessionPendingColor.Name} · Usar color automático; Cancelar; Guardar
- 553 · Códigos de recuperación / Guarda mis códigos de recuperación · Copiar; Descargar; Ya he guardado estos códigos
- 601 · Sesión protegida / {SessionPendingUnlock.Name} · ¿Olvidaste tu contraseña?; Cancelar; Desbloquear; Cancelar; Restablecer contraseña
- 680 · ¿Eliminar la sesión? / {PendingDeleteSessionMessage} · Cancelar; Eliminar

### `settings/SettingsView.axaml`

- 4642 · Quitar calendario externo / Se dejarán de mostrar sus eventos y se eliminarán el enlace privado y la caché local. · Cancelar; Quitar
- 4661 · Vista previa del perfil / Revisa el perfil antes de aplicarlo. Sustituirá tus preferencias de personalización y conservará los temas existentes. No modificará tus notas. Reinicia Enki después para completar la aplicación de todas las preferencias. Las fuentes que falten usarán la alternativa disponible en este equipo. · Cancelar; Aplicar perfil
- 4686 · Vista previa del widget / {Config.Title} · ShowPreviousDashboardWidgetPreviewCommand; ShowNextDashboardWidgetPreviewCommand; Cerrar; Añadir al inicio; Quitar del inicio
- 4799 · Paquete de diagnóstico / Esto es exactamente lo que se guardará. Revísalo antes de compartirlo; no contiene notas, rutas del almacén ni claves. · Cancelar; Guardar ZIP…
- 4839 · Restaurar copia de seguridad / Se cambiará el almacén activo por una copia restaurada en una carpeta nueva. El almacén actual no se modificará. ¿Quieres continuar? · Cancelar; Restaurar copia
- 4861 · ¿Restablecer ajustes? / Esto restablecerá todos los ajustes a sus valores predeterminados. No se eliminarán mis notas, tareas ni datos del almacén. · Cancelar; Restaurar ajustes
- 4885 · Antes de activar el asistente / Activa el asistente con el proveedor que elijas. Revisa cómo se comparten los datos y cómo se aplican los permisos del almacén. · Condiciones del proveedor; Cancelar; Entendido, activar
- 4934 · Borrar el historial del asistente / Se eliminarán de Enki todas las conversaciones del asistente. No se puede deshacer. · Cancelar; Borrar historial

### `skills/SkillEditorView.axaml`

- 45 · Se descartarán los cambios sin guardar de esta habilidad. Copia el borrador antes de continuar si quieres conservarlo. · Cancelar; Recargar desde disco

### `skills/SkillsView.axaml`

- 37 · Eliminar habilidad / Esta acción no se puede deshacer. · Cancelar; Eliminar
- 66 · Eliminar carpeta / Se eliminará la carpeta y todo lo que contiene. · Cancelar; Eliminar
- 94 · {Title} / {ErrorMessage} · Cancelar; #Root.((vm:SkillsViewModel)DataContext).ConfirmNamePromptCommand
- 122 · Instalar en el sistema / {Skill.Name} · #Root.((vm:SkillsViewModel)DataContext).OpenInstallLocationCommand; Desinstalar; #Root.((vm:SkillsViewModel)DataContext).InstallToTargetCommand; Cerrar; Instalar en los asistentes detectados
- 204 · Habilidades del sistema / Todo lo que los asistentes encuentran en sus carpetas de usuario. Importa cualquiera a la carpeta actual de tu biblioteca o desinstala las que instaló Enki. · #Root.((vm:SkillsViewModel)DataContext).RefreshSystemSkillsCommand; #Root.((vm:SkillsViewModel)DataContext).OpenTargetDirectoryCommand; #Root.((vm:SkillsViewModel)DataContext).OpenSystemSkillLocationCommand; #Root.((vm:SkillsViewModel)DataContext).UninstallSystemSkillCommand; Importar; Cerrar
- 287 · Conflicto de nombre / Ya existe una habilidad con este nombre. ¿Qué quieres hacer? · Cancelar; Renombrar; Sobrescribir

### `tags/TagManagerView.axaml`

- 112 · Renombrar / El nombre nuevo se aplicará en todos los módulos. · Cancelar; Renombrar
- 127 · Fusionar seleccionadas / Las etiquetas seleccionadas se sustituirán por el nombre de destino en todos los módulos. · Cancelar; Fusionar seleccionadas
- 142 · Eliminar / {PendingDeleteMessage} · Cancelar; Eliminar

### `trash/TrashView.axaml`

- 614 · {PendingEmptyTitle} / {PendingEmptyMessage} · Cancelar; Vaciar
- 640 · ¿Eliminar de forma permanente? / {PendingPermanentDeleteMessage} · Cancelar; Eliminar para siempre

## Apéndice B. Menús y emergentes

### `ai/AssistantAgentButton.axaml`

- 33 · emergente: Agentes · La especificación del agente guía toda la conversación y queda fijada con el primer mensaje. · Este chat ya ha empezado. Elegir un agente abre un chat nuevo con él. · Sin agente · Los agentes son especificaciones reutilizables para tareas concretas: actas, planificación semanal, revisión de estilo… Parte de una plantilla y adáptala. · Nuevo agente · Crear agente a partir de este chat

### `ai/AssistantAgentShelf.axaml`

- 45 · menú contextual: Nuevo chat con este agente · Editar agente · Duplicar · Eliminar

### `ai/AssistantComposerView.axaml`

- 341 · emergente: Información del chat · Procesado por el proveedor elegido. La IA puede equivocarse: revisa las respuestas y las acciones. · Enter para enviar · Mayús+Enter para nueva línea
- 361 · emergente: Notas · Archivos · Buscar notas… · Sin resultados · Solo se pueden adjuntar archivos de texto de hasta 1 MB. Imágenes, PDF y multimedia aparecen, pero no se pueden enviar como texto.
- 412 · emergente: Empezar desde una habilidad · La habilidad guía toda la conversación, por eso se elige antes del primer mensaje. · Todavía no hay habilidades en este almacén. Crea una en la sección Habilidades.

### `ai/AssistantHistoryList.axaml`

- 84 · menú contextual: Renombrar conversación · Asociar a este almacén · Eliminar

### `ai/AssistantModelControls.axaml`

- 33 · emergente: CAPACIDAD · Ligera · Media · Alta · Más capacidad dedica más razonamiento y puede tardar y consumir más cuota. Se aplica a la siguiente respuesta. · Este proveedor o modelo utiliza su razonamiento predeterminado.

### `ai/AssistantPersonaButton.axaml`

- 35 · emergente: Personalidad · El asistente combina tu contexto general con el de la sesión y el de este chat. Si chocan, manda el más concreto. Los cambios se aplican desde el siguiente mensaje. · Editar nombre y contexto general · De qué trata esta sesión, su objetivo, su vocabulario… · Se aplica a todos los chats de esta sesión. · La sesión ya no está en el almacén abierto, así que su contexto no se puede editar. · Contexto de este chat · Qué buscas en esta conversación, tono, formato… · Solo para esta conversación. Se guarda con ella. · Descartar · Guardar

### `ai/AssistantScopeButton.axaml`

- 38 · emergente: Espacio del asistente · Elige dónde puede trabajar esta conversación. · El espacio se fija tras el primer mensaje. Abre otro chat para cambiarlo. · Búsqueda y consulta de documentos · Revocar impide lecturas posteriores. No borra lo que ya se envió al proveedor. · Revocar permiso · Permitir en este chat · Las sesiones protegidas solo son accesibles desde su propio chat mientras están desbloqueadas.

### `calendar/CalendarView.axaml`

- 268 · menú contextual: Editar · Eliminar
- 283 · emergente: (contenido generado por datos)
- 328 · menú contextual: Editar · Eliminar
- 343 · emergente: (contenido generado por datos)
- 396 · menú contextual: Editar · Eliminar
- 422 · emergente: (contenido generado por datos)
- 502 · menú de botón «Exportar…»: Exportar como PNG… · Exportar como PDF… · Calendario (ICS)
- 692 · emergente: Color en el calendario · Color hexadecimal · Guardar · Automático · Solo cambia cómo se ve en el calendario.
- 1005 · menú contextual: Crear tarjeta Kanban aquí · Crear tarea Polar aquí · Crear recordatorio aquí
- 1048 · emergente: (contenido generado por datos)
- 1129 · menú contextual: Crear tarjeta Kanban aquí · Crear tarea Polar aquí · Crear recordatorio aquí
- 1344 · emergente: Añadir hora · Duración · min · Hoy

### `dashboard/DashboardView.axaml`

- 746 · emergente: Filtros de la nota al azar · Incluir las sesiones desbloqueadas · Solo con la etiqueta · p. ej. ideas · Antigüedad mínima · Las sesiones bloqueadas nunca se incluyen. La nota del día cambia una vez al día o al pulsar «Otra». · Quitar filtros

### `editor/EditorView.axaml`

- 159 · emergente: Tareas vinculadas
- 215 · emergente: PROPIEDADES · Clave · Valor · Guardar propiedad
- 337 · menú de botón «Exportar…»: Exportar como PDF… · Exportar como HTML… · Exportar como PNG…
- 398 · menú de botón «Herramientas de texto»: Subrayado · MAYÚSCULAS · minúsculas · Iniciales en mayúscula · Quitar formato en línea · Alinear a la izquierda · Centrar texto · Alinear a la derecha · Justificar texto
- 545 · emergente: Propiedades de imagen · Coloca el cursor en una imagen o en su sintaxis Markdown. · Texto alternativo · El nombre del wikilink se conserva; puedes cambiar su tamaño. · Ancho (px) · Alto (px) · Ancho 0: tamaño original. Alto 0: conservar proporción. · Aplicar a la imagen · Restablecer tamaño original
- 619 · emergente: Herramientas de tabla · Filas de datos · Columnas · Insertar tabla · Convertir selección tabulada · Coloca el cursor en una tabla para modificar sus filas y columnas. · Filas · Añadir encima · Añadir debajo · Subir fila · Bajar fila · Eliminar fila · Añadir a la izquierda · Añadir a la derecha · Mover columna a la izquierda · Mover columna a la derecha · Eliminar columna · Alineación de la columna · Izquierda · Centro · Derecha · Ordenar el Markdown de la tabla
- 1170 · emergente: Comando…
- 1222 · emergente: Buscar notas… · Sin resultados

### `files/FilePreviewView.axaml`

- 194 · menú de botón «Más acciones»: Mostrar en el explorador de archivos · Copiar ruta · Eliminar

### `files/FilesBrowserView.axaml`

- 39 · menú contextual: GESTIONAR CARPETA · Copiar · Cortar · Pegar · Renombrar · Crear subcarpeta · Importar aquí… · Mostrar en el explorador de archivos · Copiar ruta · Eliminar
- 148 · menú contextual: NUEVA CARPETA · GESTIONAR CARPETA · Copiar · Cortar · Pegar · Abrir · Renombrar · Importar aquí… · Mostrar en el explorador de archivos · Copiar ruta · Eliminar
- 231 · menú contextual: Copiar · Cortar · Pegar · Abrir con visor del sistema · Renombrar · Mostrar en el explorador de archivos · Copiar ruta · Eliminar
- 492 · menú contextual: Pegar · Importar · Nueva carpeta

### `files/FilesTreeView.axaml`

- 49 · menú contextual: GESTIONAR CARPETA · Copiar · Cortar · Pegar · Abrir con visor del sistema · Crear subcarpeta · Importar aquí… · Renombrar · Mostrar en el explorador de archivos · Copiar ruta · Eliminar
- 240 · emergente: Selector de sesión
- 428 · menú contextual: Nueva carpeta · Importar · Pegar · Mostrar en el explorador de archivos · Copiar ruta · Contraer todas las carpetas
- 512 · menú contextual: GESTIONAR CARPETA · Copiar · Cortar · Pegar

### `kanban/KanbanView.axaml`

- 98 · menú contextual: Mover a otro tablero · Editar · Archivar · Eliminar
- 377 · menú contextual: Editar · Eliminar
- 422 · menú contextual: Editar · Eliminar
- 597 · menú contextual: Mover a otro tablero · Desarchivar · Editar · Eliminar
- 681 · menú contextual: Mover a otro tablero · Editar · Archivar · Eliminar
- 958 · menú de botón «Exportar…»: Exportar como PNG… · Exportar como PDF…
- 983 · emergente: Tableros · Buscar tableros… · Predeterminado · Renombrar · Usar como predeterminado · Fijar · Quitar de fijados · Eliminar · Sin resultados · Nuevo tablero
- 1026 · menú de botón «Gestionar tableros»: Renombrar · Usar como predeterminado · Fijar · Quitar de fijados · Eliminar
- 1197 · emergente: ORDEN · MANUAL · PRIORIDAD · FECHA DE VENCIMIENTO · CREACIÓN
- 1859 · emergente: LU · MA · MI · JU · VI · SA · DO · Añadir hora · Borrar · Hoy
- 2271 · emergente: LU · MA · MI · JU · VI · SA · DO · Borrar · Hoy
- 2335 · emergente: LU · MA · MI · JU · VI · SA · DO · Añadir hora · Duración (bloque de tiempo) · MIN · Borrar · Hoy
- 2643 · emergente: Buscar notas… · Sin resultados
- 2963 · emergente: ORDEN · Fecha de archivado · FECHA DE VENCIMIENTO · PRIORIDAD · Título

### `notes/FullNotesView.axaml`

- 39 · menú contextual: GESTIONAR CARPETA · Copiar · Cortar · Pegar · Renombrar · Crear subcarpeta · Eliminar
- 123 · menú contextual: GESTIONAR CARPETA · Copiar · Cortar · NUEVA CARPETA · Pegar
- 212 · emergente: (contenido generado por datos)
- 409 · menú contextual: Pegar · Nueva nota · Nueva nota desde plantilla · Nueva carpeta
- 453 · menú contextual: Copiar · Cortar · Pegar · Renombrar · Fijar · Quitar de fijados · Mostrar en el explorador de archivos · Exportar como HTML… · Exportar como PNG… · Exportar como PDF… · Eliminar

### `notes/SimpleNotesView.axaml`

- 42 · menú contextual: GESTIONAR CARPETA · Copiar · Cortar · Pegar · Nueva nota aquí · Crear subcarpeta · Fijar · Quitar de fijados · Renombrar · Eliminar
- 223 · emergente: Cambiar de sesión
- 392 · emergente: (contenido generado por datos)
- 416 · menú contextual: Nueva nota en la raíz de la sesión · Nueva nota desde plantilla · Nueva carpeta en la raíz de la sesión · Nota diaria · Pegar · Contraer todas las carpetas
- 489 · menú contextual: Copiar · Cortar · Pegar

### `reminders/RemindersView.axaml`

- 294 · emergente: Hoy

### `shell/MainWindow.axaml`

- 173 · emergente: Buscar en todo… · Notas · Tarjetas · Tareas · Recordatorios · Estado · Todas · Pendientes · Completadas · Vence · Cualquier fecha · Vencidas · Hoy · Próximos 7 días · Sin fecha · Las notas no tienen estado ni vencimiento, así que estos filtros las dejan fuera. · Quitar filtros · Guardar búsqueda · Nombre de la búsqueda · Cancelar · Guardar · Buscar notas, tareas, archivos y más… · Búsquedas guardadas · Buscando… · Sin resultados
- 395 · emergente: Ir a la nota… · Escribir para saltar a una nota…
- 453 · emergente: Escribir un comando… · Sin comandos coincidentes
- 505 · emergente: Guardar página web · Pegar un enlace · Descargando la página… · No se ejecuta nada de la página ni se descarga ningún recurso remoto. · Cancelar · Guardar en Inbox
- 563 · emergente: NOTIFICACIONES · Marcar todo como leído · Sin notificaciones · Abrir · Aplazar hasta · Esta tarde · Mañana
- 679 · emergente: RECORDATORIOS · Recordatorio descartado · Deshacer · Sin recordatorios · Aplazar hasta · Esta tarde · Mañana · Aplazar · Cancelar aplazamiento
- 826 · emergente: Captura rápida · Apúntalo ahora; organízalo después. · Escribe una idea… · Guardar · Ctrl+Enter

### `shell/ShellView.axaml`

- 150 · emergente: Almacenes recientes · Abierto · Quitar un almacén de esta lista no toca ninguno de sus archivos. · Abrir otra carpeta…

### `skills/SkillsBrowserView.axaml`

- 54 · menú contextual: Nueva subcarpeta · Renombrar carpeta · Eliminar

### `skills/SkillsTreeView.axaml`

- 46 · menú contextual: Nueva subcarpeta · Renombrar carpeta · Editar · Eliminar

## Apéndice C. Estados condicionales

Vacío, carga, error, bloqueo y avisos que la vista muestra según su estado. Sin texto significa que solo cambia un elemento gráfico o que el texto viene del ViewModel.

### `ai/AssistantAgentButton.axaml`

- 87 · `HasNoAgents`: Los agentes son especificaciones reutilizables para tareas concretas: actas, planificación semanal, revisión de estilo… Parte de una plantilla y adáptala.

### `ai/AssistantAgentShelf.axaml`

- 103 · `HasNoAgents`: Nuevo agente · Especificaciones para tareas recurrentes.

### `ai/AssistantComposerView.axaml`

- 209 · `HasScopeWarning`
- 267 · `!AttachmentImageNoticeIsWarning`
- 269 · `AttachmentImageNoticeIsWarning`

### `ai/AssistantDialogs.axaml`

- 345 · `AgentEditorError`

### `ai/AssistantHistoryList.axaml`

- 172 · `HasNoSearchMatches`: Ninguna conversación coincide con la búsqueda. · Limpiar búsqueda

### `ai/AssistantModelControls.axaml`

- 54 · `ShowEffortUnavailable`: Este proveedor o modelo utiliza su razonamiento predeterminado.

### `ai/AssistantPersonaButton.axaml`

- 96 · `HasPersonaError`

### `ai/AssistantTranscriptView.axaml`

- 272 · `IsFailed`
- 288 · `HasError`
- 509 · `HasError`: Copiar orden · Abrir ajustes
- 525 · `ErrorShowsLoginHelp`: Copiar orden
- 532 · `ErrorShowsSettings`: Abrir ajustes

### `ai/AssistantWelcomeView.axaml`

- 373 · `HasNoAgents`: Crea tu primer agente · Los agentes son especificaciones reutilizables para tareas concretas: actas, planificación semanal, revisión de estilo… Parte de una plantilla y adáptala.

### `calendar/CalendarView.axaml`

- 76 · `ShowWarning`
- 1219 · `!IsAgendaEmpty`
- 1238 · `IsAgendaEmpty`: No hay eventos programados · Crear elemento
- 1519 · `HasNoTodayItems`: No hay nada programado para hoy.

### `common/TagFilterView.axaml`

- 16 · `IsEmpty`: Sin etiquetas
- 18 · `!IsEmpty`

### `dashboard/DashboardView.axaml`

- 310 · `HasNoActivity`: Sin actividad reciente
- 345 · `IsGraphLoading`: Cargando…
- 504 · `HasInProgressTasks`
- 508 · `!HasInProgressTasks`: Nada en progreso
- 788 · `IsRediscoverLoading`: Buscando notas…
- 794 · `!IsRediscoverLoading`: Un día como hoy · Ninguna nota se creó ni se editó un día como hoy en años anteriores.
- 814 · `ShowOnThisDayEmpty`: Ninguna nota se creó ni se editó un día como hoy en años anteriores.
- 818 · `!IsRediscoverLoading`
- 821 · `!IsRediscoverLoading`: Nota al azar · Otra · Ninguna nota cumple los filtros.
- 843 · `ShowRandomNoteEmpty`: Ninguna nota cumple los filtros. · Quitar filtros

### `dashboard/DashboardWidgets.axaml`

- 250 · `IsDiskWidgetsLoading`: Cargando…
- 395 · `ShowPolarEmpty`: No hay tareas de Polar pendientes.
- 426 · `IsGraphLoading`: Cargando…
- 430 · `ShowGraphHubsEmpty`: Aún no hay notas enlazadas.
- 455 · `ShowGraphOrphansEmpty`: Todas las notas tienen al menos un enlace.
- 595 · `!IsDiskWidgetsLoading`

### `editor/EditorView.axaml`

- 239 · `HasPropertyError`
- 251 · `ShowExternalConflictBadge`: Conflicto
- 273 · `HasSaveError`
- 986 · `Backlinks.IsEmpty`: No hay enlaces entrantes
- 1154 · `History.IsEmpty`: Todavía no hay versiones. Enki guarda una copia cada pocos minutos mientras editas, así que siempre tendrás algo a lo que volver.

### `editor/NoteAttachmentsView.axaml`

- 70 · `AttachmentPreview.PdfDocument.IsLoading`: Cargando documento…

### `files/FilePreviewView.axaml`

- 238 · `ActivePreview.IsCodeTruncated`: Este archivo es demasiado largo para mostrarlo entero: la vista previa solo enseña el principio.
- 262 · `ActivePreview.IsImageLoading`
- 328 · `IsLoading`: Renderizando PDF…

### `files/FilesBrowserView.axaml`

- 511 · `!IsSelectedSessionLocked`: Buscando en
- 558 · `ShowEmptyState`: No hay archivos aquí · Importa un archivo o arrástralo aquí para empezar. · Importar
- 583 · `ShowFolderEmptyState`: Esta carpeta está vacía · Arrastra archivos aquí o impórtalos para añadirlos a esta carpeta. · Importar
- 600 · `ShowSearchEmptyState`: Sin resultados
- 613 · `IsSelectedSessionLocked`: Esta sesión está protegida y bloqueada. Desbloquéala desde Sesiones para ver sus archivos.

### `files/FilesTreeView.axaml`

- 467 · `ShowTreeEmptyState`: Todavía no hay archivos ni carpetas. Importa un archivo o crea una carpeta para empezar.
- 474 · `IsSelectedSessionLocked`: Esta sesión está protegida y bloqueada. Desbloquéala desde Sesiones para ver sus archivos.
- 541 · `ShowTreeSearchEmptyState`: Ningún archivo coincide con esa búsqueda.

### `habits/HabitsView.axaml`

- 68 · `IsEmpty`: Todavía no hay hábitos · Nuevo hábito

### `kanban/KanbanView.axaml`

- 313 · `IsEmpty`: Aún no hay tarjetas
- 315 · `HasNoMatches`: Sin coincidencias aquí
- 1273 · `IsBoardEmpty`: Este tablero todavía no tiene tarjetas. Crea la primera para empezar. · Crear la primera tarjeta · N nueva tarjeta · C nueva columna · Ctrl+F buscar
- 1283 · `HasNoFilterMatches`: Ninguna tarjeta coincide con los filtros activos. · LIMPIAR
- 1520 · `SyncError`
- 1531 · `HasNoTagMatches`: Ninguna tarea coincide con las etiquetas seleccionadas. · LIMPIAR
- 1547 · `IsListsEmpty`: Aún no hay listas · Crea una lista para empezar · Nueva lista
- 1673 · `IsTasksEmpty`: No hay tareas en esta lista · Nueva tarea
- 1702 · `IsHomeEmpty`: No hay tareas pendientes
- 2566 · `HasNewLinkError`
- 3061 · `ArchiveTagFilter.IsEmpty`: ETIQUETAS
- 3086 · `IsArchiveEmpty`: Todavía no hay nada archivado. Con el clic derecho sobre una tarjeta de la columna de completadas se archiva: sale del tablero pero sigue en el calendario.
- 3090 · `HasNoArchiveMatches`: Ninguna tarea archivada coincide con los filtros. · LIMPIAR

### `notes/FullNotesView.axaml`

- 334 · `HasQueryError`
- 550 · `ShowEmptyState`: Aún no hay notas · Crear nota
- 563 · `IsSelectedSessionLocked`: Esta sesión está protegida y bloqueada. Desbloquéala desde Sesiones para ver sus notas.

### `notes/NotesView.axaml`

- 154 · `HasMissingSuggestedTemplates`: Añadir plantillas de proyecto y lectura

### `notes/SimpleNotesView.axaml`

- 295 · `IsSelectedSessionLocked`: Esta sesión está protegida y bloqueada. Desbloquéala desde Sesiones para ver sus notas.
- 516 · `ShowSimpleSearchEmptyState`: Ninguna nota coincide con la búsqueda.

### `notifications/NotificationsView.axaml`

- 73 · `IsEmpty`: No hay notificaciones
- 79 · `HasNoResults`: No hay coincidencias · Prueba otra búsqueda o restablece los filtros. · Restablecer filtros

### `reminders/RemindersView.axaml`

- 110 · `SyncErrorLabel`
- 158 · `IsEmpty`: No hay recordatorios · Nuevo recordatorio
- 170 · `HasNoResults`: No hay coincidencias · Prueba otra búsqueda o restablece los filtros. · Restablecer filtros

### `sessions/SessionsView.axaml`

- 25 · `IsEmpty`: Sesiones · Organizar mis notas y enlaces en sesiones enfocadas. · Crear sesión
- 38 · `!IsEmpty`: Conocimiento · Sesiones · Nueva sesión
- 128 · `ShowLockedIndicator`
- 339 · `IsGraphEmpty`: Restablecer filtros
- 615 · `UnlockError`

### `settings/SettingsView.axaml`

- 143 · `IsSearching`
- 202 · `IsSearching`: Navegación
- 456 · `IsSearching`: Almacén y archivos
- 599 · `IsSearching`: Copias de seguridad
- 709 · `IsSearching`: Kanban
- 820 · `IsSearching`: Actualizaciones y diagnóstico
- 927 · `HasError`
- 932 · `HasLockedSessions`
- 1087 · `IsSearching`: General
- 1255 · `IsSearching`: Apariencia
- 1854 · `IsSearching`: Notas y editor
- 2048 · `HasSnippetError`
- 2313 · `IsSearching`: Notificaciones
- 2592 · `IsSearching`: Calendario
- 2607 · `IsExternalCalendarBusy`: Actualizando calendario…
- 2707 · `HasNoHolidayCountryMatches`: Ningún país coincide con la búsqueda.
- 2897 · `IsSearching`: Cuenta Polar
- 2968 · `PolarLinkError`
- 3015 · `SyncErrorLabel`
- 3052 · `IsSearching`: Habilidades de IA
- 3145 · `IsSearching`: Inteligencia artificial
- 3205 · `!AiPersonaStatusIsError`
- 3207 · `AiPersonaStatusIsError`
- 3288 · `AiApiKeyError`
- 3588 · `AiWebSearchKeyError`
- 3647 · `IsAiSemanticIndexing`
- 3718 · `IsSearching`: Atajos de teclado
- 3794 · `ConflictMessage`: Cancelar · Usar de todas formas
- 3873 · `IsSearching`: Acerca de Enki
- 4040 · `IsSearching`: Inicio

### `settings/ThemeEditorView.axaml`

- 44 · `HasLowContrastWarning`: El contraste entre el texto y el fondo es muy bajo: este tema puede resultar difícil de leer.

### `shell/LanguageSetupView.axaml`

- 49 · `ErrorMessage`

### `shell/MainWindow.axaml`

- 283 · `GlobalSearch.HasSaveError`
- 352 · `GlobalSearch.IsSearching`: Buscando…
- 357 · `GlobalSearch.ShowNoResults`: Sin resultados
- 466 · `CommandPalette.ShowNoResults`: Sin comandos coincidentes
- 524 · `WebClip.ErrorMessage`
- 527 · `WebClip.IsBusy`: Descargando la página…
- 874 · `ErrorMessage`

### `shell/QuickCaptureWindow.axaml`

- 49 · `ErrorMessage`

### `shell/VaultSetupView.axaml`

- 69 · `ErrorMessage`

### `skills/SkillEditorView.axaml`

- 39 · `SaveError`
- 40 · `SaveError`: Recargar desde disco

### `skills/SkillsBrowserView.axaml`

- 444 · `IsEmpty`: Aún no hay habilidades · Importar una habilidad para empezar. · Importar habilidad
- 460 · `IsCurrentFolderEmpty`: Esta carpeta está vacía · Arrastra aquí habilidades de otra carpeta, importa nuevas o crea una subcarpeta.
- 470 · `HasNoSearchResults`: Sin resultados

### `skills/SkillsTreeView.axaml`

- 277 · `ShowTreeSearchEmptyState`: Ninguna habilidad coincide con esa búsqueda.

### `skills/SkillsView.axaml`

- 101 · `ErrorMessage`
- 138 · `HasWarnings`
- 238 · `IsEmpty`: Todavía no hay habilidades instaladas para estos asistentes.
- 239 · `!IsEmpty`: Importar

### `statistics/StatisticsView.axaml`

- 97 · `IsLoading`
- 99 · `ShowEmptyState`: Todavía no hay actividad suficiente — vuelve cuando lleves un tiempo usando Enki.
- 475 · `HasNoteLengths`
- 479 · `!HasNoteLengths`: Todavía no hay nada que mostrar aquí

### `tags/TagManagerView.axaml`

- 60 · `!IsEmpty`: Etiqueta · Notas · Kanban
- 99 · `IsEmpty`: Aún no hay etiquetas en este almacén.
- 103 · `HasNoSearchResults`: No hay etiquetas que coincidan con la búsqueda.

### `trash/TrashView.axaml`

- 321 · `!IsFullyEmpty`: Vaciar papelera
- 325 · `!IsFullyEmpty`
- 348 · `IsFullyEmpty`: La papelera está vacía · Los elementos que elimines aparecerán aquí para que puedas restaurarlos o borrarlos definitivamente.
- 367 · `!IsFullyEmpty`: Documentos · Vaciar · Archivos
- 371 · `!IsEmpty`: Documentos · Vaciar
- 375 · `!IsEmpty`
- 403 · `!IsFilesEmpty`: Archivos · Vaciar
- 407 · `!IsFilesEmpty`
- 432 · `!IsTasksEmpty`: Tareas · Vaciar
- 436 · `!IsTasksEmpty`
- 464 · `!IsPolarTasksEmpty`: Tareas de Polar · Vaciar · Listas
- 468 · `!IsPolarTasksEmpty`
- 517 · `!IsPolarTasksEmpty`: Si aún no se sincronizaron, el servidor no recibirá el borrado y podrían reaparecer tras la próxima sincronización.
- 528 · `!IsRemindersEmpty`: Recordatorios · Vaciar · Todavía no hay botón de borrado individual — un recordatorio recién borrado sigue sincronizándose. Usa “Vaciar” arriba para eliminarlos todos a la vez.
- 532 · `!IsRemindersEmpty`
- 558 · `!IsRemindersEmpty`: Todavía no hay botón de borrado individual — un recordatorio recién borrado sigue sincronizándose. Usa “Vaciar” arriba para eliminarlos todos a la vez.
- 580 · `!IsSessionsEmpty`: Sesiones · Vaciar
- 584 · `!IsSessionsEmpty`

## Apéndice D. Controles de Ajustes, por sección

- **Navegación**: `CustomName`, `IsVisible`, `VaultSwitcherEnabled`
- **Almacén y archivos**: `ConfirmBeforeDelete`
- **Copias de seguridad**: `AutoBackupEnabled`, `AutoBackupIntervalDays`, `AutoBackupRetentionCount`
- **Kanban**: `KanbanBoardVertical`, `!KanbanBoardVertical`, `KanbanMultipleBoardsEnabled`, `KanbanShowTagFilter`, `KanbanShowHighPriorityButton`, `KanbanShowOverdueButton`, `KanbanShowArchiveButton`, `KanbanShowSortButton`
- **Actualizaciones y diagnóstico**: `CheckUpdatesOnStartup`, `LargeFileThresholdMb`, `IgnoreDailyNotes`, `IsSelected`, `DebugLoggingEnabled`
- **General**: `SelectedLanguage`, `StartupPage`, `MinimizeToTray`, `QuickCaptureNaturalLanguageEnabled`, `QuickCaptureParseDates`, `QuickCaptureParsePriority`, `QuickCaptureParseTags`, `SavedSearchLiveCounts`
- **Apariencia**: `!SidePanels.NotesOnRight`, `SidePanels.NotesOnRight`, `!SidePanels.FilesOnRight`, `SidePanels.FilesOnRight`, `!SidePanels.SkillsOnRight`, `SidePanels.SkillsOnRight`, `!SidePanels.AssistantOnRight`, `SidePanels.AssistantOnRight`, `!UseEnhancedInterface`, `UseEnhancedInterface`, `!UseSubtleAnimations`, `UseSubtleAnimations`, `!UseRoundedCorners`, `UseRoundedCorners`, `IsDarkTheme`, `InterfaceFontFamily`, `UseCustomTitleBar`, `ShowWindowControls`, `!UseCustomBrandLogo`, `UseCustomBrandLogo`, `!IsBrandLogoCircular`, `IsBrandLogoCircular`, `!UseCustomTaskbarIcon`, `UseCustomTaskbarIcon`
- **Notas y editor**: `!IsSimplifiedNotesView`, `IsSimplifiedNotesView`, `EditorFontFamily`, `CodeFontFamily`, `SelectedDailyNoteTemplate`, `EditorSnippetsEnabled`, `SnippetName`, `SnippetContent`, `EditorFontSize`, `EditorColumnWidth`, `!IsColumnLeftAligned`, `IsColumnLeftAligned`, `EditorWordWrap`, `EditorJustifyText`, `!EditorJustifyText`, `EditorAutoPairs`, `EditorSpellCheckEnabled`, `EditorShowScrollbar`, `EditorLineNumbers`, `EditorRemoteImages`, `VaultWatchExternalChanges`, `VaultAutoReloadExternalChanges`, `EditorSidePanelVisible`, `EditorTabSize`
- **Notificaciones**: `NotificationsEnabled`, `NotificationsPanelEnabled`, `RemindersPanelEnabled`, `InboxPanelEnabled`, `ShowDesktopToasts`, `MuteInfoNotifications`, `MuteSuccessNotifications`, `MuteWarningNotifications`, `MuteErrorNotifications`, `ReminderSoonWindowDays`, `ReminderAdvanceNoticeHours`, `SnoozePrimaryMinutes`, `SnoozeSecondaryMinutes`, `SnoozeEveningHour`, `SnoozeTomorrowHour`, `DoNotDisturbEnabled`, `DoNotDisturbStart`, `DoNotDisturbEnd`, `NotificationSoundEnabled`, `NotificationSoundVolume`
- **Calendario**: `ExternalCalendarName`, `ExternalCalendarUrl`, `CalendarShadeNonWorkingDays`, `CalendarShowSecondaryHolidays`, `HolidayCountrySearch`, `CalendarDefaultView`, `CalendarWeekStartsOnMonday`, `CalendarShowWeekends`, `CalendarCapacityEnabled`, `CalendarCapacityWarningsEnabled`, `CalendarPlannerDefaultMinutes`, `CalendarWorkingHoursStart`, `CalendarWorkingHoursEnd`, `CalendarTimeFormat24h`, `CalendarPanelEnabled`, `CalendarShowSidebarScrollbar`
- **Cuenta Polar**: `PolarEmailInput`, `PolarPasswordInput`, `PolarShowTaskTags`
- **Habilidades de IA**: `SkillsPanelEnabled`, `SkillSystemIntegrationEnabled`, `SkillSystemAutoSync`
- **Inteligencia artificial**: `AiEnabled`, `AiPersonaNameDraft`, `AiPersonaContextDraft`, `AiProvider`, `AiCodexPath`, `AiCustomModel`, `!AiClaudeUseApi`, `AiClaudeUseApi`, `AiApiKeyDraft`, `AiLocalEndpoint`, `AiCliPath`, `AiDefaultModel`, `AiIdleTimeoutSeconds`, `AiMaxContextChars`, `AiConfirmBeforeSending`, `AiShowUsage`, `AiAllowReadAccessByDefault`, `AiAllowVaultChanges`, `AiReviewChangesBeforeApplying`, `AiWebAccessForNewChats`, `IsAiWebDuckDuckGo`, `IsAiWebBrave`, `AiWebSearchKeyDraft`, `AiSemanticSearchEnabled`, `AiEmbeddingModel`
- **Atajos de teclado**: sin controles de entrada propios
- **Acerca de Enki**: sin controles de entrada propios
- **Inicio**: `DashboardShowScrollbar`, `DashboardFitToContent`, `DashboardContentWidth`, `PersonalizationPreviewText`, `SelectedContent`

## Apéndice E. Órdenes y gestos por vista

Comandos enlazados y manejadores de la vista. Es la lista para comprobar que ninguna función se queda sin acceso.

- `ai/AssistantAgentButton.axaml`: ToggleAgentPicker, ClearAgent, PickAgent, EditAgent, NewAgent, NewAgentFromChat
- `ai/AssistantAgentShelf.axaml`: ToggleAgentShelf, NewAgent, AgentRow_PointerPressed, StartChatWithAgent, EditAgent, ToggleAgentPin, DuplicateAgent, RequestDeleteAgent
- `ai/AssistantComposerView.axaml`: AssignActiveChatToVault, DismissDraftNotice, ComposerSurface_PointerPressed, RemoveAttachment, ToggleNotePicker, ToggleSkillPicker, ClearSkill, ToggleWebAccess, AttachActiveNote, ComposerHelp_Click, Send, Stop, ShowPickerNotes, ShowPickerFiles, PickNote, PickSkill
- `ai/AssistantDialogs.axaml`: CloseEvaluation, RunEvaluation, ClearEvaluations, CancelDeleteSession, ConfirmDeleteSession, CancelRevertMessage, ConfirmRevertMessage, CancelSend, ConfirmSend, CancelAppendToNote, ConfirmAppendToNote, CancelAgentEditor, ApplyAgentTemplate, PickAgentIcon, DeleteEditingAgent, SaveAgent, SaveAndUseAgent, CancelDeleteAgent, ConfirmDeleteAgent
- `ai/AssistantHistoryList.axaml`: ClearSessionSearch, SelectHistoryFilter, SessionRow_PointerPressed, TogglePinSession, RenameSession, AssignSessionToVault, RequestDeleteSession
- `ai/AssistantModelControls.axaml`: ToggleEffortPicker, OpenEvaluation
- `ai/AssistantPanelView.axaml`: NewChat, TogglePanelHistory, ExportConversation, ExpandAssistantPanel, CloseAssistantPanel, OpenSettings
- `ai/AssistantPersonaButton.axaml`: TogglePersonaEditor, OpenPersonaSettings, DiscardPersonaChanges, SavePersona
- `ai/AssistantScopeButton.axaml`: ToggleScopePicker, PickScope, RevokeReadAccess, AllowReadAccess
- `ai/AssistantTranscriptView.axaml`: CopyText, OpenSettings, OpenApiKeysPage, Refresh, OpenSetupDocumentation, OpenTerms, ToggleActivities, RequestRevertMessage, OpenActivity, ToggleAll, ToggleExpanded, DiscardReview, ApplyReview, Deny, Allow, CopyMessage, RequestAppendToNote, SaveMessageAsNote, JumpToEndButton_Click, Retry
- `ai/AssistantView.axaml`: NewChat, ToggleHistoryGrouping, ToggleHistory, OpenSettings, NewAgent, TitleEditor_KeyDown, BeginRename, ExportConversation, ShowAssistantAsPanel
- `ai/AssistantWelcomeView.axaml`: AttachActiveNote, UseAgentStarter, ClearAgent, ToggleAgentPicker, UseSuggestion, NewAgent, StartChatWithAgent
- `calendar/CalendarView.axaml`: CalendarView_KeyDown, ToggleCompleteItem, OpenTodayItem, ToggleSubtask, RequestEditItem, RequestDeleteItem, OpenTodayPopover, SetView, ExportViewAsPng, ExportViewAsPdf, ExportIcs, OpenQuickCreateForReferenceDate, MiniCalendarPreviousMonth, MiniCalendarNextMonth, SelectMiniDay, ProposeCapacityPlan, ApplyCapacityPlan, ClearCapacityPlan, SelectSwatch, ApplyDraftColor, UseAutomaticColor, OpenHolidaySettings, ToggleSidebar, PreviousPeriod, NextPeriod, OpenQuickCreateForDay, OpenQuickCreateForDayAsKanban, OpenQuickCreateForDayAsPolarTask, OpenQuickCreateForDayAsReminder, AllDayColumn_PointerPressed, HourCell_PointerPressed, QuickCreateTitleBox_KeyDown, SelectType, ToggleCalendar, PreviousMonth, NextMonth, SelectCalendarDay, SetToday, SaveQuickCreateAndEditMore, CancelQuickCreate, SaveQuickCreate, CloseTodayPopover, ShowTodayInCalendar, CancelDeleteItem, ConfirmDeleteItem
- `common/TagFilterView.axaml`: Toggle, ToggleExpanded
- `dashboard/DashboardView.axaml`: OpenCard, NavigateToCalendar, OpenReminders, OpenNotifications, OpenSettings, NavigateToSessions, NavigateToKanban, NavigateToTrash, NavigateToNotes, NewNote, NavigateToHabits, ToggleHabitToday, Open, Unpin, ToggleRediscoverFilter, ClearRediscoverFilters, OpenRediscoverNote, ShuffleRandomNote
- `dashboard/DashboardWidgets.axaml`: OpenRankItem, NewNote, OpenDailyNote, OpenQuickCapture, NewHabit, Open, NavigateToCalendar, OpenTagManager, OpenNotifications, MarkAllNotificationsRead, OpenSettings, OpenBoard, OpenTodayDailyNote, Apply, ApplySavedView
- `editor/EditorView.axaml`: Back, OnTitleKeyDown, OpenPreviousDay, OpenNextDay, OpenTodayNote, MergeDailyTemplate, OpenLinkedCard, OnTagsKeyDown, ToggleProperties, EditProperty, DeleteProperty, SaveProperty, ReopenExternalConflict, SaveNow, ToggleSourceMode, ToggleReadingMode, ToggleToolbar, ToggleSidePanel, ToggleZenMode, ExportAsPdf, ExportAsHtml, ExportAsPng, RequestDelete, ToggleToolbarGroup, OnBoldClick, OnItalicClick, OnStrikethroughClick, Execute, OnHighlightClick, OnH1Click, OnH2Click, OnH3Click, OnH4Click, OnH5Click, OnH6Click, OnQuoteClick, OnBulletClick, OnOrderedClick, OnTaskListClick, OnLinkClick, OnNoteLinkClick, OnAttachmentClick, ShowAttachments, OnImageClick, OnImageToolsClick, OnTableToolsClick, OnCodeClick, OnCodeBlockClick, OnHorizontalRuleClick, OnFindPanelKeyDown, FindPrevious, FindNext, Replace, ReplaceAll, Close, SelectSidePanelTab, Navigate, Open, OpenRelated, LinkRelated, OpenMention, LinkMention, OpenPreview, DeleteVersion, Select, CancelDelete, ConfirmDelete, ClosePreview, RequestRestore, CancelRestore, ConfirmRestore, PostponeExternalDecision, ToggleExternalDiff, LoadFromDisk, KeepMine, SaveMineAsCopy, DiscardAfterExternalDelete, SaveAfterExternalDelete
- `editor/NoteAttachmentsView.axaml`: RequestAttachmentPicker, CloseAttachments, PreviewAttachment, RemoveAttachmentReference, OpenAttachmentExternally, PreviousPage, NextPage, ZoomOut, ZoomIn, AddAttachmentAnnotation
- `files/FilePreviewView.axaml`: ClosePreview, PreviewPrevious, PreviewNext, PreviousPage, NextPage, FirstPage, LastPage, ZoomIn, ZoomOut, FitWidth, ActualSize, FitHeight, ToggleImageActualSize, SearchCode_Click, ToggleCodeWordWrap, CopyPreviewContent, OpenWithSystem, RevealInSystem, CopyPath, RequestDeleteFile, ShowBrowserView, ShowTreeView, GoToPage
- `files/FilesBrowserView.axaml`: FolderRow_PointerPressed, FolderRow_Drop, ManageFolder, CopyEntry, CutEntry, PasteEntry, BeginRename, CreateFolderDialog, Import, RevealFolder, CopyPath, RequestDeleteFolder, ToggleExpand, FolderNameEdit_KeyDown, OpenFolderCard, FolderCard_Drop, FolderCard_KeyDown, FolderCardNameEdit_KeyDown, OpenCard, FileCard_KeyDown, OpenWithSystem, RevealInSystem, RequestDeleteFile, FileNameEdit_KeyDown, ShowBrowserView, ShowTreeView, RootFolderRow_PointerPressed, RootFolderRow_Drop, FilesGrid_Drop, NavigateUp, NavigateToBreadcrumb
- `files/FilesTreeView.axaml`: TreeRow_PointerPressed, TreeRow_Drop, ManageFolder, CopyEntry, CutEntry, PasteEntry, OpenWithSystem, CreateFolderDialog, Import, BeginRename, RevealInSystem, RevealFolder, CopyPath, DeleteTreeItem, ToggleExpand, TreeNameEdit_KeyDown, TreeView_Drop, ToggleTreeSidebar, ToggleTreePeek, ToggleTreeSearchPeek, ShowBrowserView, ToggleTreeSessionMenu, SelectTreeSessionOption, SidebarGrip_PointerPressed, ShowTreeView, NavigatorDismiss_PointerPressed, ShowTreeBrowse, ShowTreeSearch, CloseTreeNavigator, CollapseTree, TreeBody_KeyDown, TreeBackground_Drop, TreeSearchBox_KeyDown, SearchResult_PointerPressed
- `files/FilesView.axaml`: CancelDeleteFile, ConfirmDeleteFile, CancelDeleteFolder, ConfirmDeleteFolder
- `files/MediaPreviewView.axaml`: TogglePlayback, Stop, ToggleMute
- `folders/FolderManagerView.axaml`: Close, SelectOperation, Apply, Reveal
- `habits/HabitsView.axaml`: NewHabit, ToggleToday, EditHabit, RequestArchiveHabit, SelectFrequency, ToggleDay, CancelEditor, SaveEditor, CancelArchiveHabit, ConfirmArchiveHabit
- `kanban/KanbanView.axaml`: KanbanView_KeyDown, OpenCardDetail, OpenMoveCard, OpenEditCard, ArchiveCard, RequestDeleteCard, CyclePriority, ColumnTitleEdit_KeyDown, RequestArchiveAllDone, BeginRename, RequestDeleteColumn, OpenCreateCard, SelectCalendarDay, Toggle, RemoveSubtask, SelectList, OpenEditList, RequestDeleteList, OpenTaskDetail, ToggleTaskCompleted, OpenEditTask, RequestDeleteTask, OpenArchivedCardDetail, UnarchiveCard, EditArchivedCard, RequestDeleteArchivedCard, ToggleBoardSelector, SetDisplayMode, ExportBoardAsPng, ExportBoardAsPdf, AddColumn, BoardSelector_KeyDown, BoardList_KeyDown, SelectBoard, RenameSelectedBoard, UseSelectedBoardAsDefault, TogglePinBoard, DeleteSelectedBoard, CreateBoard, OpenMovedBoard, ClearSearch, ToggleQuickFilter, ClearFilters, OpenArchive, ToggleListLayout, ToggleSortMenu, SetSortMode, CreateFirstCard, SortList, SyncNow, OpenCreateList, SetViewMode, ClearTagFilter, OpenCreateTask, ToggleCompletedSection, CancelListEditor, SelectIcon, SaveListEditor, CancelDeleteList, ConfirmDeleteList, CancelTaskEditor, SelectPriority, ToggleCalendar, PreviousMonth, NextMonth, DecrementDueHour, IncrementDueHour, DecrementDueMinute, IncrementDueMinute, ClearDueDate, SetDueDateToday, SelectRecurrence, PolarNewSubtaskBox_KeyDown, AddSubtask, SaveTaskEditor, CancelDeleteTask, ConfirmDeleteTask, CloseTaskDetail, ToggleCompleted, DeleteTaskFromDetail, EditTaskFromDetail, ToggleStartCalendar, ClearStartDate, SetStartDateToday, DecrementDuration, IncrementDuration, NewSubtaskBox_KeyDown, Open, RemoveLink, NewLinkBox_KeyDown, AddLink, RemoveBlock, AddBlock, ToggleNotePicker, OpenLinkedNote, ClearLinkedNote, SelectLinkedNote, CancelCardEditor, SaveCardEditor, MoveCardFromDetail, DeleteCardFromDetail, ArchiveCardFromDetail, UnarchiveCardFromDetail, CloseCardDetail, EditCardFromDetail, CloseArchive, ClearArchiveSearch, ToggleArchiveSortMenu, SetArchiveSortMode, ToggleArchivePriorityFilter, ClearArchiveFilters, CancelArchiveAllDone, ConfirmArchiveAllDone, CancelDeleteCard, ConfirmDeleteCard, CancelBlockedMove, ConfirmBlockedMove, CancelDeleteColumn, ConfirmDeleteColumn, CancelBoardNameEditor, SaveBoardName, CancelDeleteBoard, DeleteBoard, CancelMoveCard, ConfirmMoveCard, CancelBoardSwitch, DiscardAndSwitchBoard, SaveAndSwitchBoard
- `notes/DailyConsistencyView.axaml`: CloseConsistency, OpenConsistencyDay, OpenHabitsFromConsistency, OpenStatisticsFromConsistency
- `notes/EditorTabStripView.axaml`: EditorTab_PointerPressed, CloseEditorTab, NewTab, CloseAllEditors
- `notes/FullNotesView.axaml`: FolderRow_PointerPressed, FolderRow_Drop, ManageFolder, CopyEntry, CutEntry, PasteEntry, BeginRename, CreateFolderDialog, DeleteFolder, ToggleExpand, FolderNameEdit_KeyDown, FolderCard_Drop, OpenFolderCard, NewNote, ShowTemplatePicker, Import, Show, OpenDailyNote, ToggleConsistency, TogglePinSelectedSession, ToggleQueryPanel, ClearQuery, SaveQuery, DeleteQuery, TogglePinSelectedQuery, RootFolderRow_PointerPressed, RootFolderRow_Drop, OpenCard, TogglePinNote, RevealInSystem, ExportNoteAsHtml, ExportNoteAsPng, ExportNoteAsPdf, RequestDeleteNote, NoteNameEdit_KeyDown
- `notes/NotesView.axaml`: CancelDeleteNote, ConfirmDeleteNote, CreateNoteFromTemplate, EditTemplate, RequestDeleteTemplate, CreateTemplate, OpenTemplatesFolder, CloseTemplatePicker, AddSuggestedTemplates, CancelDeleteTemplate, ConfirmDeleteTemplate
- `notes/PinnedPanelView.axaml`: Open, Unpin
- `notes/SimpleNotesView.axaml`: TreeRow_PointerPressed, TreeRow_KeyDown, TreeRow_Drop, ManageFolder, CopyEntry, CutEntry, PasteEntry, CreateTreeNoteInFolder, CreateFolderDialog, TogglePinNote, BeginRename, DeleteTreeItem, ToggleExpand, TreeNameEdit_KeyDown, ToggleSimpleSidebar, ToggleSimpleTreePeek, ToggleSimpleSearchPeek, NewNoteAtRoot, ShowTemplatePicker, OpenDailyNote, ToggleSessionMenu, SelectSessionOption, SidebarGrip_PointerPressed, NavigatorDismiss_PointerPressed, ShowSimpleTree, ShowSimpleSearch, CloseSimpleNavigator, ToggleConsistency, CollapseSimpleTree, TreeRoot_Drop, SearchResult_PointerPressed, SearchResult_KeyDown
- `notifications/NotificationsView.axaml`: MarkAllRead, RequestClearAll, SelectFilter, ResetFilters, OpenDetail, CloseDetail, CancelClearAll, ConfirmClearAll
- `reminders/RemindersView.axaml`: SelectCalendarDay, OpenCreateEditor, MarkAllRead, RequestClearAll, SyncNow, SelectFilter, ResetFilters, OpenDetail, ToggleCompleted, ToggleCalendar, PreviousMonth, NextMonth, SetNotifyDateToday, SelectIcon, SelectRecurrence, CancelEditor, SaveEditor, DeleteFromDetail, CloseDetail, CancelClearAll, ConfirmClearAll
- `sessions/SessionsView.axaml`: SessionsView_KeyDown, BeginCreateSession, OpenInNotes, OpenInAssistant, SessionRow_PointerPressed, BeginChangeSessionColor, SelectSession, SessionNameEdit_KeyDown, RequestUnlockSession, LockSession, BeginRenameSession, RequestDeleteSession, OpenLinkedCard, ToggleSessionsListPanel, RefreshGraph, ToggleGraphFilterPopover, ToggleGraphSessionPanel, IsolateGraphSession, ResetGraphFilters, ToggleGraphRotation, ZoomOutGraph, FitGraph, ZoomInGraph, CloseGraphFilter, NewSessionNameBox_KeyDown, CancelCreateSession, ConfirmCreateSession, UseAutomaticSessionColor, CancelSessionColor, ConfirmSessionColor, CopyRecoveryCodesToClipboard, DownloadRecoveryCodes, CloseRecoveryCodesDialog, BeginForgotPassword, CancelUnlock, ConfirmUnlock, ConfirmPasswordReset, CancelDeleteSession, ConfirmDeleteSession
- `settings/DashboardGridEditor.axaml`: AutoArrangeDashboardGrid, Canvas_PointerPressed, Tile_PointerPressed, Tile_KeyDown, ResizeHandle_PointerPressed, MoveDashboardTileLeft, MoveDashboardTileUp, MoveDashboardTileDown, MoveDashboardTileRight, ShrinkDashboardTileWidth, GrowDashboardTileWidth, ShrinkDashboardTileHeight, GrowDashboardTileHeight, RemoveDashboardSectionFromGrid, ShowDashboardSection
- `settings/SettingsView.axaml`: Search_KeyDown, ClearSearch, ClearSearch_Click, SelectSection, ApplyModuleProfile, SidebarMainGroup_Drop, SidebarMainRow_Drop, SidebarSectionHandle_PointerPressed, MoveSidebarSectionUp, MoveSidebarSectionDown, PinSidebarSectionToBottom, ToggleSidebarSectionVisibility, SidebarBottomGroup_Drop, SidebarBottomRow_Drop, UnpinSidebarSectionFromBottom, ChangeVaultFolder, TogglePrivateSyncGuide, OpenVaultFolder, CreateBackup, RequestRestoreBackup, ExportSettings, ImportSettings, ImportObsidian, ImportNotion, ImportTodoist, ImportGoogleCalendar, ImportLogseq, ImportEvernote, ImportKeep, ImportTickTick, ManageKanbanBoards, CheckForUpdates, DownloadUpdate, SkipUpdate, ExportReport, Analyze, ToggleExpanded, SelectAll, RequestMove, CancelMove, ConfirmMove, Open, OpenLogsFolder, PrepareDiagnostics, RequestResetSettings, SetStartupPage, ExportPersonalization, ImportPersonalization, ActivateCustomTheme, DuplicateTheme, EditTheme, DeleteCustomTheme, CreateTheme, ImportCustomTheme, ToggleBuiltInDarkThemesCollapsed, ToggleBuiltInLightThemesCollapsed, UseSystemTheme, Cancel, Save, ZoomOut, ZoomIn, ChooseBrandLogo, RemoveBrandLogo, ChooseTaskbarIcon, RemoveTaskbarIcon, OpenTemplatesFolder, NewSnippet, SaveSnippet, DeleteSnippet, OpenSnippetsFolder, OpenSpellCheckFolder, TestNotificationSound, AddExternalCalendar, RefreshExternalCalendar, RemoveExternalCalendar, AddSuggestedHolidayCountry, ClearHolidayCountries, SetCalendarDefaultView, UnlinkPolar, LinkPolar, SyncNow, OpenCommunitySkills, DiscardAiPersonaChanges, SaveAiPersona, UseClaudeSubscription, UseClaudeApiKey, SaveAiApiKey, DeleteAiApiKey, OpenAiApiKeysPage, OpenAiTerms, OpenAnthropicConsumerTerms, OpenClaudeSetupDocumentation, CheckClaudeCli, BrowseClaudeCliPath, ClearClaudeCliPath, UseDuckDuckGoSearch, UseBraveSearch, SaveAiWebSearchKey, DeleteAiWebSearchKey, OpenBraveSearchKeysPage, ApplyAiEmbeddingModel, RebuildAiSemanticIndex, DeleteAiSemanticIndex, RequestClearAiHistory, ResetAllShortcuts, ShortcutCapture_PointerPressed, ShortcutCapture_KeyDown, ResetShortcut, CancelConflictingShortcut, ConfirmConflictingShortcut, SelectDashboardLayoutStyle, ResetDashboardLayout, DashboardSectionRow_Drop, DashboardSectionHandle_PointerPressed, OpenDashboardWidgetPreview, MoveActiveDashboardSectionUp, MoveActiveDashboardSectionDown, ToggleDashboardSectionVisibility, CustomizeDashboardLayout, SetDashboardContentWidth, CancelExternalCalendarRemoval, ConfirmExternalCalendarRemoval, CancelPersonalizationImport, ConfirmPersonalizationImport, CloseDashboardWidgetPreview, ShowPreviousDashboardWidgetPreview, ShowNextDashboardWidgetPreview, ToggleDashboardWidgetFromPreview, CancelDiagnostics, SaveDiagnostics, CancelRestoreBackup, ConfirmRestoreBackup, CancelResetSettings, ConfirmResetSettings, DeclineAiConsent, AcceptAiConsent, CancelClearAiHistory, ConfirmClearAiHistory
- `settings/ThemeEditorView.axaml`: ResetToDefaults, Duplicate, Export
- `shell/LanguageSetupView.axaml`: Background_PointerPressed, SelectLanguage
- `shell/MainWindow.axaml`: ResizeGrip_PointerPressed, OpenGlobalSearch, SelectStatus, SelectDue, ClearFilters, OpenSaveForm, ConfirmSave, CancelSaveForm, Apply, TogglePin, CancelDelete, Delete, GlobalSearchResultSelected, QuickSwitcherTextBox_KeyDown, OpenNote, CommandPaletteTextBox_KeyDown, ExecuteItem, WebClipTextBox_KeyDown, Cancel, Save, Toggle, MarkAllRead, SelectItem, OpenLink, ToggleSnoozeMenu, SnoozePrimary, SnoozeSecondary, SnoozeEvening, SnoozeTomorrow, UndoDismiss, OpenCard, Dismiss, SnoozeCustom, CancelSnooze, Submit, ToggleAssistantPanel, Minimize_Click, MaximizeRestore_Click, Close_Click
- `shell/QuickCapturePreviewView.axaml`: TogglePreviewChip
- `shell/QuickCaptureWindow.axaml`: Submit, Cancel, Header_PointerPressed
- `shell/ShellView.axaml`: TitleBar_PointerPressed, ToggleSidebar, Toggle, OpenRecent, RemoveRecent, BrowseForVault, Navigate, OpenSettings, AssistantPanelGrip_PointerPressed
- `shell/VaultSetupView.axaml`: Background_PointerPressed, CreateNewVault, OpenExistingVault
- `skills/SkillDetailView.axaml`: OpenSkillLocation, SelectSkill, EditSkill, UseWithAssistant, OpenInstallDialog, DuplicateSkill, ConvertToPackage, ExportSkills, CopySkillContent, RequestDeleteSkill
- `skills/SkillEditorView.axaml`: Format_Click, Save, RequestReload, CancelReload, ConfirmReload
- `skills/SkillsBrowserView.axaml`: FolderRow_PointerPressed, FolderRow_Drop, CreateSubfolder, BeginRename, RequestDeleteFolder, ToggleExpand, FolderNameEdit_KeyDown, FolderCard_Drop, OpenFolderCard, SelectSkill, ToggleExport, EditSkill, DuplicateSkill, RequestDeleteSkill, NewSkill, ImportSkills, ImportSkillsFolder, ExportSkills, OpenSystemSkills, ShowBrowserView, ShowTreeView, NewFolder, RootFolderRow_PointerPressed, RootFolderRow_Drop, SkillsGrid_Drop, SelectFolder, CloseEditor
- `skills/SkillsTreeView.axaml`: TreeRow_PointerPressed, TreeRow_DoubleTapped, TreeRow_Drop, CreateTreeSubfolder, BeginRename, OpenTreeItem, DeleteTreeItem, ToggleExpand, TreeNameEdit_KeyDown, ShowTreeBrowse, ShowTreeSearch, ToggleTreeSidebar, NewTreeFolderAtRoot, ImportSkills, ExportSkills, OpenSystemSkills, CollapseTree, TreeBackground_Drop, SelectFolder, SearchResult_PointerPressed, OpenCommunitySkills, NewSkill, ShowBrowserView, SidebarGrip_PointerPressed, Workspace_Drop, CloseEditor, ShowTreeView
- `skills/SkillsView.axaml`: NewSkill, NewFolder, CancelDeleteSkill, ConfirmDeleteSkill, CancelDeleteFolder, ConfirmDeleteFolder, NamePromptTextBox_KeyDown, CancelNamePrompt, ConfirmNamePrompt, OpenInstallLocation, UninstallFromTarget, InstallToTarget, CloseInstallDialog, InstallToAllDetected, RefreshSystemSkills, OpenTargetDirectory, OpenSystemSkillLocation, UninstallSystemSkill, ImportSystemSkill, CloseSystemSkills, ResolveImportCancel, ResolveImportRename, ResolveImportOverwrite
- `statistics/StatisticsView.axaml`: Toggle, SelectRange
- `tags/TagManagerView.axaml`: RequestMerge, RequestRename, RequestDelete, CancelRename, ConfirmRename, CancelMerge, ConfirmMerge, CancelDelete, ConfirmDelete
- `trash/TrashView.axaml`: Restore, RequestDeleteForever, RestoreFile, RequestDeleteFileForever, RestoreTask, RequestDeleteTaskForever, RestorePolarList, RequestDeletePolarListForever, RestorePolarTask, RequestDeletePolarTaskForever, RestoreReminder, RestoreFolder, RequestDeleteFolderForever, RestoreSession, RequestDeleteSessionForever, RequestEmptyTrash, RequestEmptyDocuments, RequestEmptyFiles, RequestEmptyTasks, RequestEmptyPolarTasks, RequestEmptyReminders, RequestEmptySessions, CancelEmpty, ConfirmEmpty, CancelPermanentDelete, ConfirmPermanentDelete
