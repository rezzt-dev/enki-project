# Editor Markdown: edición y vista previa

El editor usa AvaloniaEdit y mantiene un único documento Markdown: el formato visual no modifica el
texto guardado. Los marcadores se revelan al colocar el cursor o seleccionar su contenido.

## Fuente, lectura y guardado

La cabecera y la paleta ofrecen **Fuente Markdown**, **Vista de lectura** y **Guardar ahora**.
Fuente muestra el texto literal; lectura bloquea las modificaciones sobre el mismo documento.
Cambiar de modo conserva texto y deshacer. Guardar sin cambios no reescribe el archivo.
El guardado explícito tiene un atajo remapeable, inicialmente Ctrl+S.

Las notas UTF-8/16/32 con BOM conservan su codificación al editarse. Las codificaciones desconocidas
o mal formadas se abren en solo lectura para no sobrescribir sus bytes. Un fallo de guardado deja el
texto pendiente, muestra el motivo y reintenta con esperas crecientes. Con conflicto se puede guardar
la propia versión como otra nota desde el diálogo existente.

Buscar y reemplazar admite mayúsculas, palabra completa y expresiones regulares .NET con grupos `$1`.
Intro busca la siguiente coincidencia, Mayús+Intro la anterior y Escape cierra devolviendo el foco.
Los patrones inválidos, los excesos de tiempo y más de 10.000 coincidencias bloquean reemplazos
incompletos. Reemplazar todo se deshace en una sola acción y conserva las ediciones anteriores.

La barra y los comandos `/h1` a `/h6` cubren los seis niveles. En ventanas estrechas la barra y el
buscador se distribuyen en filas, se abrevian etiquetas de cabecera y se recoge inicialmente el panel
lateral; se puede volver a abrir sin alterar la preferencia guardada por el mero redimensionado.

Véase la [auditoría de integridad, motores y límites](editor-auditoria-integridad.md): el dialecto actual
no garantiza conformidad completa con CommonMark/GFM ni paridad total entre HTML y PDF.

## Justificación

La alineación predeterminada es justificada y se puede cambiar desde Ajustes → Editor. Se aplica a las
filas intermedias de párrafos, listas, tareas y citas cuando el ajuste de línea está activo. La última
fila, los encabezados y el código conservan su composición natural. Los saltos de línea escritos en el
documento delimitan párrafos; no se unen automáticamente.

`MarkdownJustification` distribuye primero el espacio entre palabras y después, si hace falta, un
interletraje limitado. Copia los glifos antes de ajustar sus avances para conservar las métricas de
selección y del cursor y no alterar los buffers compartidos del formateador.

## Escritura

- Negrita, cursiva, tachado, resaltado y código en línea alternan el formato. Sin selección se aplican a
  la palabra del cursor; en un espacio vacío dejan los marcadores preparados para escribir.
- Los botones de encabezado cambian el nivel existente. Las listas convierten el marcador existente;
  una selección mixta se homogeneiza y una selección del mismo tipo pierde los marcadores.
- Tab y Mayús+Tab anidan y desanidan listas. Intro continúa sus elementos y sale de un elemento vacío.
  La numeración se actualiza en la misma acción de deshacer, sin operaciones pendientes entre pestañas.
- Inicio alterna entre el contenido y el margen. Retroceso al inicio del contenido elimina el marcador.
  Las ayudas automáticas de listas no reinterpretan ejemplos dentro de cercas de código.
- El autocierre de paréntesis, corchetes, llaves y comillas dobles o angulares es configurable. Con texto
  seleccionado también se pueden envolver marcadores Markdown. Los acentos graves no se autocierran:
  así se pueden escribir tres seguidos para abrir un bloque.
- Pegar una URL sobre texto seleccionado crea un enlace. Insertar un bloque de código conserva el
  contenido seleccionado y su posición, y usa una cerca mayor si el contenido incluye acentos graves.
- Mover, duplicar e insertar líneas conserva los saltos LF o CRLF de la línea de referencia.

Las operaciones de texto están en `MarkdownEditing`; `EditorView.Editing.cs` conecta sus resultados con
la selección y los eventos de AvaloniaEdit. Las ediciones compuestas se agrupan con `RunUpdate()`.

Atajos predeterminados, modificables en Ajustes → Atajos:

| Acción | Atajo |
| --- | --- |
| Resaltado | Ctrl+Mayús+M |
| Cita | Ctrl+Mayús+Q |
| Lista | Ctrl+Mayús+L |
| Crear/completar tarea | Ctrl+Intro |
| Mover líneas | Alt+Arriba / Alt+Abajo |
| Duplicar líneas | Ctrl+Mayús+D |
| Borrar líneas | Ctrl+Mayús+Y |
| Seleccionar línea y ampliar | Ctrl+L |

## Código y avisos

Los bloques con lenguaje declarado usan las gramáticas TextMate y los temas claro/oscuro del visor de
Archivos. El registro se inicializa en segundo plano; los resultados se almacenan por bloque y se
invalidan al reanalizar el documento. La tokenización tiene un presupuesto compartido de 200 ms por
bloque y un máximo de 2.000 líneas. El resto queda sin resaltado; el texto continúa siendo editable.

El comando `/aviso` inserta un aviso con sintaxis `> [!note]`. Los tipos reconocidos (`note`, `info`,
`tip`, `warning`, `danger`, entre otros y sus alias) muestran icono, título y fondo según los colores del
tema. Si falta el título se muestra el nombre del tipo. El marcador original se conserva en el archivo.

Límites actuales: los sufijos `+` y `-` se reconocen, pero aún no hay plegado interactivo de avisos.
Los tipos desconocidos se muestran como citas normales. Los avisos anidados no tienen un árbol de
bloques independiente. El resaltado se limita a la vista del editor; esta mejora no cambia el exportador.

## Herramientas de contenido en la barra

### Tablas

El botón de tabla abre un creador cuando el cursor está fuera de una tabla: permite elegir de 1 a 50
filas de datos y de 1 a 20 columnas, además del encabezado. La tabla se inserta en Markdown sobre el
mismo documento, respetando los saltos de línea de la posición de inserción.

Con el cursor dentro de una tabla, ese botón ofrece acciones sobre la fila y la columna actuales:

- Insertar filas encima o debajo; subir, bajar o eliminar una fila de datos.
- Insertar columnas a ambos lados; moverlas o eliminarlas. La alineación se mueve con su columna.
- Alinear una columna a la izquierda, al centro o a la derecha mediante los dos puntos de la separadora.
- Ordenar el Markdown con barras y espacios, sin cambiar el contenido de las celdas.

No se elimina el encabezado como una fila de datos ni la última columna. Las acciones de movimiento
se desactivan en sus extremos. Las tablas dentro de cercas de código no son tablas editables.

Una selección con tabuladores puede convertirse en tabla desde el creador. La primera fila pasa a
ser el encabezado; las barras y barras inversas del contenido se escapan y las celdas vacías se conservan. Se admite TSV
simple, hasta 50 filas de datos y 20 columnas; las celdas entrecomilladas o multilínea requieren un
importador y se rechazan sin sustituir el texto. No se convierte el portapapeles automáticamente.

### Imágenes

El botón de propiedades de imagen está junto al de insertar imagen. Coloca el cursor en la imagen o
en su sintaxis para abrirlo. Permite editar el texto alternativo y el ancho/alto en píxeles:

- Ancho cero restaura el tamaño original; alto cero conserva la proporción.
- El tamaño se guarda en la sintaxis ya admitida `![alt|320x180](ruta)` o `![[imagen.png|320]]`.
- En un wikilink se conserva el nombre del archivo; su etiqueta no se usa como texto alternativo.
- Se conserva el destino, su título opcional y el archivo original: cambiar la presentación no remuestrea la imagen.
- Si la nota cambia mientras está abierto el formulario, hay que volver a abrirlo antes de aplicar.

La alineación de una imagen en su propia línea se puede aplicar desde las herramientas de texto.

### Texto

El botón de herramientas de texto añade subrayado, conversión a mayúsculas/minúsculas/iniciales,
limpieza de formato en línea y alineación de bloques a izquierda, centro, derecha o justificado.
Subrayado también tiene un atajo remapeable, inicialmente Ctrl+U.

El subrayado usa `<u>…</u>`, ya compatible con el render y la exportación existentes. Cambiar mayúsculas
usa el idioma de la aplicación y conserva Unicode. Sin selección se actúa sobre la palabra o el formato
que contiene el cursor. Quitar formato elimina marcas conocidas completas, conservando frontmatter, enlaces,
imágenes, HTML desconocido y código cercado. Una selección parcial no elimina marcas que queden fuera.

Alinear actúa sobre las líneas seleccionadas o la actual, usando `<div align="…">`. Repetir la acción
sobre el mismo bloque reutiliza ese contenedor. No se envuelven el frontmatter ni cercas de código.

Todas estas acciones son deshacibles y pasan por el autoguardado comprobado del editor. Se bloquean
en lectura y en notas cuya codificación está protegida; cambiar de pestaña cierra los formularios y
suelta las suscripciones correspondientes. No añaden dependencias ni un segundo almacén de contenido.

## Validación

```bash
dotnet test enki/tests/enki.Tests/enki.Tests.csproj
dotnet test enki/tests/enki.UITests/enki.UITests.csproj
```

Las pruebas cubren operaciones, selección, deshacer, CRLF, protección de código, análisis de avisos,
resaltado y geometría de justificación. `EditorEditingUiTests` envía eventos de teclado y texto al
control real en Avalonia Headless. No sustituye la comprobación visual y de accesibilidad en escritorio.
