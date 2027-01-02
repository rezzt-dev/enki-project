# Plan de implementación por fases: interfaz mejorada

Plan para construir la opción `Ajustes › Apariencia › Diseño de la interfaz › Mejorada`. Sigue
`rework-interfaz-enki.md` (en adelante, «la especificación») y conserva su numeración de fases y de apartados
(§). Escrito el 30-12-2026 sobre `beta-v3.0` (`7353a9f`).

**Orden de precedencia:** lo que pide el propietario, después `agents.md` y el código, después la
especificación, después `skill-interfaces.md` y por último el resto de skills de `.docs/skills/`.

**Fuera del alcance:** no se usa ningún análisis ni auditoría anterior (`ui-ux-audit.md`,
`analisis-proyecto/`), aunque la especificación los cite. Los ocho problemas de su §2 se tratan como hipótesis
y solo cuentan si se ven en capturas nuevas.

---

## 1. Por dónde empezar

1. **Fase 0, preparación.** Fotografiar, medir e inventariar lo que hay. No cambia la interfaz.
2. **Fase 1A, convivencia de las dos interfaces.** La base técnica para que la mejorada exista sin tocar la
   predeterminada.
3. **Fase 1B, dirección visual.** Tokens nuevos y solo dos pantallas: marco y editor de notas.
4. **Parada obligatoria.** Sin la aprobación del propietario no se empieza la fase 2.

---

## 2. Lo que dice el código y condiciona el plan

Comprobado el 30-12-2026. La especificación se escribió como un cambio que sustituye la interfaz; como opción
seleccionable, estos datos cambian la forma de hacerlo.

| Dato | Consecuencia |
| --- | --- |
| `InterfaceDesignService` carga `styles/Enhanced.axaml`, que está vacío | El interruptor ya existe; la predeterminada no puede cambiar |
| 54 vistas `.axaml` (unas 26.700 líneas) y unas 13.300 líneas de código detrás de ellas | Es el grueso del trabajo; duplicar sin criterio sale caro |
| Las vistas leen los tamaños de texto 1.353 veces con `{StaticResource}` | Cambiar la escala no llega a las vistas ya construidas: hay que reconstruirlas |
| `UpperCaseConverter` se usa 1.342 veces | Hay que hacerlo depender del diseño, no borrarlo |
| 124 textos de `Strings.es-ES.resx` ya están guardados en mayúsculas | Pasarlos a frase afecta también a la predeterminada: revisar uso por uso |
| Los temas personalizados escriben en `Application.Resources` | Los colores nuevos van en un diccionario combinado, para que el tema del usuario siga mandando |
| La shell se construye en código (`MainWindow.BuildShell`) y `SectionHost` guarda una vista por sección | Se puede reconstruir al cambiar de diseño sin reiniciar |
| Los anchos 248 y 76 de la barra lateral están fijados en el ViewModel | El ancho plegado de 56 y el plegado automático necesitan cambiar ahí, solo en la mejorada |
| `TypographyScaleTests` fija la escala de 9,5 a 34 | La escala nueva necesita su propia prueba; la antigua se mantiene |
| `scripts/editor-benchmark/` mide el ViewModel y el analizador, no el dibujo | La puerta de rendimiento de la fase 4 necesita además una medida de dibujo |
| `UiAuditCaptureTests` captura siempre en `es-ES` | Hay que añadir alemán y francés para el criterio de 980 × 620 |

La compilación de partida (`dotnet build src/enki`) termina sin avisos ni errores. Las pruebas no se han
ejecutado para escribir este plan.

---

## 3. Decisión de arquitectura (nueva, pendiente de aprobar)

**Recomendación: vistas propias para la mejorada, ViewModels compartidos.**

- `styles/enhanced/Tokens.axaml`: color, tipografía y medidas nuevas. `InterfaceDesignService` lo añade y lo
  retira junto a `Enhanced.axaml`.
- `views/enhanced/<módulo>/`: las pantallas cuya composición cambia, con el mismo ViewModel. Un único punto
  elige la vista según `InterfaceDesignService.Current`.
- El comportamiento que hoy está en el código detrás de una vista (arrastre, teclado, editor) se mueve a
  `views/behaviors/` antes de que una segunda vista lo necesite. No se copia.
- Al cambiar de diseño se reconstruyen la shell y las secciones. El estado vive en los ViewModels; el cursor y
  el historial de deshacer del editor hay que comprobarlos en la fase 1A.
- Sin condicionales de diseño repartidos por las vistas: variantes explícitas, como recomienda
  `vercel-composition-patterns`.

La alternativa (las mismas vistas con clases de estilo) no permite cambiar la composición, que es lo que exige
el §0. El coste de la recomendada es mantener dos vistas por pantalla hasta que la mejorada sea la única.

---

## 4. Las fases

| Fase | Contenido | Depende de | Puerta |
| --- | --- | --- | --- |
| 0 | Preparación | — | Inventario completo |
| 1A | Convivencia de las dos interfaces | 0 | La predeterminada no cambia |
| 1B | Dirección: marco y editor | 1A | **Aprobación del propietario** |
| 2 | Componentes | 1B | Pruebas de contraste y estados |
| 3 | Marco de la ventana | 2 | Barra lateral sin desplazamiento a 820 px |
| 4 | Notas y editor | 3 | Barra de formato en una fila; rendimiento igual o mejor |
| 5 | Inicio, arranque y captura | 4 | Disposiciones guardadas intactas |
| 6 | Conocimiento y organización | 4 | Criterios del §13 |
| 7 | Asistente, Ajustes y diálogos | 4 | Permisos y textos legales sin cambios de significado |
| 8 | Pulido y cierre | 5, 6 y 7 | Criterios globales del §13 |

Cada fase termina compilando, con las pruebas en verde, capturas, un resumen corto, su entrada en
`changelog.md` y su integración en `beta-v3.0` con un merge commit.

### Fase 0: preparación

- `git status`; si hay cambios sin confirmar, preguntar antes de tocar nada.
- Leer lo que indica el §1, sin `ui-ux-audit.md`.
- Ejecutar las dos baterías de pruebas y anotar el resultado de partida.
- Capturas «antes» a 980 × 620 y 1320 × 820, en claro y oscuro; añadir `de-DE` y `fr-FR`.
- Medir: alto fijo sobre el contenido, filas de la barra de formato a 980 px, desplazamiento de la barra
  lateral a 820 px y rendimiento del editor (benchmark y tiempo de dibujo).
- Inventario de pantallas, widgets, los 16 ficheros con `modal-card`, menús, avisos y sus estados. Es la lista
  contra la que se comprueba que no se pierde ninguna función.
- Confirmar o descartar las ocho hipótesis del §2.

**Entrega:** `.docs/rework-interfaz/inventario.md` y las capturas de partida.

### Fase 1A: convivencia de las dos interfaces

- Diccionario de tokens propio y selección de vista según el diseño (apartado 3).
- Reconstrucción de la shell al cambiar, sin perder notas sin guardar, pestaña activa ni sección.
- `UpperCaseConverter` devuelve el texto tal cual en la mejorada; los micro-rótulos usan un conversor aparte.
  Al cambiar de diseño se refrescan los enlaces de texto.
- Pruebas: ir y volver varias veces deja la predeterminada igual píxel a píxel; los temas personalizados siguen
  mandando; un borrador sin guardar sobrevive al cambio.

### Fase 1B: dirección visual «Cuaderno» (§3, §4, §5 y §7)

- Tokens: colores del §4.1 con contraste calculado, ocho tamaños (11; 11,5; 12; 13; 14; 16; 20; 26), escala de
  espacio 2-48, alturas y anchos del §4.3.
- Solo dos pantallas: marco (franja de 44 y barra lateral de 248 o 56) y editor de notas (columna de 720).
- Capturas en claro y oscuro a 980 × 620 y 1320 × 820, antes y después.
- Autoevaluación con la tabla del §14 de `skill-interfaces.md`, objetivo 90/100, solo sobre lo capturado.
- **Parar.** Antes de esta fase hacen falta las decisiones 1 a 4 del apartado 7.

### Fase 2: componentes (§6)

- Botones (principal, secundario, fantasma, peligroso y de icono), selector segmentado, campo de texto,
  búsqueda, desplegable y menú, paleta, ayuda, teclas, interruptor y casilla, pestañas, etiqueta, marca de
  estado, barra de progreso y tirador.
- Contenedores y mensajes: sección, hoja, fila de lista, tarjeta, aviso en línea, aviso flotante, diálogo,
  estado vacío, carga y error.
- Todos los estados del §6.1, con foco a 3:1 y motivo visible cuando algo está desactivado.
- Una galería de prueba que los muestre juntos en los cuatro temas base.

### Fase 3: marco de la ventana (§5)

- Franja superior con «Buscar o ejecutar», avisos, captura y botones de ventana; arrastre y doble clic.
- Barra lateral agrupada con `Nav_Group_*`, respetando orden, visibilidad, nombres, perfiles y logotipo.
- Plegado automático por debajo de 1100 px con un panel abierto, sin guardar la preferencia.
- Paneles secundarios, avisos, contenedor de diálogos, paleta y búsqueda global.

### Fase 4: notas y editor (§7)

- Navegador (`FullNotesView`, `SimpleNotesView`), pestañas, columna de lectura, barra de formato en una fila
  con «⋯», modos fuente, lectura y zen, panel lateral y estado de guardado.
- No se toca `VaultService.WriteContentChecked`, las codificaciones ni las propiedades YAML.

### Fase 5: Inicio, arranque y captura (§8.1 y §8.8)

- Disposición de fábrica y todos los widgets, con muchas filas, ninguna y sin datos.
- Quien ya tenga su disposición la conserva; la de fábrica nueva nunca sobrescribe la guardada.
- Arranque, elección de idioma y almacén, y captura rápida completa sin ratón.

### Fase 6: conocimiento y organización (§8.2 a §8.5)

En cinco entregas, cada una integrada por separado:

- **6a:** Archivos, Habilidades, Etiquetas y carpetas.
- **6b:** Sesiones y grafo; solo marco y controles, el dibujo no cambia.
- **6c:** Calendario.
- **6d:** Kanban y tareas de Polar, con alternativa de teclado para todo arrastre.
- **6e:** Recordatorios, Hábitos, Estadísticas, Notificaciones y Papelera, con el margen de 64 px.

### Fase 7: Asistente, Ajustes y diálogos (§8.6, §8.7 y §8.9)

- **7a:** Asistente: respuesta sobre el lienzo, pasos plegables, un solo recuadro de composición y revisión por
  lotes. La sección y el panel comparten componentes.
- **7b:** Ajustes en dos columnas, las 16 secciones, el editor de temas y el de la rejilla de Inicio.
- **7c:** Todos los diálogos, uno por uno. Los textos de borrado, privacidad o permisos que cambien de redacción
  se listan para revisión humana.

### Fase 8: pulido y cierre

- Siete recursos de idioma, todos los temas y alto contraste, forma redondeada, zoom, animaciones sutiles,
  barra del sistema, paneles a ambos lados y teclado completo.
- Actualizar `tema-diseno-estilo-enki.md`, `sistema-diseno-web.md`, `changelog.md` y las capturas de
  `.docs/resources/program-screenshots/`.
- Actualizar el aviso «en desarrollo» del ajuste cuando la mejorada esté completa.
- Prueba final del §11: con el logotipo tapado, se sigue reconociendo Enki.

---

## 5. Comprobaciones de cada fase (§12 y §13)

```bash
cd enki
dotnet build src/enki
dotnet test tests/enki.Tests/enki.Tests.csproj
dotnet test tests/enki.UITests/enki.UITests.csproj
ENKI_UI_AUDIT=/tmp/enki-capturas ENKI_GRAPH_PREVIEW=/tmp/enki-grafo \
  dotnet test tests/enki.UITests/enki.UITests.csproj --filter "FullyQualifiedName~UiAuditCaptureTests"
```

Las capturas se miran: que compile no significa que se vea bien. Por cada pantalla: responde a su pregunta de
un vistazo, una sola acción rellena, un eje, sin cajas sobrantes, todos los estados, 0 y 500 elementos, texto
de 300 caracteres, alemán y francés a 980 × 620, claro, oscuro, alto contraste, redondeado, teclado completo y
ningún color, tamaño o radio suelto. No se debilita ni se borra una prueba para que pase.

---

## 6. Cómo se usan las skills

| Skill | Uso | Fases |
| --- | --- | --- |
| `rework-interfaz/skill-interfaces.md` | Reconocimiento, inspección visual, iteración y autoevaluación | Todas |
| `impeccable` | Registro `product`; referencias `shape` (1B), `layout` y `typeset` (1B a 4), `interaction-design` (2), `harden` (4 a 7), `clarify` (7), `polish` y `audit` de lo nuevo (8) | 1B a 8 |
| `frontend-design` | Intención y un rasgo propio: el margen | 1B |
| `web-design-guidelines` | Lista de revisión de foco, teclado, contenido largo y estados vacíos | 2 a 8 |
| `writing-guidelines` | Voz activa y concisión en textos y documentación | 7 y 8 |
| `vercel-composition-patterns` | Variantes explícitas en lugar de indicadores booleanos | 1A |
| `vercel-react-view-transitions` | Solo el criterio de cuándo animar | 3 |
| `shadcn` | Solo el principio de reutilizar y componer componentes existentes | 2 |
| `csharp-developer`, `test-master`, `code-reviewer` | Implementación, pruebas y revisión antes de integrar | 1A a 8 |

`vercel-react-best-practices` y el resto de skills no tratan diseño de escritorio con Avalonia. Las reglas de
web (CSS, móvil, puntos de ruptura) se aplican solo como principio.

Cuando una skill choca con la especificación, manda la especificación:

| La skill dice | Se hace |
| --- | --- |
| Evitar Space Grotesk, añadir texturas, degradados o sombras (`frontend-design`) | Space Grotesk se queda; nada de eso (§3 y §11) |
| Nunca una línea lateral de más de 1 px (`impeccable`) | Marca de selección de 2 px (§3.3) |
| Títulos con cada palabra en mayúscula (`web-design-guidelines`) | Escritura en frase (§3.1) |
| No pedir aprobaciones (`skill-interfaces.md`) | Parada obligatoria tras la fase 1B (§12) |
| Ejecutar `.agents/skills/impeccable/scripts/` (`impeccable`) | La ruta no existe aquí; se usa la especificación como contexto |

---

## 7. Decisiones del propietario

| Nº | Decisión | Antes de | Recomendación |
| --- | --- | --- | --- |
| 0 | Arquitectura del apartado 3 | 1A | Vistas propias, ViewModels compartidos |
| 1 | Colores de los temas predeterminados (§4.1) | 1B | Sí, solo en la mejorada |
| 2 | Escala tipográfica (§4.2) | 1B | Sí, solo en la mejorada |
| 3 | Retirar mayúsculas de navegación y títulos (§4.2) | 1B | Sí, solo en la mejorada |
| 4 | Agrupar la barra lateral y plegarla a 56 (§5) | 1B | Sí, solo en la mejorada |
| 5 | Disposición de fábrica de Inicio (§8.1) | 5 | Cambiarla solo para quien no tenga la suya |
| 6 | Cualquier función que hoy no exista | Cuando surja | Anotarla y preguntar |
| 7 | Quitar una función o cambiar un texto legal, de borrado, privacidad o permisos | Cuando surja | No hacerlo sin permiso |
| 8 | Qué hacer con `ui-ux-audit.md`, que la fase 8 pide actualizar | 8 | Sustituirlo por el resultado de las comprobaciones nuevas |

El plegado automático de la barra lateral por debajo de 1100 px (§5) es un comportamiento que hoy no existe:
se confirma como parte de la decisión 4. La paleta de comandos y su disparador ya existen y solo cambian de
forma.

---

## 8. Estado

Lo actualiza quien desarrolla cada fase. Para lanzar una, usar `prompt-fase.md` cambiando su primera línea.

| Fase | Estado |
| --- | --- |
| 0 | Terminada el 30-12-2026: `inventario.md` y `capturas/antes/` |
| 1A | Terminada el 30-12-2026: tokens, `DesignViews`, reconstrucción de la shell y conversores |
| 1B | Terminada el 31-12-2026: marco (barra lateral y franja superior), editor y pestañas. Aprobada por el propietario el 31-12-2026 |
| 2 | Terminada el 31-12-2026: componentes, controles nuevos y galería de prueba (`ComponentGalleryUiTests`) |
| 3 | Terminada el 31-12-2026: franja superior, plegado automático, paleta, búsqueda global, avisos, recordatorios, tirador del panel y foco de los diálogos |
| 4 | Terminada el 31-12-2026: cabecera, filtros, rejilla y estados de Notas; secciones plegables y barra de controles del editor |
| 5 | Terminada el 31-12-2026: Inicio con sus 30 secciones y widgets, arranque, elección de idioma y almacén, captura rápida y «Guardar página web» |
| 6a | Terminada el 31-12-2026: Archivos, Habilidades, Etiquetas y el diálogo de carpetas |
| 6b | Terminada el 31-12-2026: Sesiones y grafo |
| 6c | Terminada el 31-12-2026: Calendario |
| 6d | Terminada el 31-12-2026: Kanban y tareas de Polar |
| 6e | Terminada el 01-01-2027: Recordatorios, Hábitos, Estadísticas, Notificaciones y Papelera |
| 7 | Aprobada, finalizada y terminada el 01-01-2027, con sus subfases 7a, 7b y 7c |
| 7a | Aprobada, finalizada y terminada el 01-01-2027: Asistente |
| 7b | Aprobada, finalizada y terminada el 01-01-2027: Ajustes, con el editor de temas y el de la rejilla de Inicio |
| 7c | Aprobada, finalizada y terminada el 01-01-2027: los diálogos, uno por uno |
| 8 | Terminada el 01-01-2027: pulido y cierre |

**Decisiones aprobadas:**

- **0** (30-12-2026): vistas propias para la mejorada y ViewModels compartidos, como recomienda el apartado 3.
- **1** (30-12-2026): colores del §4.1, solo en la mejorada.
- **2** (30-12-2026): escala tipográfica del §4.2, solo en la mejorada.
- **4** (30-12-2026): agrupar la barra lateral y plegarla a 56, solo en la mejorada, incluido el plegado
  automático por debajo de 1100 px (se hace en la fase 3).
- **3** (30-12-2026): retirar las mayúsculas de navegación y títulos, solo en la mejorada. Se aprobó antes de la
  1A porque esa fase ya cambia `UpperCaseConverter`.

- **Dirección «Cuaderno» de la 1B** (31-12-2026): aprobada antes de empezar la 2.

- **5** (31-12-2026): disposición de fábrica de Inicio en dos columnas, solo para quien no tenga la suya: lo
  pendiente a la izquierda, con dos tercios del ancho (Hoy, Tareas del tablero, Notas recientes y Accesos
  rápidos), y el contexto a la derecha (Hábitos, Fijados, Actividad, Redescubrir, Almacén y Sesiones).

**Aprobado en la 8** (01-01-2027):

- **8**: `ui-ux-audit.md` se sustituye por el resultado de las comprobaciones nuevas.
- Capturas publicables de la mejorada solo en es-ES y en-GB, en claro y oscuro, en una carpeta propia. Los readme
  no cambian.
- El aviso del ajuste dice que la interfaz mejorada está completa y en pruebas.
- El panel lateral del editor se queda a la derecha.
- Los fallos de la predeterminada que quedaban sin asignar van en una tarea aparte, no en esta fase.
- «Personalizar esta organización» parte, en la mejorada y sin disposición propia, de las dos columnas a la vista.
- Los textos de borrado, privacidad y permisos listados en la 7c quedan revisados y aprobados.

**Pedido durante la 1B** (30-12-2026): las pestañas de la mejorada siguen la imagen de referencia del
propietario (contiguas, franja con línea solo abajo, elegida marcada arriba, icono de estado y «×» siempre
visible). Manda sobre el §6 de la especificación en el cierre, que allí solo se muestra en la elegida y con el
puntero. El icono dice el estado de guardado: comprobación verde, punto si quedan cambios y aviso si ha fallado.

El propietario pidió además manejar las pestañas como en un navegador. El arrastre está en la tira compartida
(`EditorTabStripView`), así que **también cambia en la predeterminada**: la pestaña sigue al puntero, las demás
le abren hueco, la franja se desplaza sola y con la rueda, Esc cancela y Ctrl+Mayús+RePág/AvPág la mueve. Por
indicación del propietario no se pasaron pruebas después de este cambio: solo se compiló.

**Cómo quedó la 1B:**

- Las vistas mejoradas heredan de las predeterminadas y recolocan los mismos controles; no se copia
  comportamiento (`views/enhanced/`, `DesignSlot`).
- La columna de 720 se aplica mientras Ajustes › Editor conserve el ancho de fábrica; si el usuario elige otro,
  manda el suyo.
- Grupos de la barra lateral, en el orden en que aparece su primera sección; Administración, al final.

**Pedido tras la 2** (31-12-2026): el plegado de la barra lateral funciona como en la referencia del
propietario (Z5). Desplegada, el botón está en la barra, junto a la marca; plegada, sale a la franja superior y
el carril queda solo con la marca y los iconos. La fase 3 debe conservarlo.

Además, la zona donde se escribe, con su fila de datos, va con el color de los campos del tema
(`InputBackground`) y no con el del lienzo. La barra de formato, las pestañas y el panel lateral siguen sobre el
lienzo. La fase 4 debe conservarlo.

También pidió 8 px de aire sobre el nombre de la nota: salen del margen superior del texto, que empieza donde
antes, pero el control del editor baja esos 8 px y el tope de «menos de 100 px fijos» de la especificación pasa a
108 en `EnhancedDesignUiTests`. La fase 4 debe conservarlo.

**Cómo quedó la 2:**

- Los componentes ajustan las clases de siempre (`pill`, `ghost`, `segment`, `search`, `dropdown-item`,
  `modal-card`…), así que las pantallas mejoradas ya los reciben sin tocar las vistas. Van en
  `styles/enhanced/Components.axaml`, antes que lo propio de cada pantalla.
- Lo que no existía es un control en `controls/enhanced/`: `Section`, `Field`, `ListRow`, `InlineNotice`,
  `EmptyState`, `ErrorState`, `SkeletonRows`, `StatusMark` y `SearchBox`. **Ninguna pantalla los usa todavía**:
  cada fase de pantallas adopta los suyos. Sus plantillas solo se cargan con la mejorada.
- El botón fantasma va sin contorno salvo en el pie de los diálogos y en la insignia de prioridad de las
  tarjetas de Kanban, que se pulsa y necesita seguir pareciendo una.
- Un estilo que sustituya algo fijado por una plantilla necesita una pseudoclase o una clase en el selector;
  sin ella pierde, por la prioridad de Avalonia.
- El texto de «Insertar tabla» (pendiente de la 1B) queda centrado por el estilo común de los botones;
  comprobado en la galería, no dentro de su desplegable.
- La galería guarda sus capturas con `ENKI_UI_AUDIT` y `ENKI_GRAPH_PREVIEW`.
- Sobre el código final compila y pasan las 3560 pruebas unitarias y las 21 de la galería. Por indicación del
  propietario, **no se pasó la batería completa de interfaz**: queda pendiente antes de dar por buena la puerta.

**Cómo quedó la 3:**

- Los botones flotantes y sus emergentes salieron de `MainWindow.axaml` a `views/shell/TitleBarView`, y la
  ventana los construye de nuevo al cambiar de diseño. La mejorada usa `EnhancedTitleBarView`.
- Paleta, selector de notas, búsqueda global, avisos y recordatorios tienen vista propia en
  `views/enhanced/shell/`, con los mismos ViewModels y las mismas órdenes. La captura rápida y «Guardar página
  web» conservan su contenido.
- El plegado automático vive en `IsSidebarShownExpanded`; la preferencia guardada no se toca y el botón sigue
  mandando mientras dura.
- El tirador que cambia de ancho es el del asistente: también responde a las flechas, de 16 en 16.
- En todos los diálogos de la mejorada el foco entra (primer campo u opción segura) y vuelve al cerrar
  (`ModalOverlayHost.ManagesFocus`). Esc sigue dependiendo de `CancelCommand`, diálogo a diálogo.
- Cambios de teclado solo en la mejorada: en los campos de búsqueda el primer Esc borra el texto y el segundo
  cierra, y la búsqueda global señala la primera fila y se recorre con las flechas e Intro.
- La barra lateral no se desplaza a 820 px de alto (`Sidebar_At820_ShowsEverySectionWithoutScrolling`).
- Sobre el código final pasan las 3561 pruebas unitarias. De interfaz se pasaron las de la fase y las de cambio
  de diseño mientras se desarrollaba; por indicación del propietario, **no se completó la batería de interfaz**:
  queda pendiente antes de dar por buena la puerta. La referencia previa a la fase es 634 de 635.

**Pedido durante la 4** (31-12-2026): en el editor mejorado, el nombre de la nota va en la franja de los
controles del documento y no en la fila de datos. Las fases posteriores deben conservarlo.

**Cómo quedó la 4:**

- Notas: `EnhancedFullNotesView` hereda de `FullNotesView` y recoloca sus controles. Cabecera de 48 px
  (`EnhancedNotesHeader`), etiquetas, filtros en un panel de 280 px como máximo y columna de carpetas de 220.
  El contenido empieza a 92 px tanto a 980 como a 1320 (antes, 348 y 302).
- La vista simplificada usa el XAML de la predeterminada y la mejorada solo le cambia medidas. Los tamaños que
  había que sustituir pasaron de la vista a clases en `styles/Styles.axaml`, con los mismos valores.
- Editor: el panel lateral pasa de pestañas a secciones plegables (`EnhancedEditorSections`), con Esquema y
  Enlaces entrantes abiertas de entrada; Adjuntos e Historial leen al abrirse. La barra de formato cabe en una
  fila a 980. El nombre no se repite en la franja mientras la primera cabecera de la nota ya lo dice.
- Rendimiento: `scripts/editor-benchmark` sale igual (0,084 ms al no haber cambios y 198 ms al guardar, frente a
  0,092 y 204) y el pintado, igual o mejor. Construir el editor mejorado cuesta alrededor de 1 ms más que el
  predeterminado (19,8 frente a 18,7 ms, medidos alternando el orden).
- Las capturas de la predeterminada no cambian.
- Pruebas: pasan las 3561 unitarias y 659 de las 660 de interfaz; falla la del Asistente ya anotada para la 7a.
  Después se corrigió el color de los enlaces en modo fuente, solo en la mejorada, y se repitieron las pruebas
  de la interfaz mejorada y las unitarias.
- De lo pendiente de la 1B quedan resueltos la medida de rendimiento, las secciones plegables, los botones de
  plegar grupo y la barra de desplazamiento de las pestañas.

**Pedido tras la 5** (31-12-2026): el propietario rechazó Inicio y sus componentes tal como estaban. Manda sobre
la «sección sin tarjeta» del §6 y del §8.1: cada sección de Inicio es una tarjeta con un escalón de tono, los
accesos rápidos y las cifras son fichas, el tablero son tres carriles con sus tareas y los botones secundarios,
las etiquetas y la opción elegida llevan un relleno tenue. Los contornos siguen a 3:1. Las fases 6 y 7 deben
seguir este criterio de superficies.

También pidió que Inicio ocupe siempre todo el alto. Las filas se reparten el sobrante (Accesos rápidos no crece)
y la página solo se desplaza si no caben los mínimos: tres filas por lista. Por eso «Ajustar las secciones a su
contenido» no tiene efecto en la mejorada y se oculta en Ajustes. La ruta del almacén va en la línea de su rótulo.

Y rechazó cómo respondían al puntero: en Inicio se pulsa cada fila, tarjeta o día, nunca el cuerpo entero de una
sección, y la ayuda emergente solo sale si añade algo (la que repite un nombre, solo si está recortado).

**Cómo quedó la 6a:**

- Archivos y Habilidades heredan su explorador y recolocan las piezas (`views/enhanced/files/` y
  `views/enhanced/skills/`), así que selección, renombrado, arrastre y menús son los de siempre. Etiquetas hace lo
  mismo en `views/enhanced/tags/`.
- En Archivos, la sesión va con las carpetas y el orden con la miga de pan. En Habilidades, importar, importar
  carpeta, exportar y las del sistema van en «⋯»; en el detalle quedan a la vista «Editar», «Usar con el
  asistente» y el código, y el resto en «⋯».
- La vista de árbol no tiene variante: sus franjas, filas y estados vacíos se ajustan con clases de
  `styles/Styles.axaml` que en la predeterminada conservan sus valores.
- Desaparecen de la mejorada las bajadas de página y el aviso fijo de arrastrar; el de Habilidades y qué es una
  habilidad se leen ahora en la biblioteca vacía.
- Las capturas de la predeterminada no cambian salvo las rutas temporales.

**Pendiente que deja la 6a:**

| Qué | Fase |
| --- | --- |
| En la predeterminada, el estado de carpeta vacía de Archivos se monta sobre la tarjeta «..» a 980 × 620 (ya pasaba antes) | Sin asignar |
| Las filas de carpeta de Habilidades no se alcanzan con el tabulador (ya pasaba antes) | 8 |
| Los diálogos de Archivos, Habilidades, Etiquetas y carpetas conservan la composición anterior | 7c |

**Cómo quedó la 6b:**

- `EnhancedSessionsView` (`views/enhanced/sessions/`) hereda la vista completa; la lista, el renombrado, el grafo y
  los diálogos son los de siempre. Cabecera de una fila con «Abrir en notas», el asistente y «Nueva sesión».
- El grafo ocupa hasta los bordes y su dibujo no cambia. Sus controles siguen en las franjas de arriba y abajo,
  agrupados: no pueden flotar sobre el lienzo porque el navegador es una ventana nativa y los taparía.
- A petición del usuario, el fondo del grafo (color, puntos y halo) continúa bajo la barra superior
  (`controls/enhanced/GraphBackdropStrip.cs`). La inferior conserva su fondo liso.
- Bajo la lista se explica cuántas notas no están en ninguna sesión, que el grafo cuenta como «Sin sesión»
  (`UnassignedNotesHint`, `Sessions_UnassignedHint` en los siete recursos).

**Pendiente que deja la 6b:**

| Qué | Fase |
| --- | --- |
| El diálogo del grafo global y los de sesiones conservan la composición anterior | 7c |

**Cómo quedó la 6c:**

- `EnhancedCalendarView` (`views/enhanced/calendar/`) hereda la vista completa; el arrastre, el redimensionado, los
  menús, los diálogos y los atajos son los de siempre. Cabecera de una fila con el selector de vista, exportar y
  crear; «Hoy» pasa a la barra de navegación por fechas, sobre la rejilla, y el panel lateral baja a 280 px.
- En Mes, cada casilla enseña los chips que caben enteros y «+N» para el resto (`MonthCellLines`, que solo fija la
  mejorada; sin él siguen siendo tres). En Semana, con columnas de menos de 130 px, la hora sale del chip y queda
  en su ayuda.
- En la Agenda, la hora o «Todo el día» van en un margen de 64 px y las filas se separan con una línea, sin caja.
  Las columnas de horas de Semana y Día usan el mismo margen.
- Hoy se marca igual en el mes y en el minicalendario, con un círculo de tinta.
- La marca de «elegido» de los selectores segmentados sigue ahora las esquinas del botón en forma redondeada.
  El cambio está en el componente común de la mejorada, así que vale para todas sus pantallas.
- La vista predeterminada solo recibe nombres en sus controles y el margen de la casilla pasa a una clase de
  `styles/Styles.axaml`, con el mismo valor.

**Pendiente que deja la 6c:**

| Qué | Fase |
| --- | --- |
| Los diálogos de Calendario conservan la composición anterior | 7c |

**Cómo quedó la 6d:**

- `EnhancedKanbanView` (`views/enhanced/kanban/`) hereda la vista completa y sirve al tablero y a las tareas de
  Polar; arrastre, orden, filtros, archivo y diálogos son los de siempre. Las dos páginas tienen una cabecera de
  una fila de 48 px y como mucho una acción rellena: «Nueva columna» en el tablero; en las tareas, «Nueva lista»
  en Inicio y «Nueva tarea» en Listas.
- **Pedido durante la 6d** (31-12-2026): «Añadir tarjeta» está siempre al final del panel, al pie en vertical y en
  el extremo derecho en horizontal. Manda sobre el §8.4 de la especificación, que la ponía junto a la última. El
  propietario pidió después lo mismo en la predeterminada, así que el botón horizontal cambia en las dos.
- Las columnas son carriles de tono. Sus acciones aparecen al señalar o enfocar la cabecera, para que el nombre se
  lea entero, y los datos de la tarjeta saltan de línea si no caben.
- Los filtros del tablero caben en una fila de 32 px. Con menos de 1000 px de barra, las etiquetas se abren desde
  su botón y «Limpiar» queda en icono; con más, van en línea y pliegan las que no caben. Así hay menos de 100 px
  de cabecera también a 980 × 620.
- Alternativa de teclado al arrastre: Ctrl y las flechas mueven la tarjeta enfocada (en horizontal se
  intercambian los ejes) y su menú contextual tiene las cuatro opciones. Solo en la vista de tablero; usa el mismo
  `MoveCard`, así que terminar una tarjeta bloqueada sigue pidiendo confirmación. El foco sigue a la tarjeta. El
  tirador del panel de listas ya se movía con las flechas.
- El detalle y el editor de tarjetas y tareas comparten una ventana de 640 px. Las listas y las tareas de Polar no
  llevan caja.
- Quedan resueltos el espaciado entre letras del desplegable de columna y de la prioridad, y el título alemán
  cortado a 980 px, anotados en la 2.
- En la predeterminada cambia solo el sitio del «Añadir tarjeta» horizontal. Por lo demás recibe nombres, clases y
  un gancho de carga, y los márgenes y tamaños que pasan a `styles/Styles.axaml` conservan sus valores.
- Pruebas: compila sin avisos y sobre el código final pasan las unitarias de localización y del filtro de etiquetas
  (50). Las 3572 unitarias pasaron antes de juntar los filtros en una fila, y las dirigidas de Kanban y tareas,
  antes del último ajuste de alineación, que después se comprobó con las 4 de la barra. La batería completa se
  detuvo por petición del propietario; quedan pendientes las unitarias, la de interfaz y las capturas de
  auditoría.

**Pendiente que deja la 6d:**

| Qué | Fase |
| --- | --- |
| Pasar entera la batería de unitarias, de interfaz y de capturas de auditoría sobre el código de la 6d | 8 |
| Los diálogos de archivo, listas, tableros y columnas conservan la composición anterior | 7c |
| «Mover a otro tablero» sigue arriba del detalle de la tarjeta | 7c |
| En la predeterminada, el texto largo de las dependencias se sale del detalle de la tarjeta (ya pasaba antes) | Sin asignar |

**Cómo quedó la 6e:**

- Las cinco pantallas tienen vista mejorada (`views/enhanced/{reminders,habits,statistics,notifications,trash}/`)
  que hereda la predeterminada: sus diálogos y atajos son los de siempre y solo cambia la página
  (`EnhancedLayout.Replace`). La predeterminada recibe un nombre en la página de cuatro vistas y no cambia.
- Cabecera de una fila de 48 px, sin antetítulo ni subtítulo, y como mucho una acción rellena. Las secundarias de
  Recordatorios y Notificaciones van en «⋯». «Marcar todo como leído» solo sale si queda algo por leer. El
  subtítulo pasa al estado vacío; en la Papelera se queda a la vista porque explica el borrado.
- Los registros van sin caja, separados por una línea, con la fecha u hora y la marca de estado o de tipo en un
  margen de 64 px que empieza en el eje del titular. En la Papelera, notas y archivos muestran la fecha de su
  última modificación (la de siempre); carpetas y sesiones no guardan ninguna y solo llevan el tipo.
- En Hábitos, el botón de hoy ocupa el margen y la constancia se dibuja en diez columnas de siete días.
- En Estadísticas, cada sección es una tarjeta plegable, las cifras son fichas sin icono y los gráficos van
  separados por líneas, en dos columnas cuando caben.
- Quedan resueltas las dos cosas anotadas en la 2: las acciones de Recordatorios ya caben en una fila a 980 px y
  la explicación de la Papelera ya no se corta.
- **Pedido durante la 6e** (01-01-2027): las listas y las secciones de las cinco pantallas ocupan todo el ancho,
  hasta el borde de la cabecera. Con un tope de unos 960 px, en ventanas anchas la Papelera dejaba media pantalla
  vacía y los botones de las filas lejos de «Vaciar papelera».
- Sin textos nuevos en los recursos.
- Pruebas: compila sin avisos ni errores. Las baterías no se repitieron al integrar la entrega: por indicación del
  propietario, las había ejecutado otro agente.

**Cómo quedó la 7c:**

- Los 73 diálogos se recomponen en la mejorada desde un solo sitio (`views/enhanced/EnhancedDialog.cs`), activado
  por un estilo de `Enhanced.axaml`: título sin antetítulo, 420 o 640 de ancho, título y acciones a la vista con
  el cuerpo desplazable, acciones abajo a la derecha y una sola rellena. En las vistas solo hay marcas sin efecto
  en la predeterminada (`dialog-title`, `dialog-eyebrow`, `dialog-safe`, `dialog-dismiss`, `dialog-wide`,
  `lead-icon`, `no-dismiss` y `EnhancedDialog.TitleKey`); además, el aviso de instalación de habilidades pasa de
  fila a rejilla, que la predeterminada pinta igual.
- «Mover a otro tablero», en el detalle de tarjeta, pasa del cuerpo a la fila de acciones.
- El visor de adjuntos no toma los 420 o 640: se mide con la ventana, porque es un visor de imágenes y PDF.
- Esc cancela en todos salvo «la nota se borró fuera de Enki», que obliga a elegir. En los códigos de
  recuperación cierra, como ya hacía. El foco empieza en la opción que no cambia nada y vuelve a ella si el
  diálogo cambia de paso (`ModalOverlayHost.ManagesFocus`).
- Los iconos de un aviso de varias líneas se centran en el párrafo; antes caían junto a su última línea.
- Quedan resueltos los pendientes que las fases 1A a 7b asignaron a la 7c.
- Vistos en capturas a 980 × 620: español oscuro, alemán claro, francés oscuro, alto contraste claro y oscuro y
  redondeado. La predeterminada, comparada píxel a píxel con la anterior, solo difiere en horas, rutas temporales
  y colores al azar.
- Compilan sin avisos y pasan las 3572 pruebas unitarias. Por indicación del propietario **no se completó la batería
  de interfaz**: se detuvo tras unos 35 minutos con tres fallos en `InterfaceDesignSwitchUiTests`, que se
  corrigieron y se volvieron a ejecutar solos.
- Uno de ellos era un fallo de la aplicación anterior a esta fase: al cambiar de diseño, una vista de Ajustes
  descartada seguía enlazada y la interfaz se reconstruía varias veces (`SectionHost.ClearViews`).
- «Quitar calendario externo» no llegaba a abrirse: la vista enlazaba un objeto a un booleano. En la fase solo se
  corrigió en la mejorada; después, en la vista común.
- **Ajuste posterior** (pedido el 01-01-2027): en las dos interfaces, Esc pregunta antes de descartar los cambios de
  los editores de tarjeta, tarea, lista, evento, recordatorio, hábito y agente (`ModalOverlayHost.Draft`). Precisa
  el «Esc cancela» de la especificación; «Cancelar» sigue sin preguntar. En la predeterminada, los de recordatorio,
  hábito y agente siguen sin cerrarse con Esc.

**Textos de borrado, privacidad y permisos que cambian de redacción** (solo en la mejorada, para revisión humana;
`es-ES`):

| Clave | Antes | Ahora |
| --- | --- | --- |
| `Files_DeleteFile_Title` | Eliminar archivo | ¿Eliminar este archivo? |
| `Files_DeleteFolder_Title` | Eliminar carpeta | ¿Eliminar esta carpeta? |
| `TagManager_DeleteModal_Title` | Eliminar | ¿Eliminar esta etiqueta? |
| `TagManager_DeleteModal_Message` | ¿Eliminar «{0}» de todas las notas, tarjetas y tareas que la usan? | «{0}» se quitará de todas las notas, tarjetas y tareas que la usan. |
| `Habits_ArchiveModal_Title` | Archivar hábito | ¿Archivar este hábito? |
| `Skills_DeleteModal_Title` | Eliminar habilidad | ¿Eliminar esta habilidad? |
| `Skills_DeleteFolderModal_Title` | Eliminar carpeta | ¿Eliminar esta carpeta? |
| `Reminders_ClearAllModal_Title` | Borrar todos los recordatorios | ¿Borrar todos los recordatorios? |
| `Reminders_ClearAllModal_Message` | ¿Seguro que quieres borrar todos los recordatorios? Pasarán a la Papelera, donde podrás restaurarlos. | Pasarán a la Papelera, donde podrás restaurarlos. |
| `Notes_DeleteNote_Title` | Eliminar nota | ¿Eliminar esta nota? |
| `Notes_DeleteNote_Message` | ¿Eliminar esta nota? Pasará a la Papelera, donde podrás restaurarla. | Pasará a la Papelera, donde podrás restaurarla. |
| `Notes_Templates_DeleteConfirm_Title` | Eliminar plantilla | ¿Eliminar esta plantilla? |
| `Notes_Templates_DeleteConfirm_Message` | ¿Eliminar esta plantilla? Las notas ya creadas a partir de ella no se ven afectadas. | Las notas ya creadas a partir de ella no se ven afectadas. |
| `Calendar_DeleteDialog_Title` | Eliminar elemento | ¿Eliminar este elemento? |
| `Calendar_External_RemoveTitle` | Quitar calendario externo | ¿Quitar este calendario externo? |
| `Kanban_DeleteList_Title` | Eliminar lista | ¿Eliminar esta lista? |
| `Kanban_DeleteList_Message` | ¿Eliminar esta lista? Se moverá a la papelera junto con sus tareas y subtareas. | Se moverá a la papelera junto con sus tareas y subtareas. |
| `Kanban_DeleteTask_Title` | Eliminar tarea | ¿Eliminar esta tarea? |
| `Kanban_DeleteTask_Message` | ¿Eliminar esta tarea? Se moverá a la papelera junto con sus subtareas. | Se moverá a la papelera junto con sus subtareas. |
| `Kanban_DeleteCard_Title` | Eliminar tarjeta | ¿Eliminar esta tarjeta? |
| `Kanban_DeleteCard_Message` | ¿Eliminar esta tarjeta? Pasará a la Papelera, donde podrás restaurarla. | Pasará a la Papelera, donde podrás restaurarla. |
| `Kanban_DeleteColumn_Title` | Eliminar columna | ¿Eliminar esta columna? |
| `Kanban_DeleteColumn_Message` | ¿Eliminar esta columna? Se moverá a la papelera junto con {0}. | Se moverá a la papelera junto con {0}. |
| `Kanban_ArchiveAll_Title` | Archivar completadas | ¿Archivar las completadas? |
| `Kanban_Multi_DeleteTitle` | Sin título | ¿Eliminar este tablero? |
| `Kanban_Multi_DeleteConfirm` | ¿Eliminar este tablero? Solo se pueden eliminar tableros vacíos. | El tablero y sus columnas se eliminarán sin pasar por la Papelera. |
| `Kanban_Multi_SwitchTitle` | Sin título | ¿Guardar antes de cambiar de tablero? |
| `Kanban_BlockedMove_Title` | Tarjeta bloqueada | ¿Completar una tarjeta bloqueada? |
| `Kanban_BlockedMove_Message` | «{0}» sigue bloqueada por: {1}. ¿Completarla de todas formas? | «{0}» sigue bloqueada por: {1}. |
| `Settings_RestoreDialog_Title` | Restaurar copia de seguridad | ¿Restaurar la copia de seguridad? |
| `Settings_RestoreDialog_Message` | Se cambiará el almacén activo por una copia restaurada en una carpeta nueva. El almacén actual no se modificará. ¿Quieres continuar? | Se cambiará el almacén activo por una copia restaurada en una carpeta nueva. El almacén actual no se modificará. |
| `Settings_Ai_History_ClearDialog_Title` | Borrar el historial del asistente | ¿Borrar el historial del asistente? |
| `Assistant_DeleteModal_Title` | Eliminar conversación | ¿Eliminar esta conversación? |
| `Assistant_Agents_DeleteTitle` | Eliminar agente | ¿Eliminar este agente? |
| `Assistant_Undo_Title` | Revertir esta respuesta | ¿Revertir esta respuesta? |
| `Assistant_Confirm_Title` | Revisa lo que se va a enviar | ¿Enviar el mensaje y estas notas? |
| `Assistant_Append_Title` | Añadir a la nota abierta | ¿Añadir a la nota abierta? |
| `Editor_External_Conflict_Title` | Cambio externo | ¿Qué versión quieres conservar? |
| `Editor_External_Deleted_Title` | Nota borrada fuera de Enki | ¿Guardar la nota borrada fuera de Enki? |
| `Skills_ImportConflict_Title` | Conflicto de nombre | ¿Sustituir los archivos que ya existen? |
| `Skills_ReloadTitle` | Sin título | ¿Descartar los cambios sin guardar? |

**Pendiente que deja la 7c:**

| Qué | Fase |
| --- | --- |
| La vista previa del widget dibuja el icono bajo su recuadro (ya pasaba antes) | 8 |

**Cómo quedó la 7a:**

- La sección y el panel tienen vista mejorada (`views/enhanced/ai/`) que hereda la predeterminada y recoloca los
  mismos controles; solo el mensaje tiene plantilla propia. La predeterminada no cambia.
- Cabecera de 48 px sin ajustes del chat. La respuesta va sobre el lienzo, con la hora y el estado en el margen
  de 64 px (encima del mensaje por debajo de 440 px); cada paso se despliega por separado, y la revisión por
  lotes, el permiso de lectura y la confirmación son hojas bajo el texto, con la lista de la confirmación entera.
- La bienvenida queda en el eje del hilo, sin marca ni antetítulos y sin repetir los chips del compositor.
- **Pedido durante la 7a** (01-01-2027): dentro del recuadro quedan solo los iconos (adjuntar, habilidad,
  métricas, ayuda y enviar). Agente, personalidad, ámbito, modelo, esfuerzo, internet y nota abierta van debajo,
  en una o dos filas que ocupan el ancho del recuadro (`JustifiedWrapPanel`). Manda sobre el «un solo recuadro
  de composición» de la especificación.
- Con solo teclado, los desplegables del compositor no recibían el foco ni se cerraban con Esc; en la mejorada
  ya sí. En la predeterminada sigue igual.
- Sin textos nuevos en los recursos. No cambian permisos, confirmaciones ni avisos de datos del proveedor.
- Pruebas: compila sin avisos; pasan las 3572 unitarias, las del Asistente y las del cambio de diseño, salvo la del
  compositor centrado de la predeterminada, anotada más abajo. No se repitió la batería completa de interfaz.

**Ajuste posterior del panel lateral** (pedido el 01-01-2027, durante la 7c): el recuadro quedaba metido 64 px
respecto a la bienvenida. En el panel ya no hay margen: la hora va siempre encima del mensaje (como por debajo de
440 px) y todo empieza a 16 px del borde; es una excepción del panel al margen de 3.2. Los chips van en dos filas
a cualquier ancho (ámbito y modelo; esfuerzo, iconos y nota abierta), los de solo icono no se estiran y el aviso
de qué recibe el proveedor usa la letra de la interfaz, con el escudo en la primera línea.

**Pendiente que deja la 7a:**

| Qué | Fase |
| --- | --- |
| Los diálogos del Asistente (`AssistantDialogs`) conservan la composición anterior | 7c |
| En la predeterminada, los desplegables del compositor abiertos con teclado no reciben el foco y Esc no los cierra | Ninguna |

**Cómo quedó la 7b:**

- Ajustes tiene vista mejorada (`views/enhanced/settings/`) que hereda la predeterminada y recoloca los mismos
  controles. En la predeterminada solo se han dado nombres y clases de estilo con los valores que ya tenía.
- Navegación de 240 px y contenido centrado en 640, con las 16 secciones sin tarjetas y separadas por una línea.
  La cabecera es una fila: la explicación de la sección se desplaza con el contenido y el aviso de guardado va
  al pie de la navegación.
- Cada interruptor ocupa su fila entera y se pulsa también por el nombre; se queda a la derecha en la ventana
  mínima. El resto de controles baja bajo su nombre cuando la columna mide menos de 560 px. «Restablecer» va al
  final de Atajos y de Inicio.
- Siguen en caja las filas que se arrastran, las fichas del catálogo, las miniaturas de plantilla, los colores
  del editor de temas y el lienzo de la rejilla.
- La miniatura de Inicio dibuja las dos columnas y las tarjetas de fábrica (`EnhancedDashboardMiniature`). Con
  esto queda resuelto lo que dejó anotado la 5.
- En el editor de temas las acciones van bajo el nombre y se oculta la muestra que repetía la del selector de
  color, para que el código se lea entero; en el de la rejilla, «Organizar automáticamente» va bajo columnas y
  filas.
- Sin textos nuevos en los recursos.
- Pruebas: compila sin avisos; pasan las 3572 unitarias y las 16 de Ajustes (`EnhancedDesignUiTests.Settings.cs`).
  El propietario pasó la batería y confirmó que todo funciona.

**Pendiente que deja la 7b:**

| Qué | Fase |
| --- | --- |
| «Personalizar esta organización», desde la disposición de fábrica, sigue partiendo de una columna: copia «Clásico» al vault, como fija la decisión 5 | Sin asignar |
| Los diálogos de Ajustes (vista previa de widgets, perfil de personalización y el resto) conservan la composición anterior | 7c |

**Cómo quedó la 8:**

- Corregido en la mejorada: los vacíos de Inicio, que salían desplazados y cortados; en Ajustes, los nombres de
  interruptor, las descripciones de atajos y el nombre de la fuente que no cabían; el icono de la vista previa de
  widgets; el Markdown de la búsqueda global; el espaciado entre letras que quedaba en los epígrafes y en el
  Calendario; y las filas de carpeta, resultados, conversaciones y agentes, a las que no se llegaba con Tab
  (`RowActivation`).
- «Personalizar esta organización» parte de las dos columnas de fábrica (`DashboardLayoutEngine.BuildFactoryLayout`).
- El aviso del ajuste dice que la interfaz está completa y en pruebas, en los siete recursos. Ese aviso también se
  lee en la predeterminada.
- Documentación: sección 13 de `tema-diseno-estilo-enki.md`, sección 11 de `sistema-diseno-web.md`, `ui-ux-audit.md`
  reescrito y capturas en `.docs/resources/program-screenshots/mejorada/` (es-ES y en-GB, claro y oscuro, con
  datos de demostración). Los readme no cambian.
- `VaultService` solo gana un limpiador de texto para los fragmentos de la búsqueda; no cambia nada del vault.
- Vistos en capturas a 980 × 620: todas las secciones, Ajustes, estados, marco y diálogos en es-ES, de-DE y fr-FR,
  claro, oscuro, alto contraste y redondeado; Inicio con los 19 temas integrados; paneles a la derecha, barra del
  sistema y zoom al 125 %. Además se midió por código que ningún texto visible quedara fuera de su hueco.
- La predeterminada: sin diferencias atribuibles a la fase. Código de partida y final capturados a la vez (6 combinaciones y diálogos): solo cambian la hora, las rutas temporales, los tamaños de archivo, los colores de sesión, las animaciones y el aviso del recordatorio, que depende de un temporizador de 30 s
- Pruebas sobre el código final: 3578 unitarias superadas. Interfaz: 610 superadas en la batería general y 1 fallo anterior al rework (`AssistantViewUiTests`, compositor con la conversación vacía; falla igual con el código de partida); `EnhancedDesignUiTests`, 177 sobre el código final, con 1 fallo intermitente (cabecera del editor en fr-FR, 111 px frente a 107,5 con ocho procesos a la vez; en solitario pasa 15 de 15). La batería general y las unitarias son previas al último ajuste de espaciado, que solo afecta a la interfaz mejorada

**Pendiente que deja la 8:**

| Qué | Fase |
| --- | --- |
| Los cuatro fallos de la predeterminada que estaban sin asignar (Archivos vacío sobre «..», dependencias largas en el detalle, diálogo de conflicto externo y botones en el primer arranque) | Corregidos después |
| Con 500 notas o archivos, Notas y Archivos tardan varios segundos en abrirse, en las dos interfaces | Ninguna |
| No se ha comprobado en Windows ni en macOS, ni con un lector de pantalla | Ninguna |

Los cuatro fallos se corrigieron después en `fix/interfaz-predeterminada-fallos`, con sus pruebas en
`EnhancedDesignUiTests.Fixes.cs`. De paso quedan resueltos los que compartía la mejorada (carpeta vacía de
Habilidades, icono de las dependencias y botones del primer arranque) y la prueba en rojo de
`AssistantViewUiTests`: el fallo era del código, que igualaba la fila de la cabecera de la bienvenida con la del
pie y empujaba el compositor por debajo del centro cuando el conjunto no cabía.

En `fix/interfaz-predeterminada-pendientes` se cerró lo que quedaba a 980 × 620 (el compositor entero, y «..» y el
aviso de carpeta vacía sin desplazar), la mayúscula del diálogo de conflicto, las filas de carpeta y los
desplegables del Asistente con teclado, y las ventanas que no se liberaban al cerrarse.

**Cómo quedó la 5:**

- Inicio tiene vista propia (`views/enhanced/dashboard/`), con las 10 secciones y los 20 widgets sobre el mismo
  `DashboardViewModel`. La vista previa de widgets de Ajustes usa la misma vista.
- La disposición de fábrica solo se pinta (`DashboardLayoutEngine.HasOwnLayout`); no escribe nada en los ajustes
  del vault. Por debajo de 640 px de contenido las dos columnas se apilan.
- Cuentan como disposición propia una plantilla, otra rejilla, posiciones, secciones ocultas, widgets u otro
  orden. En cuanto el usuario toca cualquiera de ellas, ve la suya en una columna, como hasta ahora. Quien
  eligió «Clásico» sin tocar nada más no se distingue de quien nunca lo tocó, y ve la nueva.
- Elección de idioma y almacén, captura rápida (ventana y desplegable) y «Guardar página web» tienen vista
  propia y cambian en caliente, también con la ventana de captura abierta. El arranque solo cambia el
  espaciado de la marca.
- De lo pendiente quedan resueltos los accesos rápidos cortados de la 3, la composición de la captura rápida y
  de «Guardar página web» de la 3 y los tamaños de la ventana de captura de la 1A.
- Las capturas de la predeterminada no cambian salvo la hora y las rutas temporales.
- Pruebas sobre el código final: pasan las 3564 unitarias (compilación `Release`) y las 6 dirigidas de Inicio
  (pulsaciones, ayuda y alto completo). La batería de interfaz completa se detuvo por petición del propietario con
  540 de 690 ejecutadas, sin ningún fallo; queda pendiente pasarla entera.

**Pendiente que deja la 5:**

| Qué | Fase |
| --- | --- |
| El editor de la rejilla de Inicio en Ajustes dibuja la disposición en una columna, no las dos de fábrica de la mejorada | 7b |
| En el primer arranque, los botones de la franja superior (avisos, recordatorios, captura) se ven sobre la elección de idioma y almacén (ya pasaba antes) | Sin asignar |
| La fecha en inglés calcada del español, anotada en la 1A, no aparece en las pantallas de esta fase | La de su pantalla |

**Pendiente que deja la 4:**

| Qué | Fase |
| --- | --- |
| El panel lateral del editor sigue a la derecha. La especificación admite izquierda o derecha, no hay ajuste que lo decida y no se ha inventado: hay que preguntar al propietario | Sin asignar |
| El código y las tablas siguen sobresaliendo 8 px de la columna de lectura: así el texto del código queda en el mismo eje que la prosa | Ninguna |
| En la predeterminada, los botones del diálogo de conflicto con cambios externos se montan unos sobre otros. Solo se ha corregido en la mejorada | Sin asignar |
| Los diálogos de Notas, el de plantillas y la comparación del historial conservan la composición anterior | 7c |

**Pendiente que deja la 3:**

| Qué | Fase |
| --- | --- |
| La captura rápida y «Guardar página web» siguen con la composición anterior | 5 |
| Con el panel lateral abierto entre 1000 y 1320 px, los accesos rápidos de Inicio se cortan | 5 |
| Los resultados de la búsqueda muestran el Markdown sin interpretar (ya pasaba antes) | 8 |
| Solo 6 de los 72 diálogos asignan `CancelCommand`: en el resto Esc no cierra | 7c |

**Pendiente que deja la 2** (casi todo ya pasaba antes; se ve ahora en las capturas):

| Qué | Fase |
| --- | --- |
| Cada pantalla tiene que adoptar `SearchBox`, la etiqueta, la marca de estado y los contenedores nuevos | 4 a 7 |
| Las vistas separan con márgenes las opciones de muchos selectores segmentados, en vez de mostrarlos unidos | 4 a 7 |
| A 980 px las acciones de cabecera de Recordatorios ocupan dos filas | 6e |
| El desplegable de columna y la prioridad de Kanban conservan el espaciado entre letras, fijado en la vista | 6d |
| En alemán, el título de la columna «Zu erledigen» se corta a 980 px | 6d |
| A 980 px la descripción de la Papelera se corta por la derecha | 6e |
| Los diálogos con ancho propio no toman los 420 o 640 comunes | 7c |

**Pendiente que deja la 1B:**

| Qué | Fase |
| --- | --- |
| El editor mejorado construye la cabecera predeterminada y después la recoloca: medir en la puerta de rendimiento | 4 |
| Secciones plegables del panel lateral | 4 |
| Los botones de plegar grupo de la barra de formato se ven muy pequeños | 4 |
| El código y las tablas sobresalen 8 px de la columna de lectura (ya pasaba antes) | 4 |
| El texto del botón «Insertar tabla» queda alto | 2 |
| Con muchas pestañas, la barra de desplazamiento se dibuja sobre su borde inferior | 4 |
| `AssistantViewUiTests.Section_EmptyChat_CentersTheComposer_AndDocksItOnceTheChatHasMessages` falla (15,5 px de desvío). Revisado en la 7a: es de la predeterminada, cuya bienvenida mide 790 px y a 1280 × 860 solo tiene 759 | Ninguna |

**Pendiente que deja la 1A:**

| Qué | Fase |
| --- | --- |
| `DesignViews` cubre la shell y las secciones. El editor va anidado en `FullNotesView` y `SimpleNotesView`: falta su punto de enganche | 1B |
| La ventana de captura rápida, si está abierta al cambiar, conserva sus tamaños hasta cerrarla | 5 |
| Los antetítulos («Espacio de trabajo», «Organización») conservan en la mejorada el espaciado entre letras pensado para mayúsculas y se leen dispersos | 1B |
| En la predeterminada, a 11 px en mayúsculas la tilde de la «Í» se funde con la letra («LEÍDO» parece «LEIDO»). El texto es correcto y en la mejorada se lee bien | Ninguna |
| La fecha en inglés se escribe «FRIDAY 1 OF JANUARY», calcada del español | La de cada pantalla |

**Corregido tras la 1A** (30-12-2026):

- La mejorada ya no muestra textos en mayúsculas. **Todo texto nuevo que se guarde en mayúsculas necesita su
  variante `_Sentence`** en los siete recursos, y lo que se componga en código pasa por `DesignText`. Lo vigila
  `Enhanced_ShowsNoTextInCapitals`.
- Las posiciones de desplazamiento se conservan al cambiar de diseño (`ScrollMemory`).
- Las vistas retiradas seguían enlazadas y sus botones de opción reescribían el ajuste, así que el diseño podía
  rebotar y quedarse en el anterior. Ahora se desconectan al retirarlas.
- La cabecera de fecha en francés ya no lleva «DE».
