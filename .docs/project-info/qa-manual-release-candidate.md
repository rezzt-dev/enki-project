# QA manual de release candidate

> **Estado**: checklist activa. Cubre el punto 1.3 de
> `roadmap-publicacion-y-mejora-continua.md` (referencia histórica, documento ya no presente) — "qa manual
> documentada". No es un documento aspiracional: los cuatro bloques de verificación (lector de pantalla,
> wikilinks/enlaces rotos, reconexión de Polar Realtime, selector de recurrencia) son exactamente las
> cuatro notas **"Verificación manual pendiente"** que quedaron abiertas al cerrar las Fases 5, 7, 9 y 10
> de [`analisis-proyecto/roadmap.md`](analisis-proyecto/roadmap.md) — ninguna se ha ejecutado nunca contra
> la app corriendo de verdad, solo por tests headless e inspección de código. Este documento las convierte
> en un procedimiento repetible en vez de dejarlas dispersas en cuatro notas de cierre de fase distintas.

## 1. Cuándo se ejecuta

- Antes de etiquetar cualquier release candidate para `0.2.0` o equivalente (cualquier versión que se
  vaya a publicar fuera de este equipo de desarrollo).
- Antes de cerrar en producción cualquiera de las cuatro "Verificación manual pendiente" citadas arriba,
  si no se ha hecho ya.
- Recomendado también tras cualquier cambio no trivial en el editor Markdown, el store de Polar/Realtime,
  el motor de recurrencia o las vistas `.axaml` recién auditadas de accesibilidad — aunque el gate estricto
  de "obligatorio antes de versión publicable" son los dos casos anteriores.

## 2. Qué cubre esto y qué no

`enki/tests/enki.Tests/` ya prueba en xUnit toda la lógica no trivial: expansión de ocurrencias de
recurrencia, resolución de wikilinks (`Resolved`/`Broken`/`Ambiguous`), el contrato de
`PolarSyncOutcome`, `LocalEditsOverwritten`, etc. — ver
[`13-pruebas-y-checklist-de-calidad.md`](calendar-feature/13-pruebas-y-checklist-de-calidad.md) para el
criterio ya aplicado ("lógica en xUnit, UI a mano") en la funcionalidad de calendario.

Este documento cubre exactamente lo que esos tests **no pueden** cubrir, por diseño o por límite técnico:

- **Lector de pantalla real**: los tests headless verifican que `AutomationProperties.Name` está
  presente y tiene el valor esperado; no pueden verificar que Orca/NVDA/VoiceOver lo anuncia de forma útil,
  en el orden correcto, o que un control sigue siendo operable solo con teclado.
- **Render visual real**: los tests de `WikiLinkParserTests` verifican `ResolveTargetWithStatus`; no
  pueden verificar que `DangerBrush` se ve realmente distinto de `Accent` en el tema activo, en las seis
  fuentes tipográficas de las seis localizaciones, o con un tema personalizado importado.
- **Reconexión real de socket**: `PolarRealtimeService` envuelve `Supabase.Realtime`, que abre un
  WebSocket real sin transporte inyectable — no hay forma de simular una caída de socket en un test
  headless (mismo motivo por el que `PolarSyncServiceTests` deja fuera la orquestación HTTP completa de
  `SupabaseRestClient`). Solo una cuenta Polar real y una red real lo verifican.
- **Selector de recurrencia renderizado**: los tests verifican el enum, el formateo de texto
  (`PolarRecurrenceFormatterTests` si existe) y el `SelectRecurrenceCommand`; no pueden verificar que el
  grupo de `RadioButton` se ve, se agrupa y se lee bien en las tres pantallas donde aparece.

## 3. Cómo registrar una ejecución

Antes de empezar, anota versión candidata, plataforma(s) cubiertas y fecha. Al terminar, dos estados
válidos por punto: `OK` o `FALLO` (con una línea describiendo qué pasó y, si se abrió, el número de
issue/commit del fix). Ningún punto se marca `OK` "de memoria" sin haberlo ejecutado en esa pasada
concreta — si un punto no se pudo probar (por ejemplo, sin acceso a macOS), se marca `NO PROBADO` con el
motivo, nunca se asume aprobado por herencia de una pasada anterior.

```
Versión candidata: _______   Fecha: __________   Plataforma(s): __________   Tester: __________
```

---

## 4. Lector de pantalla real

> El procedimiento ampliado (tres recorridos, registro por herramienta y auditoría de foco) y los temas de
> alto contraste están en [`accesibilidad-y-alto-contraste.md`](accesibilidad-y-alto-contraste.md).

Contexto: Fase 7 de `analisis-proyecto/roadmap.md` añadió `AutomationProperties.Name` a las 17 vistas que
existían entonces. Desde entonces se han sumado más — a día de hoy, **23 de las 30 vistas `.axaml`**
tienen al menos una `AutomationProperties`; **7 no tienen ninguna** y deberían revisarse primero por si ya
no aplica (algunas pueden ser vistas puramente de layout sin controles interactivos propios):
`LanguageSetupView`, `VaultSetupView`, `FilesView`, `ThemeEditorView`, `TagFilterView`, `NotesView`,
`SkillEditorView`.

Herramienta: **Orca** en Linux (`orca` desde terminal, o `Super+Alt+S` en la mayoría de escritorios GNOME),
**NVDA** en Windows, **VoiceOver** en macOS (`Cmd+F5`). Basta con verificar en una plataforma real por
pasada — no hace falta repetir las tres en cada release candidate, pero si Enki dice soportar las tres,
cada una debe haberse probado al menos una vez antes de la primera release estable.

### Flujos a recorrer (los mismos cuatro que quedaron pendientes en el cierre de la Fase 7)

- [ ] **Crear y abrir una nota**: el lector anuncia el nombre del botón "nueva nota" (no solo "botón"),
      anuncia el título de la nota al enfocar un elemento de la lista, y el editor no queda mudo al enfocar
      el área de texto (anuncia al menos "editor de texto" o el nombre de la pestaña activa).
- [ ] **Crear una tarjeta Kanban**: el lector anuncia el nombre de cada columna al navegar por tabulación,
      el botón "nueva tarjeta" tiene nombre accesible (no icono mudo), y el formulario de edición de tarjeta
      anuncia cada campo (título, descripción, fecha, recurrencia, columna destino) al enfocarlo.
- [ ] **Crear un recordatorio**: el selector de recurrencia (§7 de este documento) anuncia qué opción está
      marcada dentro del grupo, no solo "botón de radio" sin contexto; los campos de hora/minuto
      (`A11y_Reminders_NotifyHourField`/`NotifyMinuteField`) se anuncian con su propósito.
- [ ] **Navegar el menú de Ajustes**: cada sección se anuncia al enfocarla, cada `ToggleSwitch` anuncia su
      etiqueta asociada (no solo "activado"/"desactivado" sin decir de qué), y es posible llegar a cualquier
      control solo con teclado (Tab/Shift+Tab/flechas), sin necesitar el ratón en ningún punto del flujo.

### Verificaciones transversales

- [ ] El orden de tabulación en el tablero Kanban sigue siendo columna a columna, tarjeta a tarjeta dentro
      de cada columna — el orden que la Fase 7 verificó por inspección de código, ahora confirmado
      auditivamente.
- [ ] Ningún foco visual desaparece al navegar por teclado (indicador de foco siempre visible, no solo para
      quien usa ratón).
- [ ] Una notificación nueva (🔔) o un elemento de la bandeja de recordatorios (📥) se anuncia sin que el
      usuario tenga que ir a buscarlo manualmente (verificar si hay alguna región viva/`LiveSetting`; si no
      la hay, documentarlo aquí como hallazgo, no como fallo bloqueante de por sí).
- [ ] Los siete `.axaml` sin `AutomationProperties` (arriba) se revisan uno a uno: si tienen controles
      interactivos reales, es un hallazgo que pasa al roadmap; si no, se anota aquí que se revisó y no
      aplica.
- [ ] Los diálogos modales (confirmación de borrado, vaciar papelera, etc.) atrapan el foco dentro del
      diálogo y devuelven el foco al control que lo abrió al cerrarse.

---

## 5. Render visual de wikilinks y enlaces rotos

Contexto: Fase 5 distinguió tres estados de wikilink (`Resolved`/`Broken`/`Ambiguous`,
`WikiLinkParser.ResolveTargetWithStatus`) y hasta ahora solo se ha verificado por tests headless y lectura
de la plantilla `.axaml` — nunca visto renderizado. En el editor en vivo
(`MarkdownLivePreviewColorizer`), el criterio de estilo es:

| Estado | Color | Estilo de texto |
|---|---|---|
| `Resolved` | `Accent` (color de enlace normal) | subrayado |
| `Broken` | `Danger` | subrayado |
| `Ambiguous` | `Danger` (mismo color que `Broken`) | subrayado + **cursiva** (única diferencia visual entre los dos) |

### Editor — vista en vivo

- [ ] `[[Nota que existe]]` se ve en el color de acento normal, igual que un enlace Markdown `[texto](url)`.
- [ ] `[[Nota que no existe]]` se ve en `Danger` (rojo/color de alerta del tema activo), subrayado, **sin**
      cursiva.
- [ ] Dos notas con el mismo título (crear deliberadamente "Nueva nota" en dos carpetas distintas de la
      misma sesión) hacen que `[[Nueva nota]]` se vea en `Danger` **con** cursiva — visualmente distinguible
      de un enlace simplemente roto, no solo "ambos rojos e idénticos".
- [ ] El color no cambia a media escritura de forma intermitente: escribir dentro de un `[[...]]` ya
      existente no lo hace parpadear entre roto/resuelto antes de terminar la palabra (criterio ya
      documentado en el comentario de `WikiLinkNotesProvider`: null hace que todo se vea resuelto en vez de
      parpadear roto un frame).
- [ ] Cambiar de pestaña de editor reapunta el color correctamente al conjunto de notas de la pestaña activa
      (abrir dos notas de dos sesiones distintas, una con el link roto y otra con el mismo target resuelto,
      confirmar que cada pestaña colorea según su propio alcance).
- [ ] Repetir la comprobación de arriba con el tema oscuro, el tema claro, y al menos un tema personalizado
      importado (Ajustes › Apariencia › tema personalizado) — `Danger`/`Accent` deben seguir siendo
      distinguibles entre sí y del texto normal en los tres.
- [ ] Ctrl+click sobre un enlace resuelto navega a la nota; sobre uno roto o ambiguo, no navega y no lanza
      ningún error visible (confirmar el comportamiento exacto — silencioso vs. notificación — contra lo que
      documente `EditorViewModel.OpenWikiLink`).

### Kanban — icono de nota vinculada rota

- [ ] Una tarjeta con nota vinculada existente muestra el icono `NoteTextOutline` normal.
- [ ] Tras borrar o mover esa nota fuera del vault, la misma tarjeta cambia a `NoteAlertOutline` (icono de
      alerta) sin necesitar recargar la tarjeta manualmente.
- [ ] El tooltip del icono de alerta muestra el texto de "nota vinculada no encontrada" (mismo texto que el
      aviso al hacer clic fallido) — comprobar en al menos dos idiomas (p. ej. español y un idioma
      distinto) que el tooltip está traducido y no en blanco.
- [ ] El popover de detalle de tarjeta (`KanbanCardDetailViewModel`) refleja el mismo icono/tooltip que la
      tarjeta en el tablero, sin divergir.

### Backlinks y borrado

- [ ] El panel de backlinks de una nota lista exactamente las mismas notas que enlazan a ella que las que
      se colorean como `Resolved` en sus respectivos editores (misma resolución, sin divergencias entre
      Ctrl+click, backlinks y colorizador).
- [ ] Borrar (mover a papelera) una nota con backlinks muestra el aviso de "N notas quedarán con un enlace
      roto" antes de completar el borrado, con el número correcto.
- [ ] Tras ese borrado, reabrir las notas afectadas confirma que sus `[[...]]` ahora se ven en `Danger`
      (rotos de verdad, no solo advertidos).

### Exportación (alcance reducido, verificar que no rompe nada)

- [ ] Exportar una nota con un wikilink roto a HTML no lanza error; el wikilink se renderiza con la clase
      `.wikilink` genérica (subrayado punteado), sin distinguir roto/resuelto — esto es el comportamiento
      esperado (el documento exportado no tiene contexto de vault), no un hallazgo.

---

## 6. Reconexión real de Polar Realtime

Contexto: Fase 9 añadió reconexión automática a `PolarRealtimeService` cuando el socket se cae solo
(`SocketState.Close`/`Error` → `IsConnected = false` → el mismo tick de `_polarSyncTimer` que ya reintenta
sync con backoff exponencial llama de nuevo a `ConnectAsync()`). Nunca se ha probado contra una caída de
red real, solo por inspección de código contra la API de `Supabase.Realtime` 7.4.0. Requiere **una cuenta
Polar real vinculada** en dos sesiones (o dos dispositivos) si se quiere además verificar la propagación
del cambio, no solo la reconexión.

Recordatorio de temporización antes de cronometrar nada: intervalo base **25 s**, backoff exponencial hasta
un máximo de **5 min** mientras la app no consiga sincronizar; se resetea al intervalo base en cuanto un
intento de sync vuelve a alcanzar el servidor.

- [ ] Con la app abierta y Polar vinculado, confirmar en los logs (`LogService`, ruta de log local) que
      `PolarRealtimeService` conectó al arrancar/vincular.
- [ ] Cortar la red del equipo unos segundos (desactivar Wi-Fi, desenchufar el cable, o bloquear el host de
      Supabase por firewall/`hosts` un momento) y confirmar en el log que el socket pasa a cerrado/erróneo.
- [ ] Restaurar la red y confirmar, **sin reiniciar la app ni tocar nada manualmente**, que dentro de la
      siguiente ventana de backoff (empieza en 25 s) el socket vuelve a conectar solo.
- [ ] Mientras el socket está caído, editar una tarea/lista/recordatorio Polar desde **otro** dispositivo u
      otra sesión con la misma cuenta; confirmar que el cambio llega al primer dispositivo tras la
      reconexión (por el polling de respaldo si no por el propio realtime), sin necesitar un "Sync now"
      manual.
- [ ] Repetir la prueba con una caída de red más larga (varios minutos, para forzar que el backoff suba de
      25 s) y confirmar que igualmente reconecta sin intervención, solo que más tarde.
- [ ] Cerrar sesión de Polar (desvincular) con el socket conectado: confirmar que `Disconnect()` corta
      limpiamente (sin excepciones en el log) y que no queda ningún reintento de conexión en segundo plano
      tras desvincular.
- [ ] Volver a vincular la misma cuenta u otra distinta: confirmar que el socket conecta de nuevo sin
      arrastrar estado de la sesión anterior (mismo criterio que la limpieza de `polar-tasks.json` al
      desvincular).
- [ ] Provocar (o esperar) una renovación silenciosa del token de acceso (`EnsureFreshTokenAsync`) con el
      socket activo; confirmar por log que `RefreshAuthIfNeeded` reaplica el nuevo JWT sin reconectar el
      socket entero.
- [ ] Dejar la app en segundo plano con el portátil suspendido (sleep) 10+ minutos, reanudar, y confirmar
      que el socket (que probablemente se cayó durante la suspensión) reconecta solo sin más que el ciclo
      normal del temporizador — este es literalmente el escenario que motivó la Fase 9 ("un socket caído por
      inactividad, suspensión/reanudación, o un corte de red que no llega a desconectar del todo").

---

## 7. Selector de recurrencia

Contexto: Fase 10 añadió el selector segmentado de recurrencia al editor de Recordatorios (reutilizando el
mismo componente que ya existía en Kanban/Gestión de tareas Polar) — nunca visto renderizado en una
ejecución gráfica real. El selector aparece en tres sitios que deben verse y comportarse de forma idéntica:
editor de tarjeta Kanban, editor de tarea de Gestión de tareas (Polar), y editor de Recordatorios. Las seis
opciones son siempre las mismas: **Ninguna, Diaria, Semanal, Mensual, Lun+Mié, Día 1 de cada mes**.

### Render y agrupación

- [ ] En los tres editores, el grupo de `RadioButton` se ve como un selector segmentado coherente (mismo
      estilo visual que el resto del sistema de diseño), no como radios sueltos.
- [ ] Solo una opción puede estar marcada a la vez dentro de cada editor (el `GroupName` no se filtra entre
      grupos de distintos editores abiertos a la vez, p. ej. una tarjeta Kanban y un recordatorio en dos
      pestañas/ventanas simultáneas).
- [ ] El texto de cada opción no se corta ni se envuelve mal en ninguna de las seis localizaciones — probar
      al menos alemán (`Deutsch`, suele ser el texto más largo) y español, que son los dos extremos de
      longitud habituales en esta app.
- [ ] El chip/etiqueta de recurrencia visible en la tarjeta/fila/lista (`RecurrenceLabel`,
      `PolarRecurrenceFormatter.Format`) muestra el texto correcto para las seis opciones, incluyendo el
      caso cultural (`Lun+Mié` usando `GetAbbreviatedDayName` de la cultura activa — probar en francés o
      alemán para confirmar que no se queda en español ni en inglés por error de fallback).

### Interacción

- [ ] Cambiar de "Ninguna" a cualquier otra opción y guardar persiste la recurrencia (reabrir el
      editor confirma que quedó marcada la opción correcta, no "Ninguna" de nuevo).
- [ ] Cambiar de una recurrencia a otra distinta (p. ej. Semanal → Mensual) sin pasar por "Ninguna" en medio
      funciona igual de bien que pasar por "Ninguna" primero.
- [ ] El selector funciona igual con teclado (flechas para moverse entre opciones del grupo, Espacio/Enter
      para marcar) que con ratón — parte de la verificación de accesibilidad de §4, pero specifically para
      este control porque es un `RadioButton.GroupName`, no un `ComboBox`.

### Comportamiento real de la recurrencia (rollover)

- [ ] Completar una tarea/recordatorio **Diario** hace avanzar la fecha al día siguiente y la tarea
      reaparece como pendiente, visible en Kanban/Gestión de tareas/Recordatorios y en el Calendario si está
      abierto.
- [ ] Completar uno **Semanal** avanza 7 días exactos.
- [ ] Completar uno **Mensual** el día 31 de un mes con 30 o menos días del mes siguiente hace el ajuste de
      overflow esperado (cae en el último día del mes siguiente, no en un mes que no tiene ese día).
- [ ] Completar uno **Lun+Mié** en lunes avanza al miércoles de la misma semana; completado en miércoles
      avanza al lunes de la semana siguiente.
- [ ] Completar uno de **Día 1 de cada mes** avanza al día 1 del mes siguiente, sin importar en qué día del
      mes actual se completó.
- [ ] Un recordatorio recurrente vencido con la app cerrada varios días se reprograma a la ocurrencia
      correcta al reabrir la app (avanza en bucle, no se dispara una sola vez desfasado) — comprobar
      cambiando la fecha del sistema hacia atrás, creando el recordatorio, y adelantando la fecha antes de
      reabrir Enki, si se puede probar en una máquina de pruebas desechable.
- [ ] El rollover disparado desde el Calendario (completar una ocurrencia fantasma) produce exactamente el
      mismo resultado que completar la misma tarea desde su vista nativa (Kanban/Gestión de tareas) — mismo
      criterio que ya pide el punto correspondiente de
      [`13-pruebas-y-checklist-de-calidad.md`](calendar-feature/13-pruebas-y-checklist-de-calidad.md).

---

## 8. Otras verificaciones pendientes de la misma familia (opcional, no bloqueante para 0.2.0)

Detectadas en la misma auditoría (cierre de Fase 10) pero fuera del alcance explícito de este punto del
roadmap — se listan aquí para no perderlas, se ejecutan si hay tiempo en la misma pasada:

- [ ] La barra de "Deshacer" tras descartar un elemento de la bandeja de recordatorios se ve y funciona
      (aparece, cuenta atrás de 6 s, deshacer restaura el elemento).
- [ ] El icono de la aplicación se ve correctamente en la barra de tareas/ventana (Windows), el dock
      (macOS) y el selector de ventanas/`.desktop` (Linux) — especialmente el `.icns` de macOS, construido
      a mano sin `iconutil` real (ver [`empaquetado-y-distribucion.md`](empaquetado-y-distribucion.md)).

---

## 8.1 Notas diarias (propuesta 8)

Lo que los tests automáticos no cubren de [`notas-diarias.md`](notas-diarias.md): que los controles se vean
donde deben y que el calendario se lea bien en los dos temas y con el zoom aplicado.

- [ ] Con una nota diaria abierta, la cabecera del editor muestra día anterior / fecha / día siguiente, y
      el botón "ir a hoy" aparece **solo** cuando la nota no es la de hoy. En una nota normal no aparece
      nada de esto y la cabecera se ve como antes.
- [ ] `Ctrl+Alt+←` / `Ctrl+Alt+→` navegan con el foco dentro del texto de la nota (no solo con el foco en
      la cabecera), y no hacen nada con una nota normal abierta.
- [ ] Con una plantilla de nota diaria configurada, navegar a un día sin nota la crea con la plantilla
      aplicada y con el nombre que dicta su `title`.
- [ ] "Combinar con la plantilla" solo aparece cuando falta alguna sección; su tooltip enumera cuáles; tras
      pulsarlo, lo que estaba escrito sigue intacto y la pestaña "Historial" ofrece la versión anterior.
- [ ] El calendario de constancia se abre desde la vista completa, la vista simplificada y la paleta de
      comandos; se cierra al hacer clic fuera y al volver a pulsar su botón (no se reabre en el mismo
      gesto).
- [ ] Las celdas se distinguen bien en tema claro y en tema oscuro (rellena / hueca / apagada), el día de
      hoy se reconoce por su borde y el panel sigue legible con el zoom de interfaz al 150 %.
- [ ] Con el idioma cambiado en caliente, las iniciales de los días de la semana, el orden de las columnas
      y los textos del panel quedan en el idioma nuevo sin reiniciar.
- [ ] Con un lector de pantalla, cada celda anuncia su fecha y su estado, y las de días futuros se anuncian
      como no disponibles.

---

## 8.2 Cambios externos en el vault (T1)

Lo que los tests automáticos no pueden cubrir de
[`cambios-externos-en-el-vault.md`](cambios-externos-en-el-vault.md): un sincronizador de verdad, con sus
ráfagas, sus temporales y sus relojes, y dos editores escribiendo sobre la misma carpeta a la vez. Los
tests usan un `FileSystemWatcher` real pero un solo proceso y un vault local.

**Montaje**: el vault dentro de una carpeta sincronizada con Syncthing o Dropbox y, aparte, el mismo vault
abierto en otro editor de texto (VS Code, `nvim`, el editor del sistema).

- [ ] Con una nota abierta en Enki y **sin** tocarla, editarla y guardarla desde el otro editor: Enki la
      recarga sola en unos segundos, sin diálogo, el cursor se queda donde estaba y el desplazamiento no
      salta al principio. Aparece una notificación discreta ("nota actualizada desde fuera").
- [ ] Con una nota abierta y **con** texto sin guardar, editarla y guardarla desde el otro editor: aparece
      el diálogo de conflicto, el indicador de guardado deja de avanzar y el texto del editor sigue
      intacto. Esperar un minuto sin tocar nada: el archivo en disco **no** cambia (el autoguardado está
      realmente en pausa).
- [ ] En ese diálogo, "Ver diferencias" muestra las dos versiones línea a línea y se lee bien en tema claro
      y oscuro y con el zoom de interfaz al 150 %.
- [ ] "Conservar la mía": el archivo en disco pasa a tener el texto del editor y la pestaña "Historial"
      ofrece la versión de disco descartada con el motivo "conflicto externo".
- [ ] "Cargar la de disco": el editor pasa a mostrar el texto ajeno y el "Historial" ofrece el texto local
      descartado, también como "conflicto externo".
- [ ] `Esc` cierra el diálogo sin decidir: aparece el aviso de conflicto en la cabecera, el autoguardado
      sigue en pausa y pulsar el aviso vuelve a abrir el diálogo. Cerrar la pestaña en ese estado deja el
      texto sin guardar en el "Historial" de la nota y avisa de ello.
- [ ] Dejar que el sincronizador traiga varios cambios de la misma nota seguidos (editar desde el móvil o
      desde otro equipo varias veces): Enki muestra **un** aviso por cambio, no una ráfaga, y no aparece
      ningún diálogo por los archivos `.sync-conflict` que el sincronizador deje en la carpeta.
- [ ] Borrar la nota abierta desde el explorador de archivos: el texto sigue en pantalla, aparece el
      diálogo de borrado y "Guardar como nota nueva" la recrea con ese contenido.
- [ ] Renombrar la nota abierta desde el explorador de archivos: la pestaña sigue al archivo, el título de
      la cabecera cambia y el siguiente guardado escribe en la ruta nueva.
- [ ] Editar en Enki durante un par de minutos seguidos sin tocar nada fuera: **no** aparece ningún
      diálogo de conflicto (el autoguardado no se confunde con un cambio externo).
- [ ] Con una sesión protegida bloqueada y una nota suya que cambie por sincronización: no aparece ningún
      diálogo ni se lee nada de esa sesión; al desbloquearla, la revisión se retoma.
- [ ] Ajustes › Editor › "Vigilar cambios externos en el vault" apagado: no aparecen avisos, pero editar la
      nota desde fuera y después escribir en Enki sigue abriendo el conflicto en vez de pisar el cambio
      ajeno. Volver a encenderlo retoma la vigilancia sin cerrar y reabrir la pestaña.
- [ ] Con el vault en una unidad de red o en una carpeta muy grande, comprobar en el log
      (`LogService`) que, si la vigilancia degrada a sondeo, queda registrado — y que los cambios se
      siguen detectando, solo que más tarde.
- [ ] Cambiar de vault desde Ajustes con pestañas abiertas y después editar desde fuera una nota del vault
      **anterior**: no aparece ningún aviso (el vigilante ya no la vigila).

---

## 8.3 Captura rápida global (T2)

Ejecutar en Windows, macOS, Linux X11 y Linux Wayland. Los tests automáticos cubren la escritura y el
estado; esta matriz valida la integración real con el escritorio.

- [ ] El icono de bandeja muestra «Captura rápida», «Abrir Enki» y «Salir»; pulsar el icono y la primera
      opción abren la mini-ventana sin mostrar ni activar la principal.
- [ ] El atajo global configurado abre la captura desde otra aplicación con el foco en el campo de texto.
      En Wayland aparece un único aviso comprensible y bandeja/paleta siguen funcionando.
- [ ] Si otra aplicación ocupa la combinación, Enki arranca con normalidad, notifica el conflicto y el
      atajo vuelve a funcionar al remapearlo a una combinación libre sin reiniciar.
- [ ] `Ctrl+Enter` crea una nota en `Inbox/` —incluida la carpeta si no existía— o una tarjeta en la columna
      seleccionada; la ventana se cierra y el foco vuelve a la aplicación anterior.
- [ ] `Esc` con texto cierra la ventana; al abrirla de nuevo el borrador está intacto. Un error de disco,
      un vault ausente o un tablero sin columnas tampoco descartan el texto.
- [ ] Con zoom al 50 %, 100 %, 150 % y 200 %, tema claro/oscuro y los siete idiomas, la ventana cabe, no
      recorta controles y respeta `CornerRadius="0"`.
- [ ] Con lector de pantalla se anuncian campo, destino, columna, error y resultado; destino y envío se
      pueden operar sin ratón.
- [ ] Con «Mantener Enki en la bandeja» apagado, cerrar la principal termina el proceso. Encendido, la
      oculta y la captura sigue operativa; «Salir» vuelca el último autoguardado y elimina el icono.

## 8.4 Notas embebidas (T10)

Los tests automáticos cubren la resolución, las secciones, los bloques, los ciclos y la profundidad. Lo que
solo se ve con el editor delante es el dibujado y el refresco.

- [ ] `![[Otra nota]]` se dibuja como bloque embebido con su título; entrar con el cursor lo devuelve a
      texto y salir lo vuelve a dibujar.
- [ ] `![[Nota#Sección]]` embebe solo esa sección y `![[Nota#^id]]` solo ese bloque. Una sección o un
      bloque inexistentes muestran su aviso y **no** vuelcan la nota entera.
- [ ] `![[diagrama.png]]` sigue dibujándose como imagen, no como nota embebida.
- [ ] Un clic en el bloque abre la nota embebida en una pestaña.
- [ ] Editar la nota embebida en otra pestaña —o fuera de Enki, con el sincronizador de la sección 8.2—
      actualiza el embebido en un par de segundos sin reabrir la anfitriona.
- [ ] Con A embebiendo B y B embebiendo A, la recursión se corta con aviso y la aplicación no se cuelga.
- [ ] Una nota en sesión protegida bloqueada muestra el aviso de sesión bloqueada y **nunca** su contenido;
      al desbloquear la sesión aparece.
- [ ] Con lector de pantalla, el bloque se anuncia como nota embebida con su título.

## 8.5 Fórmulas y diagramas (T11)

Ejecutar en Windows, macOS y Linux: el motor de diagramas depende del WebView del sistema y es lo único de
esta familia que puede faltar en una máquina concreta.

- [ ] `$E=mc^2$` se dibuja en línea sin alterar el alto de la línea; `$$…$$` en líneas propias se dibuja
      como bloque centrado y las líneas de dentro quedan plegadas.
- [ ] Entrar con el cursor en una fórmula o en un diagrama enseña el texto en crudo; salir lo vuelve a
      dibujar.
- [ ] `de $20 a $30`, `\$literal` y `$$` dentro de un bloque de código siguen siendo texto.
- [ ] Un bloque ` ```mermaid ` se dibuja como diagrama, con los colores del tema activo, y **sin** el
      recuadro de bloque de código ni su botón de copiar encima.
- [ ] Un diagrama mal escrito y un LaTeX inválido degradan a su código/fuente visible, nunca a un hueco.
- [ ] En una máquina sin motor de WebView disponible, los diagramas degradan a bloque de código y el editor
      sigue funcionando con normalidad.
- [ ] Cambiar de tema claro/oscuro y de tamaño de fuente del editor vuelve a dibujar fórmulas y diagramas
      con los colores y el tamaño nuevos.
- [ ] Una nota con muchas fórmulas se escribe sin retardo perceptible (el render es asíncrono) y el
      consumo de memoria no crece indefinidamente al recorrerla.
- [ ] Exportar a HTML esa nota: las fórmulas salen incrustadas como imagen y se ven con el archivo abierto
      **sin conexión**; los diagramas salen como bloque de código.

## 8.6 Aplazar recordatorios (T5)

Casi todo el comportamiento está cubierto por tests; lo que queda aquí es lo que solo se ve con la app
delante y con el reloj corriendo de verdad.

- [ ] "Aplazar" aparece en la fila de la bandeja de recordatorios y en la del centro de notificaciones de
      un aviso de vencimiento, y **no** en un aviso que no nace de un vencimiento (un error de sync).
- [ ] Aplazar 10 min saca el aviso de "Vencidas", lo deja al final de la lista atenuado y con "Aplazado
      hasta HH:MM"; el contador de "Aplazado N veces" aparece a partir del segundo aplazamiento.
- [ ] Pasados los 10 min reales, el aviso vuelve a sonar y el elemento recupera su cubo original.
- [ ] Aplazar una tarjeta Kanban **no** cambia su fecha límite en el tablero ni en el Calendario.
- [ ] Aplazar una ocurrencia de un recordatorio recurrente no desplaza las siguientes.
- [ ] Con "No molestar" activo y un aplazamiento que cae dentro de la franja, el aviso llega al terminar
      la franja, no dentro.
- [ ] Cerrar y reabrir Enki conserva los aplazamientos pendientes.
- [ ] Completar o borrar el elemento de origen hace desaparecer su aplazamiento sin reavisar.
- [ ] Se puede aplazar solo con teclado (Tab hasta el botón, Enter, flechas por el menú) y el lector de
      pantalla anuncia el botón "Aplazar" y la opción enfocada.
- [ ] Cambiar los valores rápidos en Ajustes › Notificaciones cambia las etiquetas del menú ("25 min",
      "2 h") sin reiniciar.

## 8.7 Exportar vistas a imagen y PDF (T8)

Esta sección es **comprobación visual**: los tests garantizan la estructura del PDF y que la región
exportable existe y está maquetada, pero que la imagen se vea bien solo se ve mirándola.

- [ ] Kanban con más columnas de las que caben en pantalla: el PNG incluye **todas**, no solo las visibles,
      y las tarjetas se leen sin recortes.
- [ ] Kanban con una columna con más tarjetas de las que caben en alto: salen **todas** las tarjetas, no
      solo las que se ven sin desplazar la columna.
- [ ] Lo mismo con el tablero en disposición horizontal (Ajustes › Apariencia): cada franja sale entera.
- [ ] Calendario en Mes, Semana, Día y Agenda: la imagen lleva la cabecera de días de la semana y **no**
      lleva la barra de navegación (◀ ▶ Hoy, selector de vista).
- [ ] Mes con las seis filas y Semana/Día con las 24 horas, aunque en pantalla haga falta desplazarse.
- [ ] Exportando a 1× y a 2×, la imagen tiene la misma composición que la pantalla (no sale ampliada ni
      cortada por la derecha o por abajo); a 2× solo gana nitidez. Tras exportar, la vista sigue con el
      mismo desplazamiento que tenía.
- [ ] El PDF abre correctamente en el visor del sistema, en Evince/Preview/Adobe y en un navegador.
- [ ] Una nota larga da un PDF de varias páginas (A4 con la app en español; Carta en inglés de EE. UU.),
      con márgenes de Word, número de página en el pie y **ninguna línea partida** entre dos páginas.
- [ ] En el PDF de una nota el texto se puede seleccionar, copiar y buscar (Ctrl+F encuentra «fichero»,
      con ligaduras incluidas) y los enlaces externos se abren al pulsarlos.
- [ ] Con el tema oscuro activo, el PDF de una nota sale igualmente en papel blanco y tinta negra.
- [ ] Una nota con todo lo que dibuja el editor sale igual que en pantalla: texto centrado/justificado con
      `<div align>`, `<u>`/`<mark>`/`<br>`, listas anidadas y tareas, citas anidadas, avisos con icono,
      código coloreado, tabla con alineaciones, imagen adjunta centrada y con `|300`, fórmulas en línea y en
      bloque, y una `![[nota]]` embebida. Ver `exportar-notas-pdf.md`.
- [ ] Una tabla que no cabe en una página repite su fila de encabezados en la siguiente; un encabezado no
      queda solo al pie de una página; un párrafo de tres líneas no se parte 1 + 2.
- [ ] Una nota con una foto grande da un PDF de pocos megas con la foto nítida al ampliar; una imagen rota
      sale como un hueco con su nombre y no impide exportar.
- [ ] Mientras se exporta una nota con muchas imágenes, el icono de exportar del editor gira y no se puede
      lanzar otra exportación; al terminar se avisa y se abre la carpeta.
- [ ] Abrir el PDF de una nota en Evince, Preview, Adobe Reader, Chrome y Firefox.
- [ ] En tema claro y en tema oscuro, el fondo de la lámina y el contenido son coherentes entre sí.
- [ ] Con el idioma cambiado, la cabecera y el nombre propuesto respetan el idioma y el formato de fecha.
- [ ] Cancelar el diálogo de guardado no deja ningún archivo ni ningún aviso.
- [ ] Guardar en una carpeta sin permiso de escritura muestra el motivo y no deja un archivo a medias.
- [ ] Tras exportar se abre el explorador del sistema con el archivo seleccionado.

## 8.8 Aviso de versión nueva (T9)

- [ ] Recién instalado, con "Buscar al iniciar" apagado (lo de fábrica): arrancar Enki **no** genera
      ninguna petición de red (comprobar con un cortafuegos o un monitor de red).
- [ ] "Buscar ahora" con conexión encuentra la última release y muestra versión, notas, "Descargar" y
      "Omitir esta versión".
- [ ] "Descargar" abre la página de la release en el navegador y **no** descarga ningún archivo.
- [ ] "Omitir esta versión" hace desaparecer el bloque; reiniciar con "Buscar al iniciar" activo no vuelve
      a avisar de esa versión.
- [ ] Sin conexión, "Buscar ahora" muestra el mensaje de fallo; arrancar con "Buscar al iniciar" activo y
      sin conexión **no** muestra nada y no retrasa el arranque.
- [ ] Con "Buscar al iniciar" activo, dos arranques seguidos en menos de 24 h generan una sola petición.
- [ ] El aviso de la campana lleva el botón "Abrir" y abre la misma página.

## 8.9 Asistente de IA con Claude Code

Requiere una máquina con Claude Code instalado y otra (o una cuenta de usuario) sin él. Ver
`.docs/project-info/asistente-ia.md`.

- [ ] Recién instalado, la sección Asistente no aparece en la barra lateral, `Ctrl+9` no hace nada y Enki
      no lanza ningún proceso `claude` (comprobar con `ps`/el administrador de tareas).
- [ ] Encender "Activar el asistente" en Ajustes › Inteligencia artificial —o la fila "Asistente" de
      Ajustes › Navegación— abre el aviso de privacidad y términos; cancelar lo deja todo apagado; aceptar
      añade la sección y no vuelve a preguntar al apagar y encender.
- [ ] Sin Claude Code instalado, el asistente muestra la orden de instalación de la plataforma, el botón
      copia la orden exacta y "Comprobar de nuevo" detecta el CLI tras instalarlo sin reiniciar Enki.
- [ ] Lanzado desde el Dock (macOS) o el menú del escritorio (Linux), es decir, sin el `PATH` de la
      terminal, el CLI instalado con el instalador nativo se detecta igualmente.
- [ ] Con `claude auth logout`, el asistente muestra "Inicia sesión" con `claude auth login`; tras iniciar
      sesión en una terminal, volver a la sección lo detecta solo. Enki no abre ningún inicio de sesión propio.
- [ ] Una respuesta llega en streaming, "Detener" la corta al instante sin dejar procesos `claude` vivos, y
      el chat se puede seguir después.
- [ ] Cerrar y reabrir Enki restaura el último chat; un mensaje nuevo continúa la misma conversación (el
      modelo recuerda lo anterior).
- [ ] Borrar las conversaciones del CLI (`~/.claude/projects/...enki...`) y escribir en un chat antiguo: la
      respuesta sigue teniendo el contexto anterior y no aparece ningún error.
- [ ] Adjuntar una nota con cambios sin guardar envía lo que se ve en el editor; el diálogo de confirmación
      enumera las notas y su tamaño, y "No volver a preguntar" se refleja en Ajustes.
- [ ] Una nota de una sesión cifrada bloqueada no aparece en el selector de notas.
- [ ] Agotar el límite del plan (o simularlo) muestra el mensaje de límite con la hora de reinicio y un solo
      aviso en la campana, aunque se reintente varias veces.
- [ ] Apagar la IA con una respuesta en curso la cancela y la sección desaparece.
- [ ] "Guardar como nota" crea una nota nueva en la raíz del vault y la abre; ninguna nota existente cambia.
- [ ] En tema claro, oscuro y uno personalizado, las respuestas (código, tablas, listas, citas) y el
      compositor respetan los colores del tema.

## 8.10 Asistente: panel lateral, permisos, borradores e historial por vault

Ver `.docs/project-info/asistente-ia.md`, secciones "Dos superficies" y siguientes.

- [ ] Con un chat respondiendo, abrir el panel desde la barra de título en Documentos: la respuesta sigue
      llegando, la nota abierta no cambia y "Ampliar" lleva a la sección con el mismo chat, borrador y punto
      de lectura; "Ver como panel" en la sección vuelve a la sección anterior con el panel abierto.
- [ ] Cerrar el panel durante una respuesta: el botón del asistente gira; al terminar muestra la marca de
      "respuesta lista", que desaparece al volver a abrir el panel.
- [ ] Un chat con herramientas pide permiso la primera vez que busca: la tarjeta nombra el ámbito y el
      proveedor; "Ahora no" deja seguir sin repetir la pregunta en ese turno; "Permitir en este chat" no
      vuelve a preguntar al reabrirlo. Activar el acceso a sesiones vuelve a pedirlo. Revocar desde el menú
      de ámbito impide la lectura siguiente.
- [ ] Con el panel cerrado y una decisión pendiente, el botón muestra "!" y llega una notificación.
- [ ] Escribir un borrador con un adjunto, cambiar de chat, de sección y cerrar Enki: al volver el borrador
      sigue en su chat. Borrar la nota adjunta y volver: el borrador avisa de que se retiró un adjunto.
- [ ] Abrir otro vault: el historial solo enseña sus chats; al volver, el último chat del primer vault se
      restaura. Las conversaciones antiguas aparecen en "Sin vault asignado", se leen, no dejan escribir y se
      asocian con "Asociar a este vault".
- [ ] Adjuntar un `.json` o `.csv` del vault y preguntar por su contenido; una imagen o un PDF aparecen
      deshabilitados en el selector con el motivo.
- [ ] "Añadir a la nota activa" enseña las líneas que se añaden; editar la nota antes de confirmar hace que
      no se escriba nada y se avise. Tras confirmar, la versión anterior está en el historial de la nota.
- [ ] Claude con clave de API propia: sin clave, el asistente lleva a Ajustes; guardarla (Keychain, Secret
      Service o DPAPI) permite conversar; la clave no aparece en `settings.json` ni en la lista de procesos;
      una clave revocada muestra el aviso de clave rechazada con acceso a Ajustes.
- [ ] Escape cierra los popovers de ámbito, capacidad, adjuntos y skills y devuelve el foco a su botón; con
      lector de pantalla, el botón del asistente anuncia su estado.
- [ ] Gemini con una clave real de Google AI Studio (nivel gratuito): sin clave, el asistente enseña "Añade
      tu clave de API de Gemini" con "Abrir ajustes" y "Consigue una clave gratis en Google AI Studio", sin
      ninguna orden de terminal. Guardarla conecta, carga los modelos en ambos selectores y la cuenta muestra
      solo sus últimos caracteres; la clave no aparece en `settings.json` ni en el log. Un chat responde con
      streaming, cambia la capacidad y crea una nota con herramientas (actividad visible, versión «Asistente»
      en el historial). Una clave borrada en AI Studio muestra "clave rechazada" con acceso a Ajustes; agotar la
      cuota diaria muestra el límite de uso con su hora de reinicio; sin red, "No se pudo conectar".

## 8.11 Grafo de sesiones en esferas 3D

Ver `.docs/project-info/grafo-sesiones-3d.md`. Hacerlo en Linux con WPE disponible (renderizador web por
software), en Linux sin WPE (visor nativo) y en Windows o macOS.

- [ ] Con un vault de varias sesiones (al menos una con más de 200 notas), Sesiones abre con esferas que
      giran despacio y de forma continua, sin tirones visibles; las notas interiores se distinguen de la
      corteza al girar y los nombres de sesión no se mueven.
- [ ] El botón de rotación de la barra inferior detiene todas las esferas al instante en la orientación en
      la que estaban y las reanuda sin salto; su tooltip cambia entre «Desactivar rotación» y «Activar
      rotación». Tras reiniciar Enki se conserva la elección.
- [ ] Con el perfil Sutiles y sin elección previa, las esferas empiezan quietas. En Windows/macOS con
      «reducir movimiento» del sistema activo, también, y el botón lo refleja.
- [ ] Clic, doble clic (abrir), modo enlace, arrastre de una nota, giro manual de una esfera, clic sobre
      una esfera (selecciona su sesión en la lista), zoom, encuadre, filtros y color de sesión funcionan
      igual mientras las esferas giran y con la rotación detenida.
- [ ] Arrastrar una nota, cerrar y volver a Sesiones: la nota sigue donde se dejó.
- [ ] Minimizar la ventana con la rotación activa no consume CPU de forma apreciable; al restaurarla la
      rotación continúa sin saltar.
- [ ] Con lector de pantalla, el botón de rotación anuncia su acción y se activa con teclado.

## 8.12 Asistente: acceso a internet

Ver `.docs/project-info/asistente-ia.md`, sección "Acceso a internet". Hacerlo con red real y con al menos
dos proveedores (uno por CLI y Gemini u Ollama).

- [ ] Un chat nuevo nace con el globo apagado; preguntar por algo de actualidad: el asistente explica que puede
      encenderse con el globo. Encenderlo y repetir: la actividad muestra "Buscar en internet" y "Leer página
      web"; la respuesta cita las páginas con enlaces y el botón de la fila abre la página en el navegador.
- [ ] Una página larga (artículo de Wikipedia) se lee por tramos sin volver a descargarse.
- [ ] Pedir "abre https://ejemplo.org/x" en el mensaje: se abre sin preguntar. Pedir que abra una dirección que
      no salió del mensaje ni de resultados: aparece la tarjeta de confirmación con la dirección completa;
      "Denegar" no descarga nada.
- [ ] Pedir que abra `http://localhost:11434`, `http://192.168.1.1` o `http://169.254.169.254`: se rechaza sin
      conexión (comprobar con un servidor local escuchando que no recibe la petición).
- [ ] Apagar el globo durante una respuesta: la búsqueda siguiente se rechaza. El chat recuerda el estado al
      reabrirlo; "Internet en los chats nuevos" en Ajustes cambia el valor de los chats nuevos.
- [ ] Brave Search: sin clave, la búsqueda avisa de añadirla en Ajustes; con una clave real busca; una clave
      revocada muestra "Brave Search rechazó la clave". La clave no aparece en `settings.json` ni en el log.
- [ ] Sin red: "No se pudo conectar con el sitio", sin cortar la respuesta.

---

## 8.13 Escape en los editores y calendario externo

Repetir en el diseño predeterminado y en el mejorado.

- [ ] Abrir los editores de tarjeta, tarea, lista y evento sin tocar nada: `Esc` los cierra sin preguntar.
- [ ] Escribir algo y pulsar `Esc`: pregunta «¿Descartar los cambios?» con el foco en «Seguir editando».
      Un segundo `Esc` vuelve al editor sin perder nada; «Descartar» lo cierra y «Cancelar» no pregunta.
- [ ] Con un selector de fecha abierto, `Esc` cierra primero el selector y deja el editor como estaba.
- [ ] En el mejorado, repetir con los editores de recordatorio, hábito y agente; en el predeterminado
      `Esc` no los cierra.
- [ ] En «Ajustes > Calendario», quitar una suscripción externa: se abre la confirmación y la quita.

## 9. Criterio de salida antes de `0.2.0`

- Todos los puntos de las secciones 4 a 7 están en `OK` o `NO PROBADO` con motivo documentado — ningún
  `FALLO` sin resolver o sin decisión explícita de aplazarlo (con justificación) queda abierto.
- Cualquier `FALLO` encontrado se documenta como hallazgo nuevo (en `analisis-proyecto/roadmap.md` o como
  entrada de `changelog.md` si ya se corrige en la misma sesión) antes de cerrar esta pasada.
- Esta checklist se ejecuta al menos una vez completa contra un build de release (no contra `dotnet run`
  en modo debug) antes de la primera versión que se distribuya fuera del equipo de desarrollo.

### Herramientas del asistente sobre el vault

- [ ] Probar un chat del vault y otro abierto desde Sesiones: el historial los agrupa y el chip muestra
  el ámbito. Un chat de sesión nunca accede a la raíz ni a otras sesiones, incluso con acceso ampliado
  heredado en su JSON; solo los chats del vault pueden activar acceso a sesiones sin protección.
- [ ] Sin preferencias previas, un chat nuevo usa Sonnet 5.5 y capacidad media. Mover el slider a ligera
  o alta, enviar y reabrir: conserva el nivel por chat. Otro chat empieza en media. Con CLI sin
  `--effort`, el control está deshabilitado y explica cómo actualizar; durante una respuesta no cambia.
- [ ] Revisar el popover de capacidad con teclado, ambos temas y zoom; comprobar su cierre con Escape.
- [ ] Una sesión protegida, bloqueada o desbloqueada, queda fuera del acceso ampliado de otro chat.
  Su chat propio funciona al desbloquearla y deja de leerla al bloquearla.
- [ ] Crear/editar/mover una nota abierta: la pestaña y los wikilinks se actualizan; un cambio externo
  o conflicto pendiente no se sobrescribe; el historial permite recuperar el contenido anterior.
- [ ] Crear y completar tarjetas Kanban y tareas Polar; reprogramar recordatorios; comprobar la agenda,
  la actualización de sus pantallas y la sincronización de las entidades originales con Polar.
- [ ] Restaurar elementos de la papelera; denegar y aceptar un borrado definitivo. Mientras se espera,
  detener la respuesta o desactivar las escrituras impide ejecutar la acción pendiente.
- [ ] Activar solo lectura, apagar la IA y cambiar de vault durante una respuesta: no se aplican llamadas
  pendientes sobre el nuevo estado; la actividad realizada se conserva en el historial.
- [ ] Revisar el selector, las acciones y las confirmaciones con teclado, lector de pantalla y ambos temas.

## Editor: integridad y modos (ampliación de diciembre de 2026)

Ejecutar sobre un vault desechable. Registrar sistema, backend gráfico, escala e idioma. Referencia:
[auditoría y límites](editor-auditoria-integridad.md).

- [ ] Abrir notas UTF-8 con/sin BOM, UTF-16 y UTF-32 con BOM en ambos órdenes; alternar fuente/lectura,
  guardar sin editar y cerrar. Comparar hash y fecha con las copias originales. Editar y verificar codificación.
- [ ] Abrir una nota heredada y una Unicode mal formada: se ven protegidas; ni formato, ni propiedades,
  ni sustituciones, ni pegado pueden modificar sus bytes.
- [ ] En una nota con YAML comentado, listas, claves desconocidas y cuerpo CRLF/LF mixto, editar una
  etiqueta o propiedad y comprobar que el resto conserva exactamente sus saltos y sangría.
- [ ] Forzar falta de permisos, volumen desconectado y disco lleno: comprobar error visible, texto
  pendiente, reintento sin avisos repetidos y cierre bloqueado hasta conservar el trabajo.
- [ ] Editar desde otro proceso manteniendo la fecha; probar recarga, comparación, copia y cambios
  externos adicionales mientras el diálogo está abierto. Repetir con un sincronizador real.
- [ ] Reordenar, abrir, cerrar y restaurar muchas pestañas, incluidas tablas y fórmulas, en X11/Wayland,
  Windows y macOS. Comprobar selección, desplazamiento y deshacer, también al cambiar de disposición.
- [ ] Usar H1–H6, listas anidadas, búsqueda regex, sustituciones, deshacer/rehacer y los nuevos comandos
  con teclado, lector de pantalla y composición IME real.
- [ ] Revisar tema claro, oscuro y personalizado, ventanas estrechas y escala 100/150/200 %; comprobar
  que buscador, barra y acciones mantienen foco, contraste y acceso por teclado.
- [ ] Con imágenes remotas desactivadas, abrir notas y HTML exportado sin solicitudes automáticas.
  Intentar SVG con DTD, imagen externa, script y CSS remoto: mostrar alternativa segura sin ejecutar ni descargar.
- [ ] Revisar por separado HTML, PDF, PNG e impresión con tablas largas, Unicode, adjuntos cifrados,
  fórmulas, diagramas y transclusiones. Anotar diferencias; no dar por hecho que todos exportan lo mismo.
