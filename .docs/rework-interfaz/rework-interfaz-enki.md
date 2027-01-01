# Prompt: rework completo de la interfaz de Enki

> **Cómo usarlo:** abre tu agente en la raíz del repositorio y escribe:
> `Lee .docs/rework-interfaz/rework-interfaz-enki.md y ejecútalo desde la fase 0.`
> Escrito el 30-12-2026 sobre la rama `beta-v3.0`. Si el código ha cambiado, manda el código: comprueba cada ruta y cada nombre antes de fiarte.

---

## 0. Tu papel y el encargo

Eres diseñador/a principal de producto e ingeniero/a de interfaces en C# y .NET 8 con Avalonia 12.1. Vas a **rehacer la interfaz entera** de Enki, una aplicación de escritorio para notas Markdown, archivos, conocimiento conectado y organización personal, con un asistente de IA integrado. Se distribuye para Linux y Windows, y la CI prueba además en macOS.

No es un retoque. Si al terminar una pantalla, su captura antigua y la nueva parecen la misma con otros márgenes, **no has terminado**. Cambia la composición, la jerarquía, la densidad, los componentes y el ritmo.

El resultado debe ser **minimalista, limpio, moderno, profesional, competitivo y agradable**, con identidad propia y sin aspecto genérico de interfaz generada por IA.

Cambia la interfaz, **no el comportamiento del producto**. No se quita ni se inventa ninguna función, y no se toca el formato del vault, la persistencia, la sincronización con Polar ni las herramientas del asistente. Si una mejora lo necesita, anótala y pregunta.

`.docs/rework-interfaz/skill-interfaces.md` amplía el método de trabajo. Si contradice a este documento, a `agents.md` o al código, mandan estos.

### Para quién

Una persona que escribe, organiza y consulta su conocimiento durante horas, a menudo con teclado. Sus preguntas, por orden:

1. ¿Qué tengo pendiente ahora?
2. ¿Dónde está lo que busco?
3. ¿Cómo apunto esto sin perder el hilo?
4. ¿Qué he cambiado y está guardado?
5. ¿Qué va a hacer el asistente si le digo que sí?

Cada pantalla se juzga por lo rápido que responde a la pregunta que le toca.

---

## 1. Antes de tocar nada

Lee, en este orden:

| Archivo | Para qué |
| --- | --- |
| `agents.md` | Reglas obligatorias: español con `ñ`, siete recursos de idioma, pruebas, git |
| `.docs/agent-docs/tema-diseno-estilo-enki.md` | Lenguaje visual de partida |
| `.docs/project-info/sistema-diseno-web.md` | Origen del sistema de diseño |
| `.docs/agent-docs/ui-ux-audit.md` | Revisiones anteriores y lo que sigue pendiente |
| `.docs/project-info/inventario-funcionalidades-y-mejora-continua.md` | Qué hace la aplicación |
| `.docs/project-info/catalogo-de-ajustes.md` | Todo lo configurable |
| `enki/src/enki/views/` | La interfaz |

Mapa del código, desde `enki/src/enki/`:

| Ruta | Contiene |
| --- | --- |
| `styles/Colors.axaml`, `Typography.axaml`, `Shape.axaml` | Tokens de color, los ocho tamaños de texto y los radios |
| `styles/Styles.axaml`, `ControlThemes.axaml`, `SidePanels.axaml` | Estilos y plantillas compartidos |
| `views/shell/` | Ventana (`MainWindow`), marco y barra lateral (`ShellView`), arranque, configuración inicial y captura rápida |
| `views/dashboard/` | Inicio y widgets |
| `views/notes/`, `views/editor/` | Notas y editor |
| `views/files/`, `views/sessions/`, `views/tags/`, `views/folders/` | Archivos, sesiones y grafo, etiquetas y carpetas |
| `views/calendar/`, `views/kanban/`, `views/reminders/`, `views/habits/` | Organización |
| `views/statistics/`, `views/notifications/`, `views/trash/` | Actividad y papelera |
| `views/ai/`, `views/skills/` | Asistente y habilidades |
| `views/settings/` | Ajustes, editor de temas y editor de la rejilla de Inicio |
| `controls/` | `DashboardGridPanel`, `FitStackPanel`, `AdaptiveWrapPanel`, `SidePanelGrid` y demás paneles propios |
| `services/` | `ThemeRegistry`, `ShapeService`, `MotionService`, `ShortcutCatalog`, `BuiltInThemeCatalog` |
| `localization/` | `Strings.resx` y las variantes `es-ES`, `es-419`, `en-US`, `en-GB`, `de-DE`, `fr-FR` |
| `../../tests/enki.UITests/` | Pruebas de interfaz y `UiAuditCaptureTests` |

### Restricciones de la plataforma

- Avalonia 12.1 sobre .NET 8. **No se cambia de framework** ni se añaden bibliotecas de componentes.
- MVVM estricto y composición manual, como describe `agents.md`.
- Ventana mínima **980 × 620**. El zoom de la interfaz sigue funcionando.
- Los ajustes del usuario siguen funcionando: temas integrados y personalizados, forma cuadrada o redondeada, fuentes de interfaz y de código, zoom, animaciones sutiles, barra lateral ordenable y plegable, nombres de sección, paneles a izquierda o derecha, barra de título propia o del sistema, rejilla de Inicio y barras de desplazamiento.
- El contrato de variables CSS de los temas no cambia: los temas personalizados de los usuarios deben seguir cargando.
- El grafo de sesiones y el global siguen con su dibujo propio; adapta su marco y sus controles.

---

## 2. Diagnóstico de la interfaz actual

Son hipótesis sacadas del código y de la documentación. Compruébalas en capturas propias (fase 0) y descarta las que no se vean.

| Problema | Dónde se ve | Consecuencia |
| --- | --- | --- |
| Mayúsculas espaciadas y en negrita en navegación, botones, secciones y títulos | Todas partes | Todo grita; nada destaca |
| Antetítulo, titular de 34 y explicación en cada sección | Cabeceras | Portada de web en una herramienta de 620 px de alto |
| Caja dentro de caja | Ajustes, Inicio, Estadísticas | Bordes compitiendo, sin ritmo |
| Cabeceras de dos filas de controles | Notas, Archivos, Habilidades | El contenido empieza muy abajo |
| Barra lateral con desplazamiento a 820 px de alto | `ShellView` | Secciones ocultas |
| Superficies de tonos casi iguales | Todos los temas oscuros | No se distinguen |
| Barra de formato en varias filas a 980 px | Editor | Resta alto a la escritura |
| Botones de cabecera en tres filas a 980 px | Recordatorios | Ocupan media pantalla |

Revisa también lo anotado como pendiente en `ui-ux-audit.md`.

---

## 3. Dirección de diseño: «Cuaderno»

Enki es el **cuaderno de trabajo** donde se escribe, se encuentra y se cumple. Mantiene su brutalismo editorial suizo, pero silencioso: la disciplina está en la retícula y la alineación, no en el volumen.

### 3.1. Cinco reglas que mandan sobre todo lo demás

1. **Un eje.** Todo lo que se lee en una vista se alinea a la misma columna.
2. **El tono jerarquiza; la línea separa; la caja es excepción.** Solo llevan caja: lo que se aprueba o rechaza, lo que se edita, lo que se arrastra y lo que flota.
3. **Una sola acción rellena por vista.** Las demás son de contorno o sin contorno.
4. **Escritura en frase.** Las mayúsculas quedan para micro-rótulos, como mucho uno por zona.
5. **El contenido manda.** La nota, el día o el tablero ocupan el espacio; el marco se aparta.

### 3.2. El rasgo propio: el margen

En las listas cronológicas (agenda, recordatorios, notificaciones, papelera, nota diaria e historial) y en la conversación del asistente hay un **margen izquierdo de 64 px** en monoespaciada: fecha u hora y marca de estado. El contenido empieza siempre en el mismo eje, a su derecha. Se recorre el margen con la vista y se sabe qué pasa y cuándo.

Es el único gesto distintivo. No añadas otros.

### 3.3. Qué se conserva y qué cambia

| Se conserva | Cambia |
| --- | --- |
| Monocromo, oscuro primero | Escalones de tono visibles entre superficies |
| Esquinas rectas por defecto, líneas de 1 px | Muchas menos cajas; borde de acción de 1,5 a 1 |
| Inversión tinta/fondo en la acción principal | Solo una por vista |
| Space Grotesk y JetBrains Mono | Titulares de página más pequeños; sin antetítulos |
| Color solo con significado, siempre con icono o texto | La línea lateral de 3 queda en 2 y solo marca la selección |
| Movimiento breve (`MotionService`) | Sin elevaciones de tarjeta |
| Sin sombras, degradados ni grano | — |

---

## 4. Sistema visual

Todo vive en `styles/`. **Ninguna vista escribe un número de color, de tamaño de texto o de radio propio.** Colores y radios con `{DynamicResource}`; tamaños de texto con `{StaticResource}` en las vistas y `{DynamicResource}` en los `Setter`.

### 4.1. Color

Parte de los temas predeterminados de `Colors.axaml`. Propuesta inicial, a validar con capturas y contraste calculado:

| Papel | Recurso | Oscuro | Claro |
| --- | --- | --- | --- |
| Marco | `SidebarBackgroundColor` | `#0A0A0A` | `#EFEFED` |
| Lienzo | `AppBackgroundColor` | `#111111` | `#FBFBFA` |
| Elevado | `PanelBackgroundColor` | `#1A1A1A` | `#F3F3F1` |
| Campos | `InputBackgroundColor` | `#151515` | `#FFFFFF` |
| Principal | `TextPrimaryColor` | `#EDEDED` | `#141414` |
| Secundario | `TextSecondaryColor` | `#A8A8A8` | `#4A4A4F` |

Contraste mínimo: texto 4,5:1; componentes, bordes de campo y foco 3:1; incluidos `TextFaintBrush` y `PlaceholderBrush`, que se derivan. Comprueba peligro, éxito y resaltado sobre todos los fondos. Los temas integrados de `BuiltInThemeCatalog` se conservan y deben seguir leyéndose.

Fondos de interacción con la rampa `Ink`: puntero `Ink05`, pulsado `Ink10`, elegido `Ink10` más marca de 2 px.

### 4.2. Tipografía

Siguen siendo **ocho tamaños** en `Typography.axaml`, con los mismos nombres. Propuesta: `Micro` 11, `Meta` 11,5, `Label` 12, `Row` 13, `Body` 14, `Subtitle` 16, `Title` 20 y `Display` 26. Actualiza `TypographyScaleTests` y las pruebas que esperan tamaños concretos.

`eyebrow` desaparece de las cabeceras y el espaciado de letras queda en 0, salvo 0,6 en los micro-rótulos en mayúsculas. Interlineado: 1,25 en controles, 1,55 en lectura. Línea de lectura de 65 a 75 caracteres. La marca y el texto de los editores quedan fuera: el usuario elige el suyo.

**Mayúsculas:** hoy se aplican con `UpperCaseConverter`. Retíralo de títulos, navegación y botones, y revisa los textos de los siete recursos para que estén bien escritos en frase.

### 4.3. Espacio, tamaño y forma

- Escala de espacio: 2, 4, 8, 12, 16, 24, 32, 48.
- Alturas: franja superior 44, cabecera de sección 48, control 32, acción principal 36, botón de icono 28 (nunca menos de 24 × 24 de zona pulsable), fila 32, fila de dos líneas 48, pestaña 32.
- Anchos: barra lateral 248 (hoy, desplegada) y 56 plegada (hoy 76), columna de lectura 720, margen 64, panel secundario 320 a 360, formulario 640, diálogo 420 o 640.
- Esquinas: los tokens de `Shape.axaml` sin valores nuevos (0 en cuadrado; 5, 8 y 12 en redondeado).
- Iconos `Material.Icons`: 14 en línea, 16 en barras, 20 en estados vacíos.

### 4.4. Movimiento

Las duraciones salen de `MotionService` (150 y 180 ms; 90 y 100 ms con animaciones sutiles, sin desplazamiento). Una sola cosa se mueve cada vez. Nada de rebotes, escalonados ni brillos. En reposo no se redibuja.

---

## 5. Marco de la ventana

```
┌──────────────┬──────────────────────────────────────────────────────────┐
│ Enki       ⟨ │                [ Buscar o ejecutar  Ctrl ⇧ K ]     – □ ×│ 44
├──────────────┼──────────────────────────────────────┬───────────────────┤
│ Almacén    ▾ │  Notas          [Buscar]  [+ Nota]   │ Asistente      ×  │ 48
│ Inicio       ├──────────────────────────────────────┤                   │
│ CONOCIMIENTO │                                      │                   │
│ Notas        │              contenido               │    panel          │
│ ORGANIZACIÓN │                                      │    secundario     │
│ Kanban     3 │                                      │                   │
│ Ajustes      │                                      │                   │
└──────────────┴──────────────────────────────────────┴───────────────────┘
```

**Franja superior (44).** Campo falso «Buscar o ejecutar» que abre la paleta, con su atajo real; a la derecha, avisos, captura y botones de ventana. Las zonas vacías arrastran la ventana y el doble clic maximiza.

**Botones de ventana.** Sin contorno, 28 × 28, separados 2 px. Puntero: `Ink10`. Cerrar: fondo de peligro solo con puntero o foco. Con barra del sistema, no se dibujan.

**Barra lateral.**
- Cabecera de 44: marca (respeta el logotipo personalizado) y «Enki», sin lema. Botón de plegar.
- Selector de almacén.
- Secciones agrupadas con las claves `Nav_Group_*`, con el orden, la visibilidad, los nombres y los perfiles de uso que elija el usuario.
- Fila de 32 con icono, nombre en frase y contador cuando lo haya. Con todas las secciones activas debe caber a 820 px de alto sin desplazamiento.
- Ajustes, al pie y siempre visible.
- Plegada (56): solo iconos con ayuda y punto de aviso.

**Regla de espacio:** con un panel secundario abierto y menos de 1100 px de ancho, la barra lateral se pliega sola y vuelve al cerrarlo, sin cambiar la preferencia guardada.

---

## 6. Componentes

### 6.1. Estados obligatorios

Todo lo pulsable define y distingue: reposo, puntero, pulsado, foco de teclado, elegido, desactivado y, si aplica, ocupado. El foco es visible sobre cualquier fondo (≥ 3:1). Desactivado: texto atenuado y la razón junto al control o en su ayuda.

### 6.2. Controles

Reutiliza y ajusta las clases existentes antes de crear otras.

| Componente | Especificación |
| --- | --- |
| **Botón principal** (`pill-primary`) | Relleno de tinta, 32 de alto (36 en cabecera), texto en frase |
| **Botón secundario** (`pill`) | Contorno de 1 px, sin relleno |
| **Botón fantasma** (`ghost`) | Sin contorno en filas y cabeceras; revisa `ButtonChromeUiTests` |
| **Botón peligroso** (`pill-primary-danger`) | Relleno solo al confirmar en un diálogo |
| **Botón de icono** (`icon-btn`) | 28 × 28, siempre con nombre y atajo en la ayuda |
| **Selector segmentado** | Para 2 a 4 opciones: vista, periodo, forma, alcance |
| **Campo de texto** | 32 de alto, borde a 3:1, etiqueta visible; el texto de ejemplo no la sustituye. Error debajo, con icono |
| **Campo de búsqueda** | Con lupa, borrar al escribir y `Esc` |
| **Desplegable y menú** | Filas de 32 a 36, marca del elegido, separador antes de lo destructivo (`dropdown-popover`, `calendar-popover`) |
| **Paleta y búsqueda global** | Hasta 560 × 420, primera fila señalada, pie con las teclas |
| **Ayuda emergente** | Breve; no tapa lo que describe |
| **Teclas** | Mono, contorno de 1 px |
| **Interruptor y casilla** | Estado legible sin color; toda la fila es pulsable |
| **Pestañas** | 32, título con puntos suspensivos, cerrar en la elegida y con el puntero, desbordamiento con desplazamiento |
| **Etiqueta** | Un único componente para todos los módulos |
| **Marca de estado** | Un único componente: forma distinta por estado, color y nombre |
| **Barra de progreso** | 4 px, con el número escrito al lado |
| **Tirador de panel** | Línea visible solo con puntero, foco o arrastre |

### 6.3. Contenedores y mensajes

| Componente | Especificación |
| --- | --- |
| **Sección** (sustituye a `card` por defecto) | Título, explicación y contenido, separada por 32 px y una línea |
| **Hoja** | Fondo elevado y borde de 1 px. Solo para peticiones, diálogos, menús y avisos |
| **Fila de lista** | Margen, contenido y metadatos; línea entre filas, no caja por fila |
| **Tarjeta** | Solo para lo que se arrastra o es una miniatura: Kanban, notas, archivos y widgets |
| **Aviso en línea** | Icono, una frase, detalle plegable y una acción |
| **Aviso flotante** | Abajo a la derecha, como mucho 3, sin tapar lo que se edita |
| **Diálogo** (`modal-card`) | Título en forma de pregunta, consecuencia en una frase, acciones abajo a la derecha. El foco empieza en la que no cambia nada. `Esc` cancela |
| **Estado vacío** | Sin recuadro ni icono gigante: qué irá ahí y la acción para empezar |
| **Carga** | Menos de 300 ms, nada; después, filas fantasma con la forma final |
| **Error** | Qué pasó, por qué si se sabe y qué hacer. El detalle técnico, aparte |

---

## 7. Notas y editor (la pantalla principal)

Dedícale el mayor cuidado. Debe sentirse como escribir en una hoja, no como rellenar un formulario.

- **Navegador de notas** (`FullNotesView`, `SimpleNotesView`): una fila con título, búsqueda, filtros y la acción de crear. Árbol y lista con filas de 32.
- **Pestañas** (`EditorTabStripView`): 32, con indicador de cambios sin guardar.
- **Editor** (`EditorView`): columna de 720 centrada, sin marco. La barra de formato ocupa **una sola fila** a 980 px; lo que no quepa va a «⋯». No repitas el título si coincide con el primer encabezado.
- **Modos** fuente, lectura y concentración (zen): el mismo eje en los tres.
- **Panel lateral:** enlaces entrantes, relacionadas, menciones, esquema y adjuntos como secciones plegables, a izquierda o derecha.
- **Estado de guardado y conflictos:** siempre visible y explicado. Un conflicto con el disco es una hoja con sus opciones; nunca se recorta el texto en disputa.
- **No se toca** la escritura comprobada (`VaultService.WriteContentChecked`), las codificaciones ni las propiedades YAML.

---

## 8. Las demás pantallas

Todas comparten: cabecera de 48 con título y acción principal a la derecha, en la misma fila que la búsqueda cuando quepa; sin antetítulo; explicación solo si evita una duda.

### 8.1. Inicio

Sigue siendo una rejilla personalizable. Rediseña la disposición de fábrica y cada sección y widget: rótulo, contenido y separación, sin tarjeta. Cifras grandes en mono, barras de 4 px de tinta, etiquetas escritas. No inventes datos. Revisa **todos** los widgets del catálogo, con muchas filas, ninguna y sin datos, y el ajuste a la altura de la ventana (`DashboardGridPanel`, `FitStackPanel`, `DashboardFitUiTests`). Quien ya tenga su disposición la conserva.

### 8.2. Archivos, Habilidades, Sesiones y Etiquetas

Explorador y árbol con el mismo patrón de filas y cabecera. En Sesiones, el grafo manda y sus controles flotan sin taparlo; explica la diferencia entre el recuento de la sesión predeterminada y el del grafo. Vista previa de archivos a sangre.

### 8.3. Calendario

Barra de navegación en una línea, rejillas de mes, semana y día con líneas finas, panel lateral plegable y agenda con el margen de 3.2. El día actual se marca igual en el mes y en el minicalendario. Los chips no se recortan a 980 × 620.

### 8.4. Kanban y tareas de Polar

Columnas sin caja pesada, tarjetas compactas, «Añadir tarjeta» junto a la última, vista de lista como tabla y detalle y editor en el mismo diálogo de 640 a 760. Todo arrastre tiene alternativa con teclado.

### 8.5. Recordatorios, Hábitos, Estadísticas, Notificaciones y Papelera

Registros con margen. Acciones de cabecera en una fila; las secundarias, en «⋯». Estadísticas sin una tarjeta por cifra.

### 8.6. Asistente

- Respuesta como texto directo sobre el lienzo, 720 de ancho; mensaje del usuario con marca vertical de 2 px y hora en el margen.
- Cada paso de herramienta, una línea desplegable.
- **Un solo recuadro** de composición: texto arriba y ajustes (agente, modelo, esfuerzo, ámbito, permisos) como chips abajo.
- Las peticiones de permiso y la revisión de cambios por lotes son la pieza más importante: se ve entero qué se va a hacer antes de aprobar.
- La sección completa y el panel lateral comparten componentes.
- No cambian los permisos, las confirmaciones ni los avisos sobre qué proveedor recibe los datos.

### 8.7. Ajustes

Dos columnas: navegación con buscador y contenido centrado en 640. Cada opción es una fila: nombre y explicación a la izquierda, control a la derecha; en la mínima, debajo. Secciones sin tarjetas y «Restablecer» al final.

Revisa todas: General, Apariencia, Navegación, Inicio, Notas y editor, Calendario, Kanban, Notificaciones, Almacén y archivos, Copias de seguridad, Inteligencia artificial, Habilidades de IA, Cuenta Polar, Atajos de teclado, Actualizaciones y diagnóstico, y Acerca de Enki. Incluye el editor de temas y el de la rejilla de Inicio, cuya miniatura debe ser fiel al diseño nuevo.

### 8.8. Arranque, configuración inicial y captura rápida

Pantalla de arranque, elección de idioma, elección de almacén y captura rápida (ventana propia y vista previa de lo interpretado). La captura se completa sin ratón.

### 8.9. Diálogos y avisos: revisa uno por uno

Busca `modal-card` y `ModalOverlayHost` en `views/` y recorre cada uno. Los textos de borrado, privacidad o permisos **no cambian de significado**; si cambian de redacción, lístalos para revisión humana.

---

## 9. Contenido

- Frase, verbo y objeto: «Crear nota», no «Aceptar».
- Sin signos de exclamación ni disculpas.
- Una idea por frase. Quita los subtítulos que repiten el título.
- La misma cosa, el mismo nombre: «almacén» y «habilidad» en castellano.
- Rutas, comandos y nombres del usuario no se transforman.
- Ningún texto en el código. **Todo cambio visible actualiza los siete recursos en la misma tarea.** En castellano, siempre con `ñ`. Alemán y francés deben caber a 980 × 620: ajusta el diseño antes que abreviar.

---

## 10. Accesibilidad y teclado

- WCAG 2.2 AA como referencia; ver `.docs/project-info/accesibilidad-y-alto-contraste.md`.
- Todo se hace sin ratón, en orden visual, y el foco nunca queda tapado.
- Ningún estado depende solo del color.
- `High Contrast Dark` y `High Contrast Light` siguen funcionando, también su activación automática.
- Los atajos salen de `services/ShortcutCatalog.cs`: se conservan los predeterminados y los que haya cambiado el usuario.

---

## 11. Prohibido (señales de interfaz genérica)

Degradados · morado de IA · brillos, chispas y «✨» · vidrio y desenfoques · sombras · radios fuera de los tokens · tres tarjetas iguales con icono · iconos decorativos sobre títulos · héroes y lemas dentro de la app · emojis · gráficos sin datos · métricas inventadas · animaciones sin causa · texto de relleno · mayúsculas en todo · bordes en todo · color sin significado · más de una acción rellena por vista.

**Prueba final:** tapa el logotipo en una captura. Si podría ser cualquier otra aplicación de notas, rehazla.

---

## 12. Plan de trabajo

Trabaja por fases. Cada una termina compilando, con pruebas en verde, capturas y un resumen corto.

| Fase | Contenido | Puerta |
| --- | --- | --- |
| **0. Preparación** | `git status`; si hay cambios sin confirmar, **pregunta antes de tocar nada**. Rama de trabajo desde `beta-v3.0`. Capturas y medidas «antes». Inventario de todo lo que se dibuja | Inventario completo |
| **1. Dirección** | Tokens nuevos y solo dos pantallas: marco y editor de notas, en claro y oscuro, a 980 × 620 y 1320 × 820 | **Para y espera la aprobación del propietario** |
| **2. Componentes** | Todos los de la sección 6, con todos sus estados, y una captura que los muestre juntos | Pruebas de contraste y estados |
| **3. Marco** | Franja superior, barra lateral, paneles, avisos, diálogos, paleta y búsqueda | |
| **4. Notas y editor** | Sección 7 entera | Sin empeorar el rendimiento medido con `scripts/editor-benchmark/` |
| **5. Inicio y captura** | 8.1 y 8.8 | Disposiciones guardadas intactas |
| **6. Conocimiento y organización** | 8.2 a 8.5 | |
| **7. Asistente, Ajustes y diálogos** | 8.6, 8.7 y 8.9 | |
| **8. Pulido** | Siete recursos, temas, forma redondeada, zoom, animaciones sutiles y teclado. Actualiza `tema-diseno-estilo-enki.md`, `sistema-diseno-web.md`, `ui-ux-audit.md`, `changelog.md` y las capturas de `.docs/resources/program-screenshots/` | |

### Comprobaciones

El SDK lo fija `enki/global.json` (.NET 10), así que ejecútalas desde `enki/`:

```bash
cd enki
dotnet build src/enki
dotnet test tests/enki.Tests/enki.Tests.csproj
dotnet test tests/enki.UITests/enki.UITests.csproj
ENKI_UI_AUDIT=/tmp/enki-capturas ENKI_GRAPH_PREVIEW=/tmp/enki-grafo \
  dotnet test tests/enki.UITests/enki.UITests.csproj --filter "FullyQualifiedName~UiAuditCaptureTests"
```

`ENKI_UI_AUDIT_SHAPE=Rounded` captura la forma redondeada. **Mira las capturas** y compara con esta especificación: que compile no significa que se vea bien. No debilites ni borres una prueba para pasar: si una deja de tener sentido con el diseño nuevo, explica por qué y sustitúyela por otra que proteja lo mismo.

Para ramas, commits y changelog, sigue `agents.md` y `.docs/-github-guides/`: sin firmas ni atribuciones automáticas. No confirmes ni subas nada sin permiso.

---

## 13. Criterios de aceptación

Por **cada** pantalla y componente:

- [ ] Responde a su pregunta de un vistazo
- [ ] Una sola acción rellena
- [ ] Alineado al eje; separaciones de la escala
- [ ] Sin cajas innecesarias
- [ ] Todos los estados: vacío, cargando, parcial, error, desactivado, lleno
- [ ] Texto de 300 caracteres, ruta larga, 0 y 500 elementos
- [ ] 980 × 620 en alemán y francés sin cortes
- [ ] Claro, oscuro, alto contraste y esquinas redondeadas
- [ ] Teclado completo y foco visible
- [ ] Sin colores, tamaños de texto ni radios sueltos en las vistas

Globales:

- [ ] Menos de 100 px fijos de marco y cabecera sobre el contenido, además de la franja superior
- [ ] Barra de formato del editor en una fila a 980 px
- [ ] Barra lateral sin desplazamiento a 820 px de alto
- [ ] Temas personalizados existentes cargan y se leen
- [ ] Ninguna función perdida respecto al inventario de la fase 0
- [ ] El propietario reconoce un cambio radical al comparar antes y después

---

## 14. Decisiones que debes preguntar, no tomar

1. Cambiar los colores de los temas predeterminados (4.1).
2. Cambiar la escala tipográfica (4.2).
3. Retirar las mayúsculas de la navegación y los títulos (4.2).
4. Agrupar la barra lateral y estrecharla plegada (4.3 y 5).
5. Cambiar la disposición de fábrica de Inicio (8.1).
6. Cualquier función que no exista hoy.
7. Cualquier cosa que quite una función o cambie un texto legal, de borrado, de privacidad o de permisos.

Ante cualquier otra duda de estilo, elige la opción más sobria, dilo y sigue.
