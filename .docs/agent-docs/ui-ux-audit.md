# Enki: auditoría de interfaz

Convenciones de interfaz a las que apuntan los comentarios del código y resultado de las comprobaciones de las dos
interfaces, la predeterminada y la mejorada. La última pasada es del 01-01-2027, al cerrar el rework de la
mejorada. El lenguaje visual está en [Enki: tema, diseño y estilo visual](tema-diseno-estilo-enki.md).

## 1. Convenciones de la predeterminada

### 1.1. Cabecera común

Cada sección abre con la microetiqueta de su grupo, el titular a la izquierda y las acciones a la derecha en la
misma fila, y la explicación a todo el ancho debajo. Si las acciones no caben, pasan a otra línea alineadas a la
derecha y el titular se queda centrado en su fila. En Notas, Archivos y Habilidades la barra de herramientas va en
dos filas: las acciones y el conmutador de navegación arriba; la búsqueda, siempre visible, y el contador debajo.

### 1.2. Texto tenue

`TextFaintBrush` (el texto secundario al 75 %) es para metadatos informativos: fechas, contadores, rutas y ayudas
breves. `TextMuted` se reserva para lo inactivo. Los textos de ejemplo de los campos van un escalón por debajo de
los metadatos para que no parezcan un valor escrito.

### 1.3. Diálogos (T7)

El teclado del diálogo es explícito: con `ModalOverlayHost.CancelCommand` asignado, Esc lo ejecuta, al abrir el
foco va al primer campo de texto o, si no hay, al botón `modal-cancel`, y al cerrar vuelve a donde estaba. Con
`Draft`, Esc pregunta antes de descartar lo escrito. La predeterminada no lo asigna en todos sus diálogos; la
mejorada sí los cierra todos con Esc, salvo el de la nota borrada fuera de Enki, que obliga a elegir.

### 1.4. Gestión de tareas · listas

Cada lista es una sola fila pulsable, sin otros botones dentro, con el nombre y el avance como nombre accesible y
las acciones en su menú contextual. Las acciones de una fila de tarea están ocultas en reposo y aparecen con el
puntero o el foco. El nombre ocupa todo el ancho y no hereda el espaciado de los rótulos de navegación.
`PolarTaskListsUiTests` lo vigila y `PolarTaskListsCaptureTests` guarda sus capturas.

## 2. Convenciones de la mejorada

Están en la sección 13 de [Enki: tema, diseño y estilo visual](tema-diseno-estilo-enki.md).

## 3. Cómo se comprueba

Desde `enki/`:

```bash
dotnet build src/enki
dotnet test tests/enki.Tests
dotnet test tests/enki.UITests
ENKI_UI_AUDIT=<carpeta> ENKI_GRAPH_PREVIEW=1 dotnet test tests/enki.UITests --filter FullyQualifiedName~UiAuditCaptureTests
```

`UiAuditCaptureTests` admite además `ENKI_UI_AUDIT_DESIGN=Enhanced`, `ENKI_UI_AUDIT_LANG`,
`ENKI_UI_AUDIT_SHAPE=Rounded`, `ENKI_UI_AUDIT_CUSTOM_THEME`, `ENKI_UI_AUDIT_PASS=sections|states|frame` y
`ENKI_UI_AUDIT_ONLY=<tema>-<ancho>x<alto>`, para repartir las capturas en procesos paralelos. Los diálogos de las
dos interfaces los captura `EnhancedDesignUiTests` (`Dialogs_Captures` y `Dialogs_DefaultCaptures`). Una captura
reducida puede esconder un texto cortado: `EverySectionAndSettingsPage_ShowsItsTextWhole` lo mide por código.

## 4. Resultado de la mejorada

| Comprobación | Cómo | Resultado |
| --- | --- | --- |
| 980 × 620 y 1320 × 820 sin cortes, también en alemán y francés | Capturas de todas las secciones, estados, marco y diálogos; medida de cada texto | Correcto tras corregir los vacíos de Inicio y tres apartados de Ajustes |
| Claro, oscuro, alto contraste y redondeado | Capturas | Correcto |
| Temas integrados | Inicio con los 19 temas | Cargan y se leen; los más apagados lo son por su propia paleta |
| Teclado completo y foco visible | Pruebas de interfaz y recorrido del código | Correcto tras hacer alcanzables carpetas, resultados, conversaciones y agentes |
| Barra de formato en una fila a 980 y barra lateral sin desplazamiento a 820 de alto | `EnhancedDesignUiTests` | Correcto |
| Cabecera fija bajo la franja superior | `EnhancedDesignUiTests` | Hasta 100 px; el editor, con pestañas, barra y datos, hasta 108 por los 8 px de aire pedidos sobre el nombre |
| Texto largo, rutas largas, 0 y 500 elementos | Pruebas de Kanban, Recordatorios y Notificaciones, y una pasada temporal con 500 notas y archivos | Sin cortes. Notas y Archivos tardan varios segundos en abrirse con 500 elementos, como en la predeterminada |
| Contraste de texto 4,5:1 y de campo y foco 3:1 | `EnhancedTokensTests` | Correcto |
| Paneles a ambos lados, barra del sistema y zoom al 125 % | Capturas | Correcto |
| Animaciones sutiles | Toda la batería las usa | Correcto |
| La predeterminada no cambia | Capturas antes y después, píxel a píxel | Sin diferencias atribuibles a la fase. Código de partida y final capturados a la vez (6 combinaciones y diálogos): solo cambian la hora, las rutas temporales, los tamaños de archivo, los colores de sesión, las animaciones y el aviso del recordatorio, que depende de un temporizador de 30 s |
| Prueba del logotipo tapado (§11) | Capturas | Se reconoce por el eje único, el margen de 64 px, el monocromo de esquinas rectas y las dos familias |

Pruebas sobre el código final: 3578 unitarias superadas. Interfaz: 610 superadas en la batería general y 1 fallo anterior al rework (`AssistantViewUiTests`, compositor con la conversación vacía; falla igual con el código de partida); `EnhancedDesignUiTests`, 177 sobre el código final, con 1 fallo intermitente (cabecera del editor en fr-FR, 111 px frente a 107,5 con ocho procesos a la vez; en solitario pasa 15 de 15). La batería general y las unitarias son previas al último ajuste de espaciado, que solo afecta a la interfaz mejorada

No se ha comprobado en Windows ni en macOS, ni con un lector de pantalla.

## 5. Pendiente conocido

Son anteriores al rework y solo afectan a la predeterminada:

- El estado de carpeta vacía de Archivos se monta sobre la tarjeta «..» a 980 × 620.
- El texto largo de las dependencias se sale del detalle de la tarjeta.
- Los botones del diálogo de conflicto con cambios externos se montan unos sobre otros.
- En el primer arranque, los botones de la franja superior se ven sobre la elección de idioma y almacén.
- Las filas de carpeta no se alcanzan con Tab y los desplegables del compositor del Asistente abiertos con teclado
  no reciben el foco ni se cierran con Esc.
- `AssistantViewUiTests.Section_EmptyChat_CentersTheComposer_AndDocksItOnceTheChatHasMessages` falla por 15,5 px.
