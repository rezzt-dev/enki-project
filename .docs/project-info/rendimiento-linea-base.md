# Línea base de rendimiento

Medidas de Enki antes de optimizar nada (fase 0, 1 y 2 de enero de 2027). Sirven para comparar cada fase
posterior; el estado del trabajo está en [rendimiento-plan.md](rendimiento-plan.md).

## Entorno

| Dato | Valor |
| --- | --- |
| Código | commit `9a0a2e5` más la traza de interacción, sin más cambios |
| Compilación | Release, `linux-x64`, ReadyToRun, dependiente del runtime (la versión publicada es autocontenida) |
| SDK y runtime | SDK 10.0.116, runtime .NET 8.0.34 |
| Equipo | Intel Core i7-10750H (12 hilos), 31 GB de RAM |
| Sistema | Linux 6.18.71-2-lts; KWin virtual con Xwayland, 1400 × 900, sin GPU dedicada |
| Datos | vaults sintéticos en `/tmp`, que es memoria: equivale a disco con la caché caliente |
| Diseño | predeterminado, oscuro, español de España |

Lo que estas cifras no cubren: disco en frío, Windows, macOS, Wayland nativo, GPU real y el diseño mejorado.
Hubo otros programas abiertos y, en M y L, dos mediciones a la vez; las diferencias de menos de un 15 % no
significan nada.

## Vaults

| Vault | Notas | Carpeta plana | Carpetas | Adjuntos | Tarjetas |
| --- | --- | --- | --- | --- | --- |
| S | 500 | 100 | 40 | 100 | 50 |
| M | 5000 | 1500 | 250 | 1000 | 500 |
| L | 20 000 (~190 MB) | 10 000 | 1000 | 5000 | 2000 |

Cada uno añade 50 notas en una sesión cifrada. **Las notas se recortaron a 128 KB**: con las de 1 y 5 MB que
genera el banco por defecto, el vault no se podía leer entero (ver H20). XL (50 000 notas) no se ha medido: L
ya supera los presupuestos por dos órdenes de magnitud.

## Presupuestos

En ms salvo donde se indica, como p50 / p95. Con menos de 20 muestras, p95 es el peor valor.

| Acción | S | M | L | Objetivo p95 | ¿Cumple? |
| --- | --- | --- | --- | --- | --- |
| Volver a una sección ya visitada, peor sección | 22 / 62 | 59 / 112 | 354 / 365 | 50 | No |
| Primera visita con la precarga terminada, Kanban | 907 / 1175 | 7804 / 9557 | 31 284 / 32 421 | 50 | No |
| Primera visita con la precarga terminada, Notas | 214 / 345 | 347 / 380 | 578 / 833 | 50 | No |
| Primera visita nada más arrancar, Kanban | 1938 / 2008 | 9940 (n=1) | sin medir | 150 | No |
| Tramo de precarga más largo | 573 | 1931 | 12 224 | 16, nunca > 50 | No |
| Escribir, por tecla (nota de 128 KB) | 12 / 27 | 14 / 42 | 10 / 28 (10 KB) | 50 | Sí |
| Bloqueo al autoguardar (nota de 10 KB) | 147 / 167 | 14 557 / 18 744 | 303 076 (n=1) | 50 | No |
| Desplazar listas y editor, mayor bloqueo | 0 / 0 | 0 / 0 | 42 / 84 | 50 | Solo S y M |
| Abrir una nota de 128 KB | 157 / 190 | 18 600 / 19 396 | 307 721 (10 KB, n=1) | 100 | No |
| Selector rápido, bloqueo por pulsación | 0 / 55 | 4272 / 4446 | 13 800 (n=1) | 50 | No |
| Buscar texto en todo el vault (servicio) | 12 / 15 | 4014 / 4809 | 11 460 / 11 522 | 150 | No |
| Ventana visible | 870 / 1117 | 784 / 1003 | 776 / 1114 | 800 | No |
| Interfaz utilizable (cortina retirada) | 2718 / 3153 | 9997 / 10 649 | 32 832 / 36 095 | 2000 | No |
| RAM en reposo (Pss) | 474 MB | 909 MB | 2511 MB | L ≤ S + 150 MB | No (+2037 MB) |
| RAM tras 30 ciclos frente al quinto | +1,2 % | −0,1 % | sin medir (5 ciclos) | +5 % | Sí |
| CPU en reposo, sin traza | 1,5 / 2,1 % | sin medir | 1,8 / 1,8 % | 1 % | No |

Muestras: arranque n=10; secciones n=10 en S y M y n=2 en L; editor n=4–8 notas en S, n=2 en M y n=1 en L;
CPU en reposo n=3 en S y n=2 en L. En M y L una sola repetición del editor ocupa minutos.

## Otras medidas

| Operación | S | M | L |
| --- | --- | --- | --- |
| Leer el vault, en frío | 365 / 822 | 3613 / 3891 | 11 278 / 11 635 |
| Leer el vault, en caliente | 5 / 6 | 3884 / 4042 | 11 626 / 11 812 |
| Memoria asignada por cada lectura en caliente | 1,2 MB | 1439 MB | 5826 MB |
| Solo metadatos, en caliente | 6 / 6 | 3919 / 4124 | 11 526 / 11 593 |
| Resolver 200 enlaces | 12 / 13 | 95 / 101 | 898 / 909 |
| Guardar el kanban | 0,7 / 0,8 | 4,6 / 10 | 13 / 14 |
| Entrar en la carpeta plana (n=1) | 789 | 13 788 | 77 213 |
| Pss después de entrar en ella | 584 MB | 1665 MB | 7370 MB |
| Pss tras visitar todas las secciones | 758 MB | 1895 MB | 5079 MB |
| Arrancar con 10 pestañas, cortina retirada | 3937 / 4329 | más de 120 000 | sin medir |

Importar en un vault vacío, una ejecución: 5000 notas en 848 ms con 5000 avisos de cambio; 1000 tareas en
2749 ms con 1000 guardados del kanban (200 tareas: 145 ms). Es el coste de los servicios, no el de la ventana.

### Memoria por vista, vault S

Montón vivo según `dotnet-gcdump`, tras una recolección forzada por la herramienta, y Pss del proceso.

| Momento | Montón vivo | Pss |
| --- | --- | --- |
| Tras la precarga | 213 MB | 571 MB |
| + Notas | 231 MB | 599 MB |
| + Kanban | 338 MB | 723 MB |
| + Calendario | 387 MB | 775 MB |
| + Archivos | 404 MB | 793 MB |
| + Sesiones | 411 MB | 829 MB |
| + Papelera, Habilidades, Estadísticas | 418 MB | 829 MB |
| + Ajustes | 435 MB | 840 MB |

El montón final tiene 5,2 millones de objetos y 10,5 MB de objetos grandes: la memoria son controles de la
interfaz, no texto de notas. Kanban añade 107 MB con 54 tarjetas.

### Notas grandes

Una carpeta con una sola nota: 128 KB, 13 ms; 1 MB, 110 ms; 2 MB, 242 ms y 1 de cada 10 lecturas falla; 5 MB,
fallan las 10 por `RegexMatchTimeoutException`.

## Cómo repetirlo

Desde la raíz del repositorio. El banco solo escribe en la carpeta que se le indica y usa una configuración
aislada; nunca abre el vault del usuario.

```bash
dotnet build scripts/performance-benchmark -c Release
B=$(find scripts/performance-benchmark/bin/Release -name performance-benchmark -type f)
$B generate L /tmp/banco-l 131072   # S, M, L o XL; el último número recorta las notas
$B services /tmp/banco-l read       # read, search, editor o kanban
$B import /tmp/banco-importar 5000
$B limits /tmp/banco-limites

dotnet publish enki/src/enki/enki.csproj -c Release -r linux-x64 --self-contained false \
    -p:PublishReadyToRun=true -o /tmp/enki-banco
scripts/performance-benchmark/app/run-virtual.sh /tmp/enki-banco/enki /tmp/banco-l arranque 10
```

El último guion necesita `kwin_wayland`, `Xwayland`, `xdotool` y `dbus-run-session`, y abre una sesión gráfica
invisible. Escenarios: `arranque`, `secciones`, `preparadas`, `memoria`, `editor`, `reposo`, `pestañas`, `rueda`,
`monton` (con `ENKI_BANCO_TOOLS` apuntando a `dotnet-counters` y `dotnet-gcdump`) y `captura`. Con L conviene
limitar las notas del editor (`ENKI_BANCO_NOTAS=1`) y la memoria (`systemd-run --user --scope -p MemoryMax=9G`).

## Traza de interacción

`ENKI_TRACE_UI=1`, con el registro de depuración activado en Ajustes, hace que `InteractionTrace` anote en el log:

- `respuesta` y `reposo`: ms desde una tecla o un clic hasta el primer fotograma y hasta que no queda trabajo;
- `bloqueo`: cada vez que el hilo de interfaz no responde en 50 ms, con el tramo de código que lo ocupaba;
- `tramo`: los tramos con nombre que pasan de 16 ms. «sin nombre» es layout, dibujo o código sin instrumentar.

Viene apagada y no anota teclas escritas, títulos ni rutas. Encendida, consulta al hilo de interfaz cada 10 ms,
así que la CPU en reposo se mide sin ella. No ve los bloqueos del hilo que compone la imagen.
