# Pantalla de arranque

## Qué se ve mientras arranca

Al abrir un vault, `views/shell/StartupScreen.axaml` presenta una única pantalla con el logo
personalizado del usuario (o el de Enki si no hay uno), la marca y una barra fina. El logo se lee desde
`BrandLogoService` antes de crear la shell, con los mismos ajustes y archivo que utiliza el sidebar.
No se sustituye un logo provisional por otro al construir el ViewModel.

La barra avanza de cero a completo durante **medio segundo** (`StartupGate.MinimumDisplayDuration`), lo
justo para que se lea como una animación sin alargar el arranque. Después se funde la pantalla de carga
en 130 ms para mostrar la aplicación lista. El relleno se anima mediante una escala horizontal
en el hilo del compositor, sin depender del trabajo de la UI, recalcular el layout ni alternar entre una
barra indeterminada y otra de progreso real. Es una animación temporal de bienvenida, no un porcentaje
de lectura del vault. El trabajo de carga transcurre detrás de ella. Si una carga excepcional supera
ese intervalo, se conserva la misma pantalla hasta que la sección inicial esté lista; nunca se
presenta una segunda ventana ni se descubre una sección incompleta para cumplir el cronómetro.

La bienvenida y el selector de idioma permanecen ocultos cuando el vault guardado está disponible.
La espera no bloquea la UI. Cerrar la ventana cancela las transiciones pendientes para que no
construyan la shell después del cierre.

El primer fotograma ya contiene el fondo opaco y la marca: `PrepareForOpening` los prepara antes de
`Show`, sin disparar temporizadores ni construir servicios. `BeginOpening`, desde `OnOpened`, inicia
la barra y su línea temporal. El logo permanece quieto. Solo la salida desvanece el fondo; una entrada
transparente dejaría ver la ventana vacía y sus botones. El marco nativo o personalizado se configura
antes de mostrar la ventana. El launcher queda fuera del zoom del vault para que restaurar la escala
no lo redimensione durante la carga.

El arranque va en tres fases (ver `MainWindowViewModel.RunSectionWarmUpAsync`):

1. **Índice del vault**, en un hilo de trabajo. Es la fase más larga de un vault grande y es E/S pura, así
   que el hilo de interfaz se queda libre y la pantalla mantiene la misma animación, sin cambiar de modo.
   Empieza en cuanto existe `VaultService`, a la vez que se componen los demás servicios.
2. **La sección de inicio**, que es la primera que se construye y carga. Al terminar se solicita retirar
   la cortina, respetando la línea temporal de la barra: la aplicación no espera a las demás secciones.
   Antes de pedirlo, `SettleStartupPageAsync` deja quieta la sección (ver «Qué garantiza la salida»).
3. **El resto de secciones**, ya sin cortina, en los huecos libres del hilo de interfaz. Lo que falte se
   construye al abrir su sección, como funcionaba antes de que existiera la precarga. Las que el usuario
   ya haya abierto se saltan.

Después del arranque, un cambio en el vault marca como pendientes las secciones afectadas, pero solo se
recargan al momento la visible y la papelera (de ella sale el contador de la barra lateral). Las demás
esperan a mostrarse o a dos segundos de calma, y entonces de una en una.

Cada tramo de interfaz que dura lo bastante como para notarse devuelve un fotograma entero al compositor
antes de encadenar el siguiente. La precarga de fondo deja un margen inicial para que la cortina termine
su permanencia mínima y su salida sin competir con la construcción de otras vistas. Su presupuesto es
de 60 segundos desde que termina la indexación; pasado ese punto se
abandona lo que falte en vez de seguir trabajando.

Con `DebugLoggingEnabled` activo, el arranque deja en el log la duración del índice, la de cada tramo lento,
el momento en que se retiró la cortina y el total de la precarga.

## Qué garantiza la salida

Lo que descubre el fundido es la pantalla definitiva, y nada la altera mientras dura:

- **La opacidad solo baja.** La animación usa `FillMode.Forward`. Sin él, al terminar volvía a su valor local
  (1) y la cortina reaparecía entera durante un fotograma encima de la aplicación.
- **El panel está completo.** Se espera a `DashboardViewModel.PendingLoad`, que reúne el resumen del vault y el
  grafo de la tarjeta «SESIONES».
- **El layout ya está hecho.** Se cede un fotograma y se espera a que el hilo de interfaz quede libre, con un
  segundo de tope, para que la primera medida del panel no se coma los fotogramas del fundido.
- **No hay recargas a media salida.** Los cambios del vault que llegan durante la carga se absorben antes de
  retirar la cortina, con dos recargas como máximo. Los que llegan después esperan a que desaparezca
  (`MainWindowViewModel.IsStartupCurtainVisible`).

## Qué hace rápido el arranque

- **Código precompilado.** `PublishReadyToRun` en `enki.csproj` publica el ejecutable con código nativo. Sin
  él, el JIT compila los estilos, Avalonia y los servicios en cada apertura antes de poder pintar. No afecta a
  `dotnet run` ni a F5: un build de desarrollo arranca más despacio que el instalado.
- **Ajustes en paralelo.** `StartupSettings` los lee en otro hilo desde `Program.Main` mientras se levanta la
  plataforma gráfica. Sigue habiendo una sola instancia de `SettingsService` por proceso.
- **Índice en paralelo.** El vault se indexa mientras se construyen los servicios y la shell.

Para medirlo, activar el registro de depuración y buscar `[arranque]` en el log: `ventana visible` y
`cortina retirada` son los dos hitos que percibe el usuario.

## Colocación de la ventana

Al iniciar Enki, la ventana principal se centra en la pantalla donde está el cursor justo antes de
mostrarla. No se registra el último clic. La ventana de error de arranque sigue el mismo criterio.

`StartupWindowPlacement` consulta la posición global mediante las APIs de Windows, macOS o X11 y la
asigna a `Window.Position` antes del primer `Show`. `WindowStartupLocation.CenterScreen` utiliza esa
posición para elegir el monitor y calcular el centrado sobre su área útil con la escala correspondiente.
No se modifica el tamaño de la ventana ni se reposiciona después de aparecer.

Si no se puede consultar el cursor o no se encuentra una pantalla para esa posición, se conserva el
comportamiento de arranque de Avalonia. En Wayland nativo no se consulta X11: la colocación depende del
compositor. Restaurar una ventana existente desde la bandeja conserva su ubicación.

## Comprobación manual

- Arrancar con un vault grande: la pantalla de arranque debe aparecer de inmediato, con la barra en su fase
  de avance continuo, y la aplicación debe quedar usable cuando la sección de inicio esté lista
  y termine la animación —
  mucho antes de que termine la precarga de fondo. No debe verse ninguna sección construyéndose a medias.
- Mirar el final del fundido (mejor grabando la ventana a 60 fps): la pantalla de carga no debe reaparecer ni
  un fotograma, y el dashboard no debe cambiar después de quedar a la vista. El host headless no avanza el
  reloj de animación, así que las pruebas automáticas no cubren los fotogramas.
- Navegar por las secciones nada más arrancar y comprobar que ninguna aparece en blanco ni a medio cargar
  mientras la precarga de fondo sigue en marcha.
- Arrancar sin vault configurado: no debe verse la pantalla de arranque, solo la de configuración inicial.
- Arrancar con un vault pequeño ya configurado: no debe aparecer la bienvenida ni un destello del selector
  de idioma; la animación debe verse completa, durante medio segundo, antes de dar paso a la sección inicial.
- Comprobar el primer fotograma con barra nativa y personalizada: debe mostrar directamente el logo y
  la barra de carga, sin un fondo vacío con botones ni un cambio de marco. Repetir con zoom del vault distinto
  del 100 %; la animación no debe cambiar de escala mientras se restauran los ajustes.
- Cerrar durante la entrada de la animación: la shell no debe construirse después del cierre.
- Con dos monitores, cerrar Enki por completo, dejar el cursor en el secundario y arrancar: la ventana
  debe aparecer centrada en ese monitor. Repetir con el principal.
- Repetir con el monitor secundario a la izquierda o encima del principal (coordenadas negativas).
- Repetir con escalas distintas por monitor y comprobar el centrado y la escala de la interfaz.
- Con un solo monitor, comprobar que sigue centrada en su área útil.
- Ocultar en la bandeja y restaurar: debe conservar su ubicación anterior.
