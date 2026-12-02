# Auditoría del editor: integridad, ciclo de vida y límites

Inicio: 1 de diciembre de 2026. Validación final: 2 de diciembre de 2026. Referencia anterior: `ee83db2`.
La revisión parte de un árbol con cambios de codificación, guardado y búsqueda ya iniciados; se han
conservado e integrado. No se han migrado notas ni actualizado dependencias.

## Decisiones y recorrido comprobado

1. `NotesViewModel` abre un `EditorViewModel` por nota. `ReadFromDisk` obtiene texto y SHA-256 de los
   mismos bytes; `TextDocument` mantiene el Markdown y su deshacer. `EditorView` comparte el control entre
   pestañas y cambia el documento, sin copiar el texto entre buffers.
2. La fuente literal, la previsualización existente y la lectura usan ese mismo documento. Cambiar de
   modo no serializa Markdown ni escribe notas sin cambios. La fuente desactiva generadores,
   colorización y pliegues visuales; la lectura bloquea entrada, formato, sustitución y propiedades.
   No se incorpora un segundo editor visual ni una vista dividida con otro buffer.
3. El autoguardado mantiene el debounce de 600 ms. Guardar ahora está en la cabecera, la paleta y el
   registro remapeable (`editor.save`, Ctrl+S inicialmente). Un error conserva el texto, retira la marca
   de éxito y muestra el motivo; reintenta a los 2, 5, 15 y 30 segundos, sin repetir notificaciones del
   mismo fallo. El estado se confirma después de la escritura, nunca por haber arrancado un intento.
4. `WriteContentChecked` verifica SHA-256 antes de preparar la escritura y después de volcar el
   temporal, inmediatamente antes del renombrado. Un bloqueo por instancia serializa escritores de
   notas del mismo servicio. La nueva huella usa nuestros bytes, incluso si otro proceso escribe justo
   después. La creación de notas no reemplaza un nombre ocupado durante la operación.
5. El temporal hermano se fuerza con `Flush(true)` y se renombra. En sesiones protegidas se cifra antes
   de crear el temporal. Se conserva UTF-8 con/sin BOM y UTF-16/32 con BOM en ambos órdenes. Codificaciones
   heredadas, Unicode mal formado y texto binario con NUL sin BOM quedan protegidos de sobrescritura.
   La interpretación Windows-1252 de una codificación desconocida es aproximada y solo de lectura.
6. Sin cambios locales se recarga según la preferencia existente; con cambios se mantiene la pausa y
   el diálogo de comparación. «Guardar la mía como copia» crea una nota distinta y acepta la versión
   externa en la original. Cerrar solo continúa si lo pendiente se escribió o quedó recuperable en el
   historial; un fallo de E/S deja abierta la pestaña.
7. La vista libera sus suscripciones, temporizadores, corrector y cachés al desmontarse; puede volver a
   montarse con recursos nuevos. Los callbacks diferidos verifican identidad de pestaña y desmontaje.
   El viewmodel cerrado ignora eventos de disco ya encolados y suelta esquema, estadísticas y búsqueda.
   Se guardan selección, cursor y desplazamientos al cambiar de pestaña.

**Límite de concurrencia:** un archivo normal no ofrece compare-and-swap portable frente a procesos
que no cooperan. Permanece un intervalo entre la última comprobación y el renombrado. Tampoco se fuerza
el directorio padre a disco: no se promete durabilidad absoluta ante pérdida eléctrica. Se mantienen
historial, comprobaciones y copias; hace falta QA con un sincronizador real para validar el conjunto.

## Inventario y aceptación

«Comprobado» describe código y pruebas ejecutables; no equivale a certificar todos los sistemas.

| Prioridad | Área | Estado y evidencia | Criterio / siguiente comprobación |
| --- | --- | --- | --- |
| P0 | Bytes y sintaxis desconocida | Corregido; `NoteTextIntegrityTests` | Abrir, guardar sin editar y cambiar de modo conservan bytes y fecha; editar conserva BOM/codificación |
| P0 | YAML y cuerpo | Corregido; `NoteFrontMatterIntegrityTests`, tests existentes de etiquetas/propiedades | Modificar un campo conserva otras claves, comentarios, sangría y finales mixtos del resto |
| P0 | Disco inaccesible y cierre | Integrado; `EditorReliabilityUiTests`, `EditorViewModelSaveFailureTests`, pruebas de pestañas | Nunca cerrar perdiendo texto; retirar el éxito cuando falla y permitir reintento |
| P0 | Cambios externos y escritores | Reforzado; `DurableNoteWriteTests`, tests de cambios externos | Abortos conservan disco y borran el temporal; solo un escritor adopta la misma huella |
| P0 | Sesiones protegidas | Conservadas; tests de cifrado y fronteras | Cifrar temporales/historial y rechazar ciphertext corrupto; bloqueo real debe revisarse en QA |
| P1 | Cierre inesperado de pestañas | Corrección previa comprobada en código y tests de pestañas | No hay arrastre nativo en la barra; reproducir en backend X11 real sigue pendiente |
| P1 | Fuente y lectura | Integradas; prueba de entrada y sustitución sobre AvaloniaEdit | Mantener documento, selección y deshacer; no alterar contenido al desactivar una función |
| P1 | Formato, listas y teclado | Existente y ampliado con H4–H6 en barra y `/`; `EditorEditingUiTests`, `MarkdownEditingTests` | H1–H6, formato inline, listas, tareas, código, tablas y operaciones compuestas reversibles |
| P1 | Buscar/reemplazar | Integrado; `NoteTextSearchTests`, prueba de interfaz | Misma lista para contador, navegación y resaltado; reemplazar todo es una acción de deshacer |
| P1 | Ventanas estrechas | Corregido; capturas Skia y geometría a 760/1100 px | Búsqueda en filas, opciones y barra ajustables; etiquetas/estado abreviados y panel lateral recogido por debajo de 1000 px |
| P1 | Red y SVG | Reforzado; `SvgSafetyTests`, pruebas HTML e imágenes | Descargas desactivadas inicialmente; SVG sin DTD, código, recursos externos ni rasterización desmesurada |
| P1 | Accesibilidad | Nombres accesibles nuevos y teclado probados en Headless | Pendiente lector de pantalla, IME real, alto contraste y escalado del sistema |
| P1 | Notas grandes | Medido, parcialmente resuelto | Guardado sin cambios es barato; apertura, análisis y guardado editado de 1 MB todavía bloquean perceptiblemente |
| P2 | Wikilinks, backlinks, renombrado y ámbito | Reutilizados; suites existentes de enlaces, transferencias y cifrado | No añadir almacenes; ampliar corpus con duplicados y sincronización multiplataforma |
| P2 | Adjuntos e imágenes | Reutilizados; callbacks de picker/portapapeles reforzados | Nunca insertar después de cambiar/cerrar pestaña; revisar portapapeles nativo en cada SO |
| P2 | LaTeX, Mermaid y transclusión | Ya implementados; degradación literal conservada | Fórmulas limitadas a dos trabajos simultáneos; Mermaid requiere WebView; transclusión con profundidad 5 y 300 líneas visibles; ciclos y sesiones bloqueadas probados; encabezados/identificadores de código excluidos |
| P2 | Exportación | HTML, PDF y PNG tienen implementaciones distintas | Validar cada formato; no inferir paridad del hecho de reutilizar parte del parser |
| P2 | Preferencias | Se reutilizan fuente, tamaño, ancho, alineación, ajuste, números, tabulación, controles y autopares | Se aplican mediante `EditorPreferences`; no hay nueva migración de configuración |
| P2 | CommonMark completo, selección de búsqueda y plegado general | Pendientes | Corpus de conformidad, búsqueda restringida a selección y plegado manual de secciones requieren trabajo específico |

Los campos que usan anclas, alias o tipos YAML explícitos se editan en la fuente: el formulario rechaza
su reescritura para no romper referencias compartidas. Las etiquetas con comas o signos se entrecomillan.

## Incidencia de pestañas

[El informe de septiembre](correcciones-pestanas-y-paneles.md) documenta la excepción
`Invalid drag source` de `X11DragSource.DoDragDropAsync`. La barra actual usa reordenación local,
limpia captura y comprueba que las pestañas siguen abiertas. Se ejecutan las regresiones de interfaz
existentes y las nuevas de cambiar, desmontar y remontar el editor. No se ha reproducido la excepción
original en una sesión X11 nativa ni se presenta Headless como tal reproducción.

## Dialecto y motores

`MarkdownLineParser` declara expresamente que no es una implementación completa de CommonMark.
Reconoce encabezados ATX H1–H6, énfasis, tachado, enlaces, imágenes, citas, listas, tareas, separadores
y cercas de código; tablas, wikilinks, HTML de formato, avisos, fórmulas y transclusiones son extensiones.
El texto desconocido permanece en la fuente. Bloques anidados complejos, referencias de enlace,
encabezados Setext y casos límite de delimitadores necesitan un corpus de conformidad antes de afirmar
compatibilidad CommonMark/GFM completa. Las pruebas existentes verifican el dialecto actual.

Se conserva la arquitectura local .NET 8 / Avalonia 12.1.0, MVVM y composición manual. Evaluación de
manifiestos, paquetes instalados y fuentes primarias:

| Componente existente | Versión declarada | Decisión |
| --- | --- | --- |
| [AvaloniaEdit](https://github.com/AvaloniaUI/AvaloniaEdit) | 12.0.0 | Mantener documento, virtualización y deshacer. Paquete MIT; versión compatible con Avalonia 12 |
| Parser interno | Código del repositorio | Mantener índices exactos de fuente; una sustitución por AST CommonMark exige adaptar render, tablas, selección y exportación juntos |
| TextMateSharp.Grammars | 2.0.4 | Mantener gramáticas locales, tokenización diferida y límites existentes; paquete MIT |
| [CSharpMath.SkiaSharp](https://github.com/verybadcat/CSharpMath) | 1.0.0-pre.2 | Mantener render local acotado y alternativa LaTeX literal; es una prerelease, no certificar mantenimiento futuro; paquete MIT |
| Mermaid empaquetado | Bundle y licencia en `assets/js/` | Mantener sin CDN; modo strict, CSP sin conexiones, navegación y ventanas externas bloqueadas. Sin motor nativo se muestra código |
| [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia) | 2.0.0.4 | Mantener con validación XML previa y presupuesto de píxeles; paquete MIT |
| [YamlDotNet](https://github.com/YamlDotNet/YamlDotNet) | 16.1.3 | Usar lectura/validación existente; editar campos por rangos de texto, sin serializar todo el YAML; paquete MIT |
| Exportadores internos | Código del repositorio | Conservar HTML, composición PDF vectorial y PNG por separado |

Las licencias indicadas proceden de los `.nuspec` de las versiones instaladas y del archivo de Mermaid.
[Mermaid documenta](https://mermaid.js.org/config/usage.html) que strict desactiva clics y codifica HTML;
es una capa adicional y no sustituye la CSP ni la validación del SVG. No se ha actualizado ningún paquete
ni realizado una auditoría exhaustiva del código de terceros o de los avisos de todas las gramáticas.
La consulta `dotnet list enki/src/enki/enki.csproj package --vulnerable --include-transitive --no-restore`
contra NuGet no informó paquetes vulnerables en esta ejecución; eso no certifica ausencia de fallos.
Se ha leído `license.md`; falta un inventario unificado de avisos de terceros y una política general de
privacidad del editor (la existente `privacidad-polar.md` cubre otro módulo). No se cambian términos legales.

## Seguridad y exportaciones

El editor interpreta HTML como formato conocido y texto; no navega por HTML del usuario. SVG se valida
con DTD y resolutor XML desactivados, rechaza scripts, eventos, documentos activos, recursos externos y
CSS con importaciones o URLs externas. La rasterización limita dimensiones y píxeles.

Las imágenes HTTP(S) están desactivadas por defecto en nuevas configuraciones. Una preferencia guardada
anteriormente se respeta. Desactivarlas bloquea también el uso de una imagen remota ya cacheada; no borra
su referencia de la nota. Un trabajo de descarga ya iniciado puede terminar: no es revocación retroactiva
de una petición enviada.

HTML exporta imágenes remotas como enlaces de apertura voluntaria y aplica CSP sin scripts, formularios
ni recursos externos. Se incrustan imágenes locales permitidas y fórmulas; una ruta ausente o bloqueada
no provoca acceso fuera del vault para incrustarla. El HTML standalone no recibe el lector descifrador
ni el resolvedor de transclusiones del editor: no se afirma paridad de imágenes cifradas, transclusiones
o Mermaid con PDF. El PDF tiene compositor propio y pruebas de paginación; la impresión nativa y la
inspección de PDF en visores externos continúan en QA. Ningún exportador reescribe la nota.

## Mediciones reproducibles

Desde la raíz:

```bash
dotnet run --project scripts/editor-benchmark/editor-benchmark.csproj
```

El programa crea un vault temporal distinto por tamaño, usa notas sintéticas con YAML, Unicode,
CRLF, tablas, imagen local ausente, wikilinks y código. Emite JSON y elimina sus datos. No hay red.
Cada fase tiene un calentamiento y cinco repeticiones; se informa mediana, máximo y bytes asignados
por el hilo. Apertura mide construcción del viewmodel y cierre; análisis mide cercas, HTML, tablas y
avisos; guardado editado incluye cambiar documento, guardar y refrescar backlinks. No mide escritura
física de teclado, imagen decodificada, WebView, layout completo ni latencia de entrada del sistema.

Comparación con un checkout aislado de `ee83db2`, mismo programa, Debug, Linux x64 (kernel 6.18.65.2),
SDK 10.0.114 y runtime 8.0.33, 12 procesadores lógicos. Milisegundos, anterior → integrado:

| Tamaño UTF-8 | Apertura | Análisis | Guardar sin cambios | Editar y guardar |
| --- | ---: | ---: | ---: | ---: |
| 4.332 bytes | 2,729 → 2,266 | 0,160 → 0,129 | 1,471 → 0,001 | 2,675 → 2,281 |
| 134.110 bytes | 46,821 → 48,719 | 6,226 → 6,809 | 31,721 → 0,016 | 42,387 → 46,270 |
| 1.071.541 bytes | 319,671 → 341,168 | 65,309 → 59,121 | 170,730 → 0,087 | 216,029 → 214,136 |

El pico de working set del proceso fue 240,4 → 234,5 MiB. En el caso mayor, guardar sin cambios pasó
aproximadamente de 75,2 MiB asignados a 152 bytes; un guardado editado todavía asignó unos 91,6 MiB.
Son mediciones locales, sin umbrales de CI, y contienen variación de JIT, cachés y E/S. La microcomparación
cubre los métodos medidos; no mide el coste visual añadido por SVG, adaptación de controles o encabezados.
No se afirma mejora general: la apertura grande y el guardado real siguen siendo síncronos y son un
pendiente P1. Próximo bloque recomendado: medir perfiles de metadatos/backlinks y diferir trabajo derivado
sin mover eventos enlazados a un hilo de fondo ni sacrificar la comprobación de disco.

## Validación y QA pendiente

Las suites completas se ejecutan desde `enki/`:

```bash
dotnet test tests/enki.Tests/enki.Tests.csproj
dotnet test tests/enki.UITests/enki.UITests.csproj
```

Las pruebas nuevas están en `NoteTextIntegrityTests`, `NoteTextSearchTests`, `NoteFrontMatterIntegrityTests`,
`DurableNoteWriteTests`, `SvgSafetyTests`, `NoteTransclusionResolutionTests` y `EditorReliabilityUiTests`; se amplían las de HTML. Las pruebas
Headless envían entrada al AvaloniaEdit real, no a una imitación. Las capturas Skia de tema claro/oscuro a
760/1100 px y fuente aumentada se pueden obtener con `ENKI_GRAPH_PREVIEW=1` y
`ENKI_EDITOR_SCREENSHOTS` apuntando a una carpeta temporal durante los tests.

Resultados de esta pasada:

- Compilación con los analizadores del proyecto: sin errores ni avisos en las comprobaciones ejecutadas.
- Suite de lógica: **3.436 pruebas correctas**; otras **19 comprobaciones focales** posteriores de búsqueda,
  transclusión y frontmatter también correctas.
- Suite de interfaz con Headless estándar: **510 pruebas correctas**; las **11 regresiones del editor**
  se repitieron correctamente tras finalizar la preparación de las capturas.
- Captura y geometría con dibujo Skia real: **2 casos correctos**, claro a 760 px/fuente 19 y oscuro a
  1100 px/fuente 14,5; capturas inspeccionadas con tabla, código y esquema ya construidos al abrir la nota.
- Consulta de vulnerabilidades de NuGet, incluyendo transitivas: sin paquetes vulnerables informados.
- `git diff --check`, referencias documentales nuevas y lista de archivos preparados: revisados;
  no hay archivos añadidos al índice ni se ha creado un commit.

La ejecución inicial sobre el árbol ya modificado dio 3.393/3.394 pruebas correctas: faltaban recursos
localizados usados por las funcionalidades iniciadas. Las suites finales incluyen su integración.
También se intentó la suite general con dibujo Skia real; la prueba
`PastingABitmapThatYieldsNoBytes_LeavesNeitherAttachmentNorBrokenLink` presupone el bitmap vacío de
Headless y falla si Skia sí lo codifica. Esa ejecución no se presenta como correcta: la suite general
se verifica con su configuración estándar y el dibujo real con el conjunto focal de capturas.
Los fallos intermedios de recursos y las expectativas de pruebas sobre el tipo concreto de la barra
se corrigieron antes de la ejecución final.

Pendiente antes de certificar una release: Windows y macOS reales, X11/Wayland nativos, lector de pantalla,
IME, combinaciones de zoom del SO, temas personalizados, sincronizador concurrente, disco realmente lleno,
permisos nativos, impresión y PDF con notas muy largas y adjuntos cifrados. No se ha hecho una release.

## Ampliación: herramientas dentro del editor (2 de diciembre de 2026)

Se añaden tres grupos en la barra, descritos en [editor-markdown.md](editor-markdown.md#herramientas-de-contenido-en-la-barra):
creador y operaciones estructurales de tablas, inspector de imágenes y herramientas de texto.
`EditorContentToolsViewModel` mantiene los valores transitorios; `EditorView.ContentTools.cs` conserva
la selección y conecta acciones con `MarkdownTableEditing`, `MarkdownImageEditing` y las operaciones
nuevas de `MarkdownEditing.Content.cs`. No se añade persistencia paralela ni dependencias.

Las pruebas de `MarkdownContentToolsTests` comprueban estructura, escapes, CRLF, filas irregulares,
alineaciones, Unicode, protección de código/YAML y deshacer. `EditorContentToolsUiTests` abre los formularios,
modifica sus controles reales y ejecuta sus comandos; incluye conservación de la imagen original,
rechazo de una recarga externa mientras se editan propiedades y aislamiento entre pestañas.
Los formularios usan `Popup` con la capa y el estilo compartidos; las pruebas también verifican
el cierre con Escape y la devolución del foco al botón de apertura.

Validación de esta ampliación:

- Suite completa unitaria: 3466 pruebas superadas, incluidos los 30 casos de `MarkdownContentToolsTests`.
- Suite completa de interfaz: 518 pruebas superadas.
- Los ocho casos de `EditorContentToolsUiTests` también pasan con renderizado Skia real,
  incluidas las capturas del creador de tablas y del inspector de imágenes.
- `git diff --check` sin errores.

Las capturas de estos formularios se generan con `ENKI_GRAPH_PREVIEW=1` y
`ENKI_CONTENT_SCREENSHOTS` apuntando a una carpeta temporal al ejecutar `EditorContentToolsUiTests`.
Las limitaciones de CommonMark completo, rendimiento de notas grandes y QA nativa anteriores siguen vigentes.
