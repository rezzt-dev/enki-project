# Catálogo de ajustes de Enki y guía de implementación

Este documento recoge todo lo que se puede configurar en Enki y explica cómo implementar el mismo sistema de ajustes en cualquier otro programa, sea de escritorio, web o móvil, en el lenguaje que sea. Se puede copiar fuera del repositorio tal cual: no depende de ningún otro archivo para entenderse.

## Índice

1. [Cómo leer el catálogo](#1-cómo-leer-el-catálogo)
2. [Guía de implementación](#2-guía-de-implementación)
3. [Catálogo de ajustes](#3-catálogo-de-ajustes)
4. [Atajos de teclado](#4-atajos-de-teclado)
5. [Acciones de la pantalla de ajustes](#5-acciones-de-la-pantalla-de-ajustes)
6. [Estado persistido de la interfaz](#6-estado-persistido-de-la-interfaz)
7. [Claves internas que no son ajustes](#7-claves-internas-que-no-son-ajustes)
8. [Lista de comprobación](#8-lista-de-comprobación)

## 1. Cómo leer el catálogo

Cada tabla usa las mismas columnas.

**Clave.** Identificador técnico con el que Enki guarda el valor. Otro programa puede usarlo tal cual o adaptarlo a su convención (`editorFontSize`, `editor.font_size`), siempre que mantenga la correspondencia.

**Tipo.** `bool`, `int`, `double`, `string`, `enum`, `color` (hexadecimal de 6 dígitos), `lista`, `mapa` u `objeto`.

**Por defecto.** Valor de una instalación nueva. «—» significa sin valor.

**Ámbito.**

| Código | Significado |
| --- | --- |
| `V` | Por espacio de trabajo: viaja con la carpeta de datos del usuario (en Enki, el vault) |
| `I` | Por instalación: pertenece al equipo y no debe sincronizarse |

**Uso** (portabilidad a otros programas).

| Código | Significado | Qué hacer |
| --- | --- | --- |
| `G` | General: tiene sentido en casi cualquier programa | Implementar salvo motivo concreto |
| `C` | Condicional: exige que el programa tenga una capacidad concreta (editor, calendario, tablero…) | Implementar solo si la capacidad existe |
| `E` | Específico de Enki: depende de un módulo, servicio o concepto propio | No implementar salvo que el programa replique ese concepto |

## 2. Guía de implementación

### 2.1. Arquitectura

```
Manifiesto de ajustes  ──►  Pantalla de ajustes (generada o escrita a mano)
        │                              │
        ▼                              ▼
Valores por defecto  ──►  Servicio de ajustes  ──►  Evento «ajustes cambiados»  ──►  Módulos
                                  │
                                  ▼
                      JSON de instalación + JSON del espacio de trabajo
```

Cuatro piezas bastan:

1. **Manifiesto**: describe cada ajuste (clave, tipo, valor por defecto, límites, ámbito y etiquetas).
2. **Modelo de valores**: un objeto tipado con los valores por defecto ya puestos.
3. **Servicio de ajustes**: único punto que lee, valida, guarda, importa y exporta.
4. **Evento de cambio**: los módulos se suscriben y aplican el valor al momento, sin reiniciar.

### 2.2. Formato del manifiesto

Para que otro programa pueda declarar e intercambiar ajustes de forma homogénea, se recomienda este formato. Es una propuesta de intercambio: Enki no lee este manifiesto, sus ajustes están definidos en código.

```json
{
  "manifestVersion": 1,
  "application": "mi-programa",
  "settings": [
    {
      "key": "EditorFontSize",
      "category": "editor",
      "type": "double",
      "default": 14,
      "min": 12,
      "max": 20,
      "scope": "workspace",
      "portability": "conditional",
      "requires": ["editor-de-texto"],
      "label": { "es-ES": "Tamaño de fuente", "en-US": "Font size" },
      "description": { "es-ES": "Tamaño del texto en el editor." },
      "restartRequired": false
    },
    {
      "key": "KanbanBoardOrientation",
      "category": "kanban",
      "type": "enum",
      "values": ["Vertical", "Horizontal"],
      "default": "Vertical",
      "scope": "workspace",
      "portability": "conditional",
      "requires": ["tablero-kanban"],
      "label": { "es-ES": "Diseño de columnas" }
    }
  ]
}
```

| Campo | Obligatorio | Contenido |
| --- | --- | --- |
| `key` | Sí | Identificador único y estable; no se reutiliza ni se renombra sin migración |
| `category` | Sí | Sección de la pantalla de ajustes |
| `type` | Sí | `bool`, `int`, `double`, `string`, `enum`, `color`, `list`, `map`, `object` |
| `default` | Sí | Valor de fábrica (puede ser `null`) |
| `min`, `max`, `step` | No | Límites de los valores numéricos |
| `values` | Solo `enum` | Valores admitidos |
| `maxLength` | No | Longitud máxima de textos |
| `scope` | Sí | `installation` o `workspace` |
| `portability` | Sí | `general`, `conditional` o `app-specific` |
| `requires` | No | Capacidades necesarias |
| `dependsOn` | No | Condición para habilitarlo, p. ej. `{"key": "NotificationsEnabled", "equals": true}` |
| `sensitive` | No | `true` si va al almacén seguro y nunca al JSON |
| `label`, `description` | Sí / No | Textos por idioma |
| `restartRequired` | No | `true` si solo se aplica al reiniciar |

### 2.3. Archivo de valores

Los valores se guardan en un JSON plano, separado del manifiesto. Solo lo que el usuario puede cambiar; nunca secretos.

```json
{
  "Theme": "Dark",
  "EditorFontSize": 16,
  "EditorWordWrap": true,
  "KanbanBoardOrientation": "Horizontal",
  "ShortcutOverrides": { "editor.save": "Ctrl+Alt+S" }
}
```

Orden de resolución: valores por defecto ← archivo de instalación ← archivo del espacio de trabajo. Las claves de instalación se ignoran si aparecen en el archivo del espacio de trabajo.

En Enki, el archivo de instalación está en `%AppData%/Enki/settings.json` (`~/.config/Enki/` en Linux) y el del espacio de trabajo en `<vault>/.enki/settings.json`.

### 2.4. Reglas que hacen robusto el sistema

1. **Validar al leer, no solo en la interfaz.** Un archivo puede editarse a mano o venir de otra versión. Acota los números, sustituye los `NaN` y corrige las combinaciones imposibles (fin de jornada anterior al inicio). Un zoom a 0 dejaría la aplicación inutilizable.
2. **Enumerados desconocidos caen al valor por defecto**, sin lanzar errores.
3. **Claves ausentes toman el valor por defecto**, y las claves desconocidas se conservan al guardar para no borrar las de una versión más nueva.
4. **Escritura atómica** (archivo temporal y renombrado) y con bloqueo si puede haber dos instancias.
5. **Archivo corrupto**: haz una copia antes de restablecer y avisa al usuario.
6. **Secretos fuera del JSON**: tokens y claves de API van al almacén de credenciales del sistema operativo.
7. **Sobrescrituras, no copias**: para atajos, colores o nombres, guarda solo lo que difiere del valor de fábrica.
8. **Listas de ocultos en vez de visibles** para capas, grupos o secciones plegadas: así lo que se añada en el futuro aparece sin migración.
9. **Ocultar no es borrar**: desactivar un módulo conserva sus datos.
10. **Nada de red por defecto**: las funciones que conectan con terceros son de activación voluntaria.

### 2.5. Implementación de referencia

```python
import json, os, tempfile

def coerce(spec, value):
    """Devuelve un valor válido según el manifiesto o el valor por defecto."""
    default, kind = spec.get("default"), spec["type"]
    if kind == "bool":
        return value if isinstance(value, bool) else default
    if kind in ("int", "double"):
        if isinstance(value, bool) or not isinstance(value, (int, float)) or value != value:
            return default
        value = max(spec.get("min", value), min(spec.get("max", value), value))
        return int(value) if kind == "int" else value
    if kind == "enum":
        return value if value in spec["values"] else default
    if kind in ("string", "color"):
        return value[:spec.get("maxLength", len(value))] if isinstance(value, str) else default
    if kind == "list":
        return value if isinstance(value, list) else default
    return value if isinstance(value, dict) else default

def load(manifest, path):
    try:
        with open(path, encoding="utf-8") as file:
            stored = json.load(file)
    except FileNotFoundError:
        stored = {}
    except (OSError, ValueError):
        if os.path.exists(path):
            os.replace(path, path + ".corrupt")
        stored = {}
    stored = stored if isinstance(stored, dict) else {}
    for spec in manifest["settings"]:
        key = spec["key"]
        stored[key] = coerce(spec, stored.get(key, spec.get("default")))
    return stored  # conserva las claves desconocidas

def save(values, path):
    folder = os.path.dirname(path) or "."
    os.makedirs(folder, exist_ok=True)
    handle, temporary = tempfile.mkstemp(dir=folder)
    with os.fdopen(handle, "w", encoding="utf-8") as file:
        json.dump(values, file, ensure_ascii=False, indent=2)
    os.replace(temporary, path)
```

El mismo esquema se traslada a cualquier plataforma:

| Plataforma | Modelo | Persistencia | Notificación de cambios |
| --- | --- | --- | --- |
| .NET / Avalonia / WPF | Clase con propiedades | JSON en `AppData` | `event Action` o `INotifyPropertyChanged` |
| Electron / Tauri | Interfaz TypeScript | JSON en la carpeta de datos | IPC o emisor de eventos |
| Web | Interfaz TypeScript | `localStorage` o servidor | Almacén reactivo |
| Android / iOS | Data class / struct | DataStore / UserDefaults | Flow / Combine |

### 2.6. Pantalla de ajustes

- Agrupa por categoría, con un índice lateral y un buscador que filtre por etiqueta y descripción.
- Aplica y guarda al momento; no hace falta un botón «Guardar».
- Control según el tipo: interruptor (`bool`), botones de opción o desplegable (`enum`), deslizador o campo numérico (`int`, `double`), selector (`color`).
- Deshabilita los ajustes cuyo `dependsOn` no se cumpla y explica el motivo.
- Pide confirmación antes de restablecer, restaurar o borrar.
- Ofrece exportar, importar (con vista previa) y restablecer.

## 3. Catálogo de ajustes

### 3.1. Navegación y módulos

Cada módulo desactivado desaparece de la barra lateral, la paleta de comandos, la búsqueda global, el panel de inicio y los atajos. Sus datos se conservan. Al menos una sección debe seguir visible.

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Barra lateral expandida | `SidebarExpanded` | bool | `true` | | V | G |
| Orden de la lista principal | `SidebarMainSectionOrder` | lista | `[]` (orden de fábrica) | Claves de sección | V | G |
| Secciones fijadas abajo | `SidebarBottomSectionOrder` | lista | `[]` (orden de fábrica) | Máximo 3 | V | G |
| Nombres personalizados de sección | `SidebarSectionNames` | mapa | `{}` | Máximo 16 caracteres | V | G |
| Selector de espacio de trabajo | `VaultSwitcherEnabled` | bool | `true` | | V | C |
| Sección Inicio | `DashboardPanelEnabled` | bool | `true` | | V | C |
| Sección Calendario | `CalendarPanelEnabled` | bool | `true` | | V | C |
| Sección Kanban | `KanbanPanelEnabled` | bool | `true` | | V | C |
| Sección Documentos | `NotesPanelEnabled` | bool | `true` | | V | C |
| Sección Archivos | `FilesPanelEnabled` | bool | `true` | | V | C |
| Sección Sesiones | `SessionsPanelEnabled` | bool | `true` | | V | E |
| Sección Papelera | `TrashPanelEnabled` | bool | `true` | | V | C |
| Sección Etiquetas | `TagManagerPanelEnabled` | bool | `true` | | V | C |
| Sección Hábitos | `HabitsPanelEnabled` | bool | `true` | | V | C |
| Sección Estadísticas | `StatisticsPanelEnabled` | bool | `true` | | V | C |
| Sección Habilidades de IA | `SkillsPanelEnabled` | bool | `false` | | V | E |
| Acceso lateral a Recordatorios | `RemindersSidebarEnabled` | bool | `true` | | V | C |
| Acceso lateral a Notificaciones | `NotificationsSidebarEnabled` | bool | `true` | | V | C |

Orden de fábrica: `Dashboard`, `Calendar`, `Kanban`, `Notes`, `Files`, `Sessions`, `Trash`, `Habits`, `Skills`, `Assistant`, `TagManager`; abajo, `Reminders`, `Notifications`, `Statistics`.

**Perfiles de uso** (aplican varios ajustes de una vez; no se guardan como clave, se deducen de los módulos activos):

| Perfil | Módulos activos | Botones de recordatorios y bandeja de entrada |
| --- | --- | --- |
| Solo notas | Documentos, Archivos, Papelera, Etiquetas | Ocultos |
| Planificador | Inicio, Calendario, Kanban, Documentos, Papelera, Hábitos, Recordatorios, Notificaciones, Estadísticas | Visibles |
| Todo | Todos salvo Habilidades | Visibles |

### 3.2. General

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Idioma de la interfaz | `Language` | enum | — (se pregunta al primer arranque) | `es-ES`, `es-419`, `en-US`, `en-GB`, `de-DE`, `fr-FR` | V | G |
| Página de inicio | `StartupPage` | enum | `Dashboard` | `Dashboard`, `Calendar`, `Kanban`, `Notes`, `Files`, `Sessions` | V | G |
| Mantener en la bandeja al cerrar | `MinimizeToTray` | bool | `false` | | I | G |
| Confirmar antes de eliminar | `ConfirmBeforeDelete` | bool | `true` | El borrado definitivo confirma siempre | V | G |

### 3.3. Captura rápida y búsqueda

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Entender lenguaje natural | `QuickCaptureNaturalLanguageEnabled` | bool | `true` | | V | C |
| Reconocer fechas y horas | `QuickCaptureParseDates` | bool | `true` | | V | C |
| Reconocer prioridad | `QuickCaptureParsePriority` | bool | `true` | | V | C |
| Reconocer etiquetas | `QuickCaptureParseTags` | bool | `true` | | V | C |
| Destino de la captura | `QuickCaptureDestination` | enum | `InboxNote` | `InboxNote`, `KanbanCard`, `Reminder` | V | C |
| Tablero de destino | `QuickCaptureKanbanBoardId` | string | — | Identificador de tablero | V | C |
| Columna de destino | `QuickCaptureKanbanColumnId` | string | — | Identificador de columna | V | C |
| Recuentos en vivo de búsquedas guardadas | `SavedSearchLiveCounts` | bool | `true` | | V | C |
| Búsquedas guardadas | `SavedSearches` | lista de objetos | `[]` | Ver abajo | V | C |
| Vistas de notas guardadas | `NoteQueries` | lista de objetos | `[]` | Ver abajo | V | C |
| Elementos fijados | `PinnedItems` | lista de objetos | `[]` | `Note`, `KanbanBoard`, `Session`, `SavedSearch`, `GlobalSearch` | V | C |

- **Búsqueda guardada**: nombre (máximo 60), texto, inclusión de notas, tarjetas, tareas y recordatorios, estado (`Any`, `Open`, `Completed`) y vencimiento (`Any`, `Overdue`, `Today`, `Next7Days`, `NoDate`).
- **Vista de notas**: nombre, texto, etiquetas, propiedad y valor (exacto o parcial), propiedad de fecha, rango de modificación e inclusión de subcarpetas.

### 3.4. Apariencia

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Tema claro u oscuro | `Theme` | enum | `Dark` | `Dark`, `Light` | V | G |
| Tema personalizado activo | `ActiveCustomThemeId` | string | — | Id de tema; anula `Theme` | V | G |
| Temas propios | `CustomThemes` | lista | `[]` | Id y nombre; colores en un `.css` | V | G |
| Plegar temas oscuros | `BuiltInDarkThemesCollapsed` | bool | `false` | | V | E |
| Plegar temas claros | `BuiltInLightThemesCollapsed` | bool | `false` | | V | E |
| Animaciones sutiles | `UseSubtleAnimations` | bool | `false` | | V | G |
| Forma de la interfaz | `InterfaceCornerStyle` | enum | `Square` | `Square`, `Rounded` | V | G |
| Diseño de la interfaz | `InterfaceDesign` | enum | `Default` | `Default`, `Enhanced` (en desarrollo) | V | E |
| Fuente de la interfaz | `InterfaceFontFamily` | string | — (Space Grotesk) | Fuente del sistema | V | G |
| Zoom de la interfaz | `UiZoomPercent` | int | `100` | 50–200 | V | G |
| Barra de título propia | `UseCustomTitleBar` | bool | `true` | | V | C |
| Controles de ventana | `ShowWindowControls` | bool | `true` | Requiere barra propia | V | C |
| Panel de notas a la derecha | `NotesPanelOnRight` | bool | `false` | | V | C |
| Panel de archivos a la derecha | `FilesPanelOnRight` | bool | `false` | | V | C |
| Panel de habilidades a la derecha | `SkillsPanelOnRight` | bool | `false` | | V | E |
| Panel del asistente a la derecha | `AssistantPanelOnRight` | bool | `false` | | V | C |
| Logo propio | `UseCustomBrandLogo` | bool | `false` | Imagen en la carpeta del espacio | V | C |
| Forma del logo | `BrandLogoShape` | enum | `Square` | `Square`, `Circle` | V | C |
| Icono propio en barra de tareas y bandeja | `UseCustomTaskbarIcon` | bool | `false` | Imagen importada | I | G |

#### Temas incluidos

- **Oscuros**: High Contrast Dark, GitHub Dark Default, One Dark Pro, Dracula, Ayu Mirage, Monokai Pro Classic, Night Owl, One Monokai, Tokyo Night, Shades of Purple, Noctis Lux, Catppuccin Mocha, Panda Theme, Dark Dev.
- **Claros**: High Contrast Light, GitHub Light Default, Solarized Light, One Light, Ayu Light, Material Theme Lighter, Gruvbox Light.

#### Colores personalizables de un tema

Un tema propio solo cambia colores. Se puede crear, renombrar, duplicar, importar, exportar y restablecer; el editor avisa si el contraste es demasiado bajo. Valores del tema oscuro de fábrica:

| Grupo | Clave | Por defecto |
| --- | --- | --- |
| Fondos | `app-background` | `#121212` |
| Fondos | `app-background-alt` | `#0D0D0D` |
| Fondos | `sidebar-background` | `#131313` |
| Fondos | `surface` | `#1A1A1A` |
| Fondos | `panel-background` | `#1B1B1B` |
| Fondos | `panel-background-hover` | `#1F1F1F` |
| Fondos | `input-background` | `#141414` |
| Fondos | `row-background` | `#131313` |
| Fondos | `row-background-hover` | `#181818` |
| Texto | `text-primary` | `#F5F5F5` |
| Texto | `text-secondary` | `#C6C6C6` |
| Texto | `text-muted` | `#474747` |
| Tinta | `ink` | `#FFFFFF` |
| Tinta | `ink-on` | `#000000` |
| Tinta | `accent` | `#FFFFFF` |
| Desplazamiento | `scroll-track` | `#121212` |
| Estado | `danger` | `#F87171` |
| Estado | `success` | `#4ADE80` |
| Estado | `highlight` | `#F5C542` |

### 3.5. Editor y notas

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Vista del editor | `NotesViewMode` | enum | `Full` | `Full`, `Simple` | V | C |
| Fuente del editor | `EditorFontFamily` | string | — (Space Grotesk) | Fuente del sistema | V | C |
| Fuente del código | `CodeFontFamily` | string | — (JetBrains Mono NF) | Fuente del sistema | V | C |
| Tamaño de fuente | `EditorFontSize` | double | `14` | 12–20 | V | C |
| Ancho de columna | `EditorColumnWidth` | double | `760` | 480–1400 | V | C |
| Posición de columna | `EditorColumnPosition` | enum | `Center` | `Center`, `Left` | V | C |
| Ajuste de línea | `EditorWordWrap` | bool | `true` | | V | C |
| Justificar párrafos | `EditorJustifyParagraphs` | bool | `true` | | V | C |
| Cerrar paréntesis y comillas | `EditorAutoPairs` | bool | `true` | | V | C |
| Corrector ortográfico local | `EditorSpellCheckEnabled` | bool | `true` | | V | C |
| Barra de desplazamiento del editor | `EditorShowScrollbar` | bool | `true` | | V | C |
| Números de línea | `EditorLineNumbers` | bool | `false` | | V | C |
| Cargar imágenes remotas | `EditorRemoteImages` | bool | `false` | | V | C |
| Tamaño de tabulación | `EditorTabSize` | int | `4` | 2–8 | V | C |
| Expandir snippets | `EditorSnippetsEnabled` | bool | `true` | | V | C |
| Vigilar cambios externos | `VaultWatchExternalChanges` | bool | `true` | | V | C |
| Recargar sin preguntar | `VaultAutoReloadExternalChanges` | bool | `true` | Requiere vigilancia; con cambios locales siempre pregunta | V | C |
| Panel lateral del editor | `EditorSidePanelVisible` | bool | `true` | Esquema, enlaces y estadísticas | V | C |
| Barra de formato | `EditorToolbarVisible` | bool | `true` | | V | C |
| Plantilla de la nota diaria | `DailyNoteTemplate` | string | — | Plantilla de `.enki/templates` | V | C |

**Contenido configurable como archivos**, con las variables `{{title}}`, `{{date}}`, `{{time}}`, `{{datetime}}`, `{{weekday}}` y `{{cursor}}`:

- **Plantillas** (`.enki/templates/*.md`): admiten además `{{month}}`, `{{year}}`, `{{uuid}}`, formato (`{{date:dd/MM/yyyy}}`) y desplazamiento (`{{date+1d}}`).
- **Snippets** (`.enki/snippets/*.md`): una abreviatura (p. ej. `;firma`) y su texto. Se crean, editan y eliminan desde Ajustes.

El guardado automático está siempre activo y no es configurable.

### 3.6. Kanban

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Diseño de columnas | `KanbanBoardOrientation` | enum | `Vertical` | `Vertical`, `Horizontal` | V | C |
| Varios tableros | `KanbanMultipleBoardsEnabled` | bool | `false` | No se apaga si hay más de un tablero | V | C |
| Filtro por etiquetas | `KanbanShowTagFilter` | bool | `true` | | V | C |
| Botón «Alta prioridad» | `KanbanShowHighPriorityButton` | bool | `true` | | V | C |
| Botón «Vencidas» | `KanbanShowOverdueButton` | bool | `true` | | V | C |
| Botón «Archivadas» | `KanbanShowArchiveButton` | bool | `true` | | V | C |
| Botón de ordenación | `KanbanShowSortButton` | bool | `true` | | V | C |

### 3.7. Calendario

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Vista predeterminada | `CalendarDefaultView` | enum | `Month` | `Month`, `Week`, `Day`, `Agenda` | V | C |
| La semana empieza el lunes | `CalendarWeekStartsOnMonday` | bool | `true` | | V | C |
| Mostrar fines de semana | `CalendarShowWeekends` | bool | `true` | | V | C |
| Planificador de capacidad | `CalendarCapacityEnabled` | bool | `true` | | V | C |
| Avisar de sobrecarga y solapamientos | `CalendarCapacityWarningsEnabled` | bool | `true` | | V | C |
| Duración por defecto (minutos) | `CalendarPlannerDefaultMinutes` | int | `30` | 5–480 | V | C |
| Inicio del horario laboral | `CalendarWorkingHoursStart` | int | `9` | 0–23 | V | C |
| Fin del horario laboral | `CalendarWorkingHoursEnd` | int | `18` | 1–24, posterior al inicio | V | C |
| Formato de 24 horas | `CalendarTimeFormat24h` | bool | `true` | | V | C |
| Barra de desplazamiento del panel lateral | `CalendarShowSidebarScrollbar` | bool | `false` | | V | C |
| Países con festivos | `CalendarHolidayCountries` | lista | `[]` | ISO 3166-1 alfa-2 | V | C |
| Festivos regionales y días especiales | `CalendarShowSecondaryHolidays` | bool | `true` | | V | C |
| Aclarar días no laborables | `CalendarShadeNonWorkingDays` | bool | `true` | | V | C |
| Capas ocultas | `CalendarHiddenLayerKeys` | lista | `[]` | Claves de capa | V | C |
| Colores de capa | `CalendarLayerColors` | mapa | `{}` | Clave de capa → `color` | V | C |
| Ocultar completadas | `CalendarHideCompletedItems` | bool | `false` | | V | C |
| Ocultar ocurrencias futuras de series | `CalendarHideGhostOccurrences` | bool | `false` | | V | C |

**Calendarios externos**: suscripciones iCalendar (`.ics` por HTTPS) con nombre y enlace, de solo lectura y actualizadas cada 15 minutos. Se guardan solo en el equipo (ámbito `I`, uso `C`). El enlace es privado: trátalo como secreto.

### 3.8. Inicio (panel)

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Organización | `DashboardLayoutStyle` | enum | `Classic` | `Classic`, `InvertedPyramid`, `Lateral`, `ModularGrid`, `Mosaic`, `Custom` | V | C |
| Orden de las secciones | `DashboardSectionOrder` | lista | `[]` | Claves de sección | V | C |
| Secciones ocultas | `DashboardHiddenSections` | lista | `[]` | Claves de sección | V | C |
| Filas de la cuadrícula | `DashboardGridRows` | int | `4` | 1–12 | V | C |
| Columnas de la cuadrícula | `DashboardGridColumns` | int | `6` | 1–12 | V | C |
| Posición y tamaño de cada ficha | `DashboardCustomLayout` | mapa | `{}` | Clave → posición y tamaño | V | C |
| Ancho del contenido | `DashboardContentWidth` | enum | `Normal` | `Narrow` (1100 px), `Normal` (1200), `Wide` (1320), `Full` | V | C |
| Barra de desplazamiento | `DashboardShowScrollbar` | bool | `true` | | V | C |
| Ajustar secciones a su contenido | `DashboardFitToContent` | bool | `true` | Sin efecto en la interfaz mejorada, que lo oculta | V | C |
| Un día como hoy: incluir sesiones | `RediscoverIncludeSessions` | bool | `true` | | V | E |
| Nota al azar: limitar a una etiqueta | `RediscoverTag` | string | `""` | | V | C |
| Nota al azar: antigüedad mínima (días) | `RediscoverMinAgeDays` | int | `0` | 0 o más | V | C |

**Secciones principales**: `QuickAccess`, `Today`, `Vault`, `Activity`, `Sessions`, `BoardTasks`, `RecentNotes`, `Habits`, `Pinned`, `Rediscover`.

**Widgets opcionales** (dos por sección, ocultos hasta activarlos): `QuickCreate`, `Modules`, `Week`, `Upcoming`, `VaultTags`, `VaultComposition`, `Alerts`, `Polar`, `GraphHubs`, `GraphOrphans`, `Boards`, `Throughput`, `DailyNote`, `Writing`, `HabitStreaks`, `HabitWeek`, `SavedSearches`, `SavedViews`, `Forgotten`, `Drafts`.

### 3.9. Notificaciones y recordatorios

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Activar notificaciones | `NotificationsEnabled` | bool | `true` | | V | G |
| Campana en la barra de título | `NotificationsPanelEnabled` | bool | `true` | | V | C |
| Bandeja de recordatorios | `RemindersPanelEnabled` | bool | `true` | | V | C |
| Botón de bandeja de entrada | `InboxPanelEnabled` | bool | `true` | | V | C |
| Notificaciones del sistema | `ShowDesktopToasts` | bool | `true` | | V | G |
| Silenciar información | `MuteInfoNotifications` | bool | `false` | | V | G |
| Silenciar éxito | `MuteSuccessNotifications` | bool | `false` | | V | G |
| Silenciar advertencias | `MuteWarningNotifications` | bool | `false` | | V | G |
| Silenciar errores | `MuteErrorNotifications` | bool | `false` | | V | G |
| No molestar | `DoNotDisturbEnabled` | bool | `false` | | V | G |
| Inicio de no molestar | `DoNotDisturbStart` | string | `22:00` | `HH:mm` | V | G |
| Fin de no molestar | `DoNotDisturbEnd` | string | `08:00` | `HH:mm` | V | G |
| Sonido de notificación | `NotificationSoundEnabled` | bool | `false` | | V | G |
| Volumen | `NotificationSoundVolume` | double | `70` | 0–100 | V | G |
| Ventana de «próximamente» (días) | `ReminderSoonWindowDays` | int | `7` | 1–30 | V | C |
| Aviso previo (horas) | `ReminderAdvanceNoticeHours` | int | `24` | 0–72; 0 lo desactiva | V | C |
| Primer aplazamiento rápido (min) | `SnoozePrimaryMinutes` | int | `10` | 1–10080 | V | C |
| Segundo aplazamiento rápido (min) | `SnoozeSecondaryMinutes` | int | `60` | 1–10080 | V | C |
| Último aplazamiento personalizado (min) | `SnoozeCustomMinutes` | int | `30` | 1–10080 | V | C |
| Hora de «Esta tarde» | `SnoozeEveningHour` | int | `18` | 0–23 | V | C |
| Hora de «Mañana» | `SnoozeTomorrowHour` | int | `9` | 0–23 | V | C |

### 3.10. Copias de seguridad, actualizaciones y diagnóstico

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Copia de seguridad automática | `AutoBackupEnabled` | bool | `false` | | V | G |
| Intervalo de copia (días) | `AutoBackupIntervalDays` | int | `1` | 1–30 | V | G |
| Copias a conservar | `AutoBackupRetentionCount` | int | `5` | 1–30 | V | G |
| Buscar actualizaciones al iniciar | `CheckUpdatesOnStartup` | bool | `false` | | V | G |
| Registro de depuración | `DebugLoggingEnabled` | bool | `false` | | I | G |
| Archivo grande a partir de (MB) | `VaultHealthLargeFileMb` | int | `10` | 1–4096 | V | C |
| No contar notas diarias como huérfanas | `VaultHealthIgnoreDailyNotes` | bool | `true` | | V | C |

### 3.11. Cuenta Polar

Sincronización de tareas con el servicio Polar. Todo el bloque es específico de Enki; como patrón sirve para cualquier integración con una cuenta externa: estado de vínculo, correo, desvincular, sincronizar ahora y tokens en el almacén seguro.

| Ajuste | Clave | Tipo | Por defecto | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- |
| Cuenta vinculada | `PolarLinked` | bool | `false` | I | E |
| Mostrar etiquetas de Polar | `PolarShowTaskTags` | bool | `false` | V | E |

El correo y la contraseña se introducen para vincular la cuenta; la contraseña no se guarda.

### 3.12. Habilidades de IA

| Ajuste | Clave | Tipo | Por defecto | Valores | Ámbito | Uso |
| --- | --- | --- | --- | --- | --- | --- |
| Instalar habilidades en el sistema | `SkillSystemIntegrationEnabled` | bool | `false` | Claude Code, Codex, Gemini CLI | I | E |
| Sincronizar copias instaladas | `SkillSystemAutoSync` | bool | `true` | Requiere el anterior | I | E |
| Vista de la biblioteca | `SkillsViewMode` | enum | `Browser` | `Browser`, `Tree` | V | E |

### 3.13. Asistente de IA

Se guardan dentro del objeto `Ai`, siempre por instalación. Todos tienen uso `C`: solo aplican a programas con un asistente de IA.

| Ajuste | Clave | Tipo | Por defecto | Valores |
| --- | --- | --- | --- | --- |
| Activar el asistente | `Ai.Enabled` | bool | `false` | Requiere consentimiento |
| Proveedor | `Ai.Provider` | enum | `Claude` | `Claude`, `OpenAi`, `Ollama`, `Gemini` |
| Claude con clave de API propia | `Ai.ClaudeUseApi` | bool | `false` | `false` usa la suscripción |
| Ruta del CLI de Claude | `Ai.ClaudeCliPath` | string | `""` | Vacío: detección automática |
| Ruta del CLI de Codex | `Ai.CodexCliPath` | string | `""` | Vacío: detección automática |
| Modelo de Claude | `Ai.DefaultModel` | string | `claude-sonnet-5-5` | |
| Modelo de OpenAI | `Ai.OpenAiModel` | string | `""` | |
| Modelo de Gemini | `Ai.GeminiModel` | string | `""` | |
| Modelo local | `Ai.LocalModel` | string | `""` | |
| Dirección de Ollama | `Ai.OllamaEndpoint` | string | `http://localhost:11434` | Solo direcciones locales |
| Límite de inactividad (s) | `Ai.IdleTimeoutSeconds` | int | `180` | 30–1800 |
| Contexto por mensaje (caracteres) | `Ai.MaxContextChars` | int | `24000` | 2000–200000 |
| Confirmar antes de enviar notas | `Ai.ConfirmBeforeSendingContext` | bool | `true` | |
| Mostrar uso de tokens | `Ai.ShowUsage` | bool | `true` | |
| Permitir consultas por defecto | `Ai.AllowReadAccessByDefault` | bool | `false` | |
| Permitir cambios en los datos | `Ai.AllowVaultChanges` | bool | `true` | |
| Revisar cambios antes de aplicarlos | `Ai.ReviewChangesBeforeApplying` | bool | `false` | |
| Internet en chats nuevos | `Ai.WebAccessForNewChats` | bool | `false` | |
| Buscador web | `Ai.WebSearchEngine` | enum | `DuckDuckGo` | `DuckDuckGo`, `Brave` |
| Búsqueda semántica local | `Ai.SemanticSearchEnabled` | bool | `false` | |
| Modelo de *embeddings* | `Ai.EmbeddingModel` | string | `nomic-embed-text` | |
| Ancho del panel | `Ai.PanelWidth` | double | `420` | 340–720 |
| Historial agrupado por fecha | `Ai.HistoryGroupByDate` | bool | `false` | |
| Estante de agentes plegado | `Ai.AgentShelfCollapsed` | bool | `false` | |

**Secretos** (solo en el almacén seguro, uso `C`): claves de API de Claude, Gemini y Brave Search.

**Personalidad del asistente** (se guarda solo en el equipo):

| Campo | Tipo | Límite |
| --- | --- | --- |
| Nombre | string | 40 caracteres |
| Contexto general | string | 4000 caracteres |
| Contexto por sesión o chat | mapa | 2000 caracteres por entrada |

**Agentes propios** (cada uno es un perfil configurable):

| Campo | Tipo | Límite o valores |
| --- | --- | --- |
| Nombre (obligatorio) | string | 48 caracteres |
| Descripción | string | 200 caracteres |
| Instrucciones (obligatorio) | string | 8000 caracteres |
| Icono | string | Catálogo de iconos |
| Sugerencias de inicio | lista | 4 de 240 caracteres |
| Modelo | string | Vacío: el predeterminado |
| Esfuerzo de razonamiento | enum | `low`, `medium`, `high` o sin fijar |
| Acceso web | bool | Sin fijar, sí o no |
| Fijado | bool | |

Cada chat puede además conceder o revocar el acceso de lectura, ampliar el ámbito y activar internet.

## 4. Atajos de teclado

Se guardan en `ShortcutOverrides` (mapa: identificador → gesto, ámbito `V`, uso `G`), solo con los que difieren del valor de fábrica. Se pueden restaurar de uno en uno o todos, y la aplicación avisa de los conflictos.

### 4.1. Navegación y zoom

| Acción | Gesto de fábrica | Uso |
| --- | --- | --- |
| Búsqueda global | `Ctrl+Shift+F` | G |
| Cambio rápido | `Ctrl+P` | G |
| Paleta de comandos | `Ctrl+Shift+K` | G |
| Nota rápida | `Ctrl+Shift+N` | C |
| Captura rápida (global del sistema) | `Ctrl+Alt+Space` | C |
| Ir a Inicio, Documentos, Kanban, Calendario | `Ctrl+1` a `Ctrl+4` | C |
| Ir a Archivos, Sesiones, Papelera | `Ctrl+5` a `Ctrl+7` | C |
| Ir a Habilidades | `Ctrl+8` | E |
| Ir al Asistente | `Ctrl+9` | C |
| Mostrar u ocultar el panel del asistente | `Ctrl+Shift+9` | C |
| Ir a Estadísticas | `Ctrl+Shift+T` | C |
| Abrir Ajustes | `Ctrl+,` | G |
| Acercar, alejar, restablecer zoom | `Ctrl++`, `Ctrl+-`, `Ctrl+0` | G |

### 4.2. Documentos y editor

Todos tienen uso `C`.

| Acción | Gesto de fábrica |
| --- | --- |
| Cerrar pestaña | `Ctrl+W` |
| Pestaña siguiente o anterior | `Ctrl+Tab`, `Ctrl+Shift+Tab` |
| Modo sin distracciones | `Ctrl+Shift+Enter` |
| Nota diaria anterior o siguiente | `Ctrl+Alt+Left`, `Ctrl+Alt+Right` |
| Guardar | `Ctrl+S` |
| Negrita, cursiva, subrayado | `Ctrl+B`, `Ctrl+I`, `Ctrl+U` |
| Insertar enlace | `Ctrl+K` |
| Buscar, buscar y reemplazar | `Ctrl+F`, `Ctrl+H` |
| Tachado, código en línea, resaltado | `Ctrl+Shift+X`, `Ctrl+Shift+C`, `Ctrl+Shift+M` |
| Cita, lista, tarea | `Ctrl+Shift+Q`, `Ctrl+Shift+L`, `Ctrl+Enter` |
| Mover línea arriba o abajo | `Alt+Up`, `Alt+Down` |
| Duplicar, eliminar, seleccionar línea | `Ctrl+Shift+D`, `Ctrl+Shift+Y`, `Ctrl+L` |

### 4.3. Otros

| Acción | Gesto de fábrica | Uso |
| --- | --- | --- |
| Nuevo recordatorio | `Ctrl+N` | C |
| Vaciar la papelera | `Ctrl+Shift+E` | C |

**Fijos, no reasignables**: en Kanban, buscar, crear tarjeta (`N`), eliminar (`Supr`) y cerrar (`Esc`, que pregunta antes de descartar los cambios de un editor); en el visor de PDF, las flechas para cambiar de página.

## 5. Acciones de la pantalla de ajustes

No guardan un valor, pero forman parte de la configuración.

| Acción | Uso |
| --- | --- |
| Cambiar o abrir la carpeta de trabajo; ver su tamaño | C |
| Guía de sincronización privada (Syncthing, iCloud Drive, Google Drive) | C |
| Crear y restaurar copias de seguridad | G |
| Exportar e importar ajustes (sin credenciales) | G |
| Exportar e importar el perfil de personalización (temas, atajos, barra lateral y panel) | G |
| Restablecer ajustes a los valores de fábrica (conserva carpeta e idioma) | G |
| Importar datos de Obsidian, Logseq, Notion, Google Keep, Evernote, Todoist, TickTick y Google Calendar | C |
| Buscar actualizaciones, descargar u omitir una versión | G |
| Analizar la salud del almacén, guardar el informe y mover a la papelera | C |
| Probar el sonido de notificación | G |
| Abrir carpetas de registros, plantillas, snippets y diccionarios | C |
| Exportar un paquete de diagnóstico revisable, sin notas, rutas ni claves | G |
| Gestionar tableros Kanban | C |
| Comprobar el CLI de IA, reconstruir o borrar el índice semántico, borrar el historial | C |
| Sincronizar ahora y desvincular la cuenta Polar | E |

**Alcance de la exportación en Enki.** «Exportar ajustes» vuelca el modelo general (`AppSettings`); no incluye los valores del modelo por vault (zoom, disposición del panel, captura, búsquedas guardadas, fijados, plantilla diaria, salud del almacén). La importación ignora las claves de instalación y las desconocidas.

## 6. Estado persistido de la interfaz

Se recuerda entre sesiones, pero se cambia usando la propia interfaz, no desde Ajustes. Implementarlo es opcional.

| Estado | Claves | Uso |
| --- | --- | --- |
| Pestañas abiertas, activa y recientes | `OpenNotePaths`, `ActiveNotePath`, `RecentNotePaths` | C |
| Sesión de trabajo seleccionada | `WorkspaceSessionId` | E |
| Carpetas expandidas | `NotesExpandedFolderPaths`, `NotesSimpleExpandedFolderPaths`, `FilesExpandedFolderPaths`, `FilesTreeExpandedFolderPaths`, `SkillsExpandedFolderPaths`, `SkillsTreeExpandedFolderPaths` | C |
| Paneles laterales de árbol (visible y ancho, 272 por defecto) | `NotesSimpleSidebarVisible`, `NotesSimpleSidebarWidth`, `FilesTreeSidebarVisible`, `FilesTreeSidebarWidth`, `SkillsTreeSidebarVisible`, `SkillsTreeSidebarWidth` | C |
| Vista y orden de Archivos | `FilesViewMode` (`Browser`, `Tree`), `FilesSortMode` (`Modified`, `Name`, `Size`, `Type`) | C |
| Pestaña del panel del editor | `EditorSidePanelTab` (`Outline`, `Backlinks`, `Stats`) | C |
| Grupos desplegados de la barra de formato | `EditorToolbarTextStyleExpanded`, `EditorToolbarHeadingsExpanded`, `EditorToolbarListsExpanded`, `EditorToolbarInsertExpanded`, `EditorToolbarCodeExpanded` | C |
| Bloques laterales del calendario | `CalendarMiniCalendarExpanded`, `CalendarLayersExpanded`, `CalendarSearchExpanded`, `CalendarFiltersExpanded`, `CalendarUnscheduledExpanded`, `CalendarSidebarCollapsed` | C |
| Estadísticas plegadas | `StatisticsCollapsedSections` | C |
| Último tablero abierto | `KanbanLastSelectedBoardId` | C |
| Grafo de sesiones: filtros y aspecto | `SessionsGraphSearchText`, `SessionsGraphExplorationIndex`, `SessionsGraphClusterId`, `SessionsGraphHiddenGroups`, `SessionsGraphSelectedTags`, `SessionsGraphShowMesh`, `SessionsGraphShowLabels`, `SessionsGraphNodeSize`, `SessionsGraphLinkThickness`, `SessionsGraphRotationEnabled` | E |
| Paneles de Sesiones | `SessionsListPanelVisible`, `SessionsGraphPanelVisible` | E |

## 7. Claves internas que no son ajustes

No deben mostrarse ni importarse como preferencias.

| Claves | Motivo |
| --- | --- |
| `VaultPath`, `RecentVaults`, `VaultId` | Identidad y rutas locales |
| `PolarUserId`, `PolarEmail`, `PolarAccessToken`, `PolarRefreshToken`, `PolarAccessTokenExpiresAtUtcMs`, `PolarLastSyncAtUtcMs` | Sesión y sincronización; los tokens van al almacén seguro |
| `LastUpdateCheckUtc`, `SkippedUpdateVersion`, `LastAutoBackupUtc` | Marcas de tiempo y control interno |
| `QuickCaptureHotkeyWarningSignature` | Evita repetir un aviso |
| `Ai.ConsentAcceptedUtc`, `Ai.LastChatByVault` | Consentimiento e historial del equipo |
| `NotesSessionId`, `FilesSessionId` | Claves antiguas que solo sirven para migrar |

## 8. Lista de comprobación

- [ ] Se han elegido los ajustes `G` y los `C` cuyas capacidades existen; los `E` se han descartado o justificado.
- [ ] Cada ajuste tiene clave estable, tipo, valor por defecto y límites.
- [ ] Cada ajuste implementado cambia de verdad el comportamiento del programa.
- [ ] La lectura valida y repara valores incorrectos.
- [ ] La escritura es atómica y un archivo corrupto no bloquea el arranque.
- [ ] Los secretos no aparecen en ningún JSON ni en las exportaciones.
- [ ] Los cambios se aplican al momento o se indica que requieren reinicio.
- [ ] La pantalla tiene categorías, buscador, restablecer, exportar e importar.
- [ ] Todos los textos visibles están localizados.
- [ ] Hay pruebas de valores por defecto, límites, ida y vuelta, e importación inválida.
